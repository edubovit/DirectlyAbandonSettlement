using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace NoNeedAbandonedSettlement
{
    [HarmonyPatch(typeof(WorldObject), nameof(WorldObject.GetGizmos))]
    public static class AbandonedSettlement_RemoveGizmoPatch
    {
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, WorldObject __instance)
        {
            foreach (var gizmo in __result)
                yield return gizmo;

            if (!(__instance is AbandonedSettlement abandonedSettlement))
                yield break;

            var tracker = Find.World.GetComponent<WorldComponent_TileCooldownTracker>();
            int ticks = tracker?.GetTicksRemaining(abandonedSettlement) ?? 0;

            var cmd = new Command_Action
            {
                defaultLabel = "DAS_RemoveAbandonedTileLabel".Translate(),
                defaultDesc = "DAS_RemoveAbandonedTileDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Gizmo_RemoveAbandoned"),
                action = () =>
                {
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        "DAS_RemoveAbandonedTileConfirm".Translate(),
                        () => AbandonmentUtility.FinalizeRemoveAbandonedTile(abandonedSettlement),
                        true
                    ));
                }
            };

            if (ticks > 0)
            {
                int days = Mathf.CeilToInt((float)ticks / GenDate.TicksPerDay);
                cmd.Disable("DAS_CooldownActive".Translate(days));
            }

            yield return cmd;
        }
    }

    // Both the stock Abandon command and VGE's confirmed Discard call this method.
    // Quest sites can also create player-faction markers, without abandoning a colony.
    [HarmonyPatch(typeof(Settlement), nameof(Settlement.Abandon))]
    public static class Settlement_Abandon_Patch
    {
        private sealed record BeforeAbandon(PlanetTile Tile, Faction Owner, HashSet<int> ExistingMarkers);

        [HarmonyPriority(Priority.First)]
        private static void Prefix(Settlement __instance, bool wasGravshipLaunch, out BeforeAbandon __state)
        {
            __state = null;
            if (!wasGravshipLaunch && Scribe.mode == LoadSaveMode.Inactive &&
                __instance.Faction?.IsPlayer == true && __instance.Spawned && __instance.Tile.Valid)
            {
                var existing = Find.WorldObjects.ObjectsAt(__instance.Tile).OfType<AbandonedSettlement>();
                __state = new BeforeAbandon(__instance.Tile, __instance.Faction, existing.Select(marker => marker.ID).ToHashSet());
            }
        }

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Settlement __instance, BeforeAbandon __state)
        {
            if (__state == null || !__instance.Destroyed || !AbandonmentUtility.TryGetLayer(__state.Tile, out _)) return;
            var added = Find.WorldObjects.ObjectsAt(__state.Tile).OfType<AbandonedSettlement>()
                .Where(marker => !__state.ExistingMarkers.Contains(marker.ID) && marker.Faction == __state.Owner &&
                    marker.def == WorldObjectDefOf.AbandonedSettlement);
            foreach (var marker in added.ToList())
                AbandonmentUtility.HandleNewMarker(marker);
        }
    }

    [HarmonyPatch(typeof(AbandonedSettlement), nameof(AbandonedSettlement.GetInspectString))]
    public static class AbandonedSettlement_InspectStringPatch
    {
        public static void Postfix(AbandonedSettlement __instance, ref string __result)
        {
            var tracker = Find.World.GetComponent<WorldComponent_TileCooldownTracker>();
            int ticksRemaining = tracker?.GetTicksRemaining(__instance) ?? 0;

            if (ticksRemaining > 0)
            {
                int days = Mathf.CeilToInt((float)ticksRemaining / GenDate.TicksPerDay);
                __result += "\n" + "DAS_CooldownRemainingLabel".Translate(days);
            }
        }
    }
}
