using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.Sound;

namespace NoNeedAbandonedSettlement
{
    public static class AbandonmentUtility
    {
        private static bool UnsafeToTouchWorld()
        {
            return Scribe.mode != LoadSaveMode.Inactive || Current.Game == null || Find.World == null;
        }

        private static bool WaitForCooldown => NNMod.Settings.cooldownDays > 0 &&
            (!NNMod.Settings.autoRemoveImmediately || NNMod.Settings.autoRemoveRespectCooldown);

        internal static bool TryGetLayer(PlanetTile tile, out PlanetLayer layer)
        {
            layer = null;
            if (!tile.Valid || Current.Game?.World?.grid == null) return false;
            // PlanetTile.Valid only checks the local index. Layer throws if the
            // referenced planet layer was removed after the caller obtained the tile.
            try
            {
                layer = tile.Layer;
                return layer != null;
            }
            catch (KeyNotFoundException)
            {
                return false;
            }
        }

        internal static void HandleNewMarker(AbandonedSettlement marker)
        {
            if (UnsafeToTouchWorld() || !marker.Spawned || marker.Destroyed) return;

            if (WaitForCooldown)
                Find.World.GetComponent<WorldComponent_TileCooldownTracker>().RegisterMarker(marker);
            else
                RemoveMarker(marker);
        }

        private static void RemoveMarker(AbandonedSettlement marker, bool cancelUnboundDeadline = false)
        {
            Find.World.GetComponent<WorldComponent_TileCooldownTracker>().ForgetMarker(marker, cancelUnboundDeadline);
            marker.Destroy();
        }

        public static void FinalizeRemoveAbandonedTile(AbandonedSettlement abandonedSettlement)
        {
            // The marker can expire while the confirmation dialog is open.
            if (abandonedSettlement == null || UnsafeToTouchWorld() || !abandonedSettlement.Spawned || abandonedSettlement.Destroyed)
                return;

            PlanetTile tile = abandonedSettlement.Tile;
            if (!TryGetLayer(tile, out _)) return;
            try
            {
                var tracker = Find.World.GetComponent<WorldComponent_TileCooldownTracker>();
                bool cooldownEnabled = NNMod.Settings.cooldownDays > 0;
                bool scheduled = tracker.TryGetMarkerDeadline(abandonedSettlement, out int end);
                if (cooldownEnabled && scheduled && end > Find.TickManager.TicksGame) return;
                if (cooldownEnabled && !scheduled)
                    tracker.RegisterMarker(abandonedSettlement);
                else
                    RemoveMarker(abandonedSettlement, scheduled);

                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[DAS] FinalizeRemoveAbandonedTile failed on tile " + tile + ": " + e, ~abandonedSettlement.ID);
            }
        }

        // Compatibility entry points. The game hook handles only new markers left by
        // Settlement.Abandon, so a kept base, empty orbit or crater needs no substitute.
        public static void FinalizeAbandon(MapParent settlement)
        {
            if (settlement == null || UnsafeToTouchWorld()) return;

            PlanetTile tile = settlement.Tile;
            if (!TryGetLayer(tile, out _)) return;
            try
            {
                if (settlement.Spawned && !settlement.Destroyed)
                    settlement.Destroy();
                ReconcileAfterVanillaAbandon(tile);
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[DAS] FinalizeAbandon failed on tile " + tile + ": " + e, settlement.ID);
            }
        }

        public static void ReconcileAfterVanillaAbandon(PlanetTile tile)
        {
            if (UnsafeToTouchWorld() || !TryGetLayer(tile, out var layer)) return;

            var worldObjects = Find.WorldObjects;
            var existing = worldObjects.ObjectsAt(tile).OfType<AbandonedSettlement>().Take(2).ToList();
            if (existing.Count > 1) return; // The tile-only API cannot identify which one to change.
            var marker = existing.FirstOrDefault();
            if (marker == null)
            {
                if (!WaitForCooldown || layer.Def != PlanetLayerDefOf.Surface) return;
                // Legacy callers may finalize while a departing caravan is still here.
                // Retain the deadline, but don't place a blocker over another object.
                if (worldObjects.AnyWorldObjectAt(tile))
                {
                    Find.World.GetComponent<WorldComponent_TileCooldownTracker>().RegisterCooldown(tile);
                    return;
                }
                marker = (AbandonedSettlement)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.AbandonedSettlement);
                marker.Tile = tile;
                worldObjects.Add(marker);
            }
            HandleNewMarker(marker);
        }

        public static void ReconcileAfterVanillaAbandon(int tile)
        {
            if (!UnsafeToTouchWorld())
                ReconcileAfterVanillaAbandon(new PlanetTile(tile, Find.WorldGrid.Surface));
        }
    }
}
