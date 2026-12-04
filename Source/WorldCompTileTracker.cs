using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace NoNeedAbandonedSettlement
{
    public class WorldComponent_TileCooldownTracker : WorldComponent
    {
        private sealed class LayerCooldowns
        {
            public Dictionary<int, int> EndTicks = new();
            // World object ID -> local tile ID. A marker can disappear or be replaced
            // before expiry; only remove objects the player actually scheduled.
            public Dictionary<int, int> MarkerTiles = new();

            public bool Unbind(int markerId)
            {
                if (!MarkerTiles.Remove(markerId, out int tileId)) return false;
                if (!MarkerTiles.ContainsValue(tileId)) EndTicks.Remove(tileId);
                return true;
            }
        }

        private readonly Dictionary<int, LayerCooldowns> cooldownsByLayer = new();

        public WorldComponent_TileCooldownTracker(World world) : base(world) { }

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode != LoadSaveMode.Saving && Scribe.mode != LoadSaveMode.LoadingVars) return;

            foreach (PlanetLayer layer in world.grid.PlanetLayers.Values)
            {
                // Keep the 1.6 surface table readable in both directions. A missing layer
                // table means no cooldowns there, never a fallback to the surface.
                string label = layer.IsRootSurface ? "tileCooldownTicks" : $"tileCooldownTicks_layer{layer.LayerID}";
                var table = CooldownsFor(layer);
                Scribe_Collections.Look(ref table.EndTicks, label, LookMode.Value, LookMode.Value);
                Scribe_Collections.Look(ref table.MarkerTiles, label + "_markers", LookMode.Value, LookMode.Value);
                table.EndTicks ??= new Dictionary<int, int>();
                table.MarkerTiles ??= new Dictionary<int, int>();
            }
        }

        private LayerCooldowns CooldownsFor(PlanetLayer layer)
        {
            if (!cooldownsByLayer.TryGetValue(layer.LayerID, out var table))
            {
                table = new LayerCooldowns();
                cooldownsByLayer.Add(layer.LayerID, table);
            }
            return table;
        }

        public override void WorldComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % GenDate.TicksPerDay != 0) return;

            foreach (var (layerId, table) in cooldownsByLayer.ToList())
            {
                if (!world.grid.PlanetLayers.TryGetValue(layerId, out var layer))
                {
                    cooldownsByLayer.Remove(layerId);
                    continue;
                }

                var due = table.EndTicks.Where(timer => timer.Value <= now).ToList();
                if (due.Count == 0) continue;
                var markerIds = table.MarkerTiles.ToLookup(binding => binding.Value, binding => binding.Key);
                foreach (var (tileId, deadline) in due)
                    if (table.EndTicks.TryGetValue(tileId, out int end) && end == deadline)
                        Expire(table, new PlanetTile(tileId, layer), deadline, markerIds[tileId]);
            }
        }

        private void Expire(LayerCooldowns table, PlanetTile tile, int deadline, IEnumerable<int> markerIds)
        {
            var markers = world.worldObjects.ObjectsAt(tile).OfType<AbandonedSettlement>().ToList();
            if (!markerIds.Any())
            {
                // Legacy timers only identify a tile. Never guess between co-located markers.
                table.EndTicks.Remove(tile.tileId);
                if (markers.Count == 1) world.worldObjects.Remove(markers[0]);
                return;
            }
            foreach (int id in markerIds)
            {
                // Removing a world object runs other mods' callbacks. They can move a
                // sibling or renew its timer before we get to it.
                if (!table.EndTicks.TryGetValue(tile.tileId, out int end) || end != deadline) return;
                if (!table.MarkerTiles.TryGetValue(id, out int boundTile) || boundTile != tile.tileId) continue;
                table.Unbind(id);
                var marker = markers.Find(m => m.ID == id);
                if (marker != null && marker.Spawned && marker.Tile == tile)
                    world.worldObjects.Remove(marker);
            }
        }

        private bool TryGetDeadline(PlanetTile tile, out int deadline)
        {
            deadline = 0;
            return AbandonmentUtility.TryGetLayer(tile, out var layer) &&
                cooldownsByLayer.TryGetValue(layer.LayerID, out var table) &&
                table.EndTicks.TryGetValue(tile.tileId, out deadline);
        }

        public bool IsOnCooldown(PlanetTile tile) => TryGetDeadline(tile, out _);

        internal bool TryGetMarkerDeadline(AbandonedSettlement marker, out int deadline)
        {
            var tile = marker.Tile;
            if (!TryGetDeadline(tile, out deadline)) return false;
            var bindings = CooldownsFor(tile.Layer).MarkerTiles;
            if (bindings.TryGetValue(marker.ID, out int tileId) && tileId == tile.tileId) return true;
            // An unbound legacy deadline belongs to this marker only if it is unambiguous.
            return !bindings.ContainsValue(tile.tileId) &&
                !world.worldObjects.ObjectsAt(tile).OfType<AbandonedSettlement>().Any(other => other != marker);
        }

        internal int GetTicksRemaining(AbandonedSettlement marker) =>
            TryGetMarkerDeadline(marker, out int end) ? Math.Max(0, end - Find.TickManager.TicksGame) : 0;

        private void Register(PlanetTile tile, AbandonedSettlement marker)
        {
            if (!AbandonmentUtility.TryGetLayer(tile, out var layer)) return;
            int days = Mathf.Clamp(NNMod.Settings.cooldownDays, 0, 180);
            int end = Find.TickManager.TicksGame + days * GenDate.TicksPerDay;
            var table = CooldownsFor(layer);
            if (marker != null)
            {
                foreach (var other in cooldownsByLayer.Values)
                    if (other.MarkerTiles.TryGetValue(marker.ID, out int oldTile) && (other != table || oldTile != tile.tileId))
                        other.Unbind(marker.ID);
                table.MarkerTiles[marker.ID] = tile.tileId;
            }
            if (!table.EndTicks.TryGetValue(tile.tileId, out int currentEnd) || end > currentEnd)
                table.EndTicks[tile.tileId] = end;
        }

        public void RegisterCooldown(PlanetTile tile) => Register(tile, null);

        internal void RegisterMarker(AbandonedSettlement marker) => Register(marker.Tile, marker);

        internal void ForgetMarker(AbandonedSettlement marker, bool cancelUnboundDeadline)
        {
            foreach (var table in cooldownsByLayer.Values)
                if (table.Unbind(marker.ID)) return;
            if (cancelUnboundDeadline)
                CooldownsFor(marker.Tile.Layer).EndTicks.Remove(marker.Tile.tileId);
        }

        public int? GetDaysRemaining(PlanetTile tile)
        {
            if (TryGetDeadline(tile, out int end))
                return Math.Max(0, end - Find.TickManager.TicksGame) / GenDate.TicksPerDay;
            return null;
        }

        public int GetTicksRemaining(PlanetTile tile)
        {
            if (TryGetDeadline(tile, out int end))
                return Math.Max(0, end - Find.TickManager.TicksGame);
            return 0;
        }

        // Binary compatibility for callers built against the old surface-only API.
        public bool IsOnCooldown(int tileId) => IsOnCooldown(new PlanetTile(tileId, world.grid.Surface));
        public void RegisterCooldown(int tile) => RegisterCooldown(new PlanetTile(tile, world.grid.Surface));
        public int? GetDaysRemaining(int tile) => GetDaysRemaining(new PlanetTile(tile, world.grid.Surface));
        public int GetTicksRemaining(int tile) => GetTicksRemaining(new PlanetTile(tile, world.grid.Surface));
    }
}
