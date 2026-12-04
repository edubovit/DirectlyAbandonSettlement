using System;
using System.Linq;
using NoNeedAbandonedSettlement;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace DirectlyAbandonSettlement.Tests;

public sealed class LayerRegression : GameComponent
{
    public LayerRegression(Game game) { }

    public override void StartedNewGame()
    {
        if (GenCommandLine.CommandLineArgPassed("das-layer-test"))
            LongEventHandler.ExecuteWhenFinished(Run);
    }

    private static void Run()
    {
        try
        {
            if (!GenCommandLine.CommandLineArgPassed("quicktest") ||
                !GenCommandLine.TryGetCommandLineArg("savedatafolder", out var profile) || string.IsNullOrWhiteSpace(profile))
                throw new InvalidOperationException("Use -quicktest and an explicit temporary -savedatafolder.");

            CheckMarkersOnSeparateLayers();
            Console.WriteLine("[DAS layer regression] PASS");
            Application.Quit(0);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"[DAS layer regression] FAIL: {e}");
            Application.Quit(1);
        }
    }

    private static void CheckMarkersOnSeparateLayers()
    {
        var (surfaceTile, orbitTile) = FindEmptyPair();
        var clock = Find.TickManager;
        var tracker = Find.World.GetComponent<WorldComponent_TileCooldownTracker>();
        clock.DebugSetTicksGame(0);
        NNMod.Settings = new NNSettings { autoRemoveImmediately = true, autoRemoveRespectCooldown = false, cooldownDays = 2 };
        var surface = AddPlayerMarker(surfaceTile);
        // Quests can add the same player-owned marker without abandoning a colony.
        // Put it first on the orbital tile so a lookup by tile alone would remove it.
        var questMarker = AddPlayerMarker(orbitTile);
        var orbit = AddPlayerMarker(orbitTile);
        ExpectPair("bare marker additions", surface, questMarker, keepSurface: true, keepOrbit: true);

        ConfirmRemoval(surface);
        NNMod.Settings.cooldownDays = 1;
        ConfirmRemoval(orbit);
        ExpectPair("registration", surface, orbit, keepSurface: true, keepOrbit: true);

        clock.DebugSetTicksGame(GenDate.TicksPerDay);
        tracker.WorldComponentTick();
        ExpectPair("one-day orbital expiry", surface, orbit, keepSurface: true, keepOrbit: false);
        if (!questMarker.Spawned)
            throw new InvalidOperationException($"Orbital expiry also removed the unselected marker #{questMarker.ID} at {orbitTile}.");

        NNMod.Settings.cooldownDays = 0;
        ConfirmRemoval(questMarker);
        ExpectPair("immediate manual removal", surface, questMarker, keepSurface: true, keepOrbit: false);

        clock.DebugSetTicksGame(2 * GenDate.TicksPerDay);
        tracker.WorldComponentTick();
        ExpectPair("two-day surface expiry", surface, orbit, keepSurface: false, keepOrbit: false);
    }

    private static (PlanetTile, PlanetTile) FindEmptyPair()
    {
        var grid = Find.WorldGrid;
        int count = Math.Min(grid.Surface.TilesCount, grid.Orbit?.TilesCount ?? 0);
        for (int id = 0; id < count; id++)
        {
            var surface = new PlanetTile(id, grid.Surface);
            var orbit = new PlanetTile(id, grid.Orbit);
            if (!Find.WorldObjects.AnyWorldObjectAt(surface) && !Find.WorldObjects.AnyWorldObjectAt(orbit))
                return (surface, orbit);
        }
        throw new InvalidOperationException("No empty surface/orbit tile pair. Is Odyssey active?");
    }

    private static AbandonedSettlement AddPlayerMarker(PlanetTile tile)
    {
        var marker = (AbandonedSettlement)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.AbandonedSettlement);
        marker.Tile = tile;
        marker.SetFaction(Faction.OfPlayer);
        Find.WorldObjects.Add(marker);
        return marker;
    }

    private static void ConfirmRemoval(AbandonedSettlement marker)
    {
        string label = "DAS_RemoveAbandonedTileLabel".Translate();
        var command = marker.GetGizmos().OfType<Command_Action>().Single(gizmo => gizmo.defaultLabel == label);
        if (command.Disabled)
            throw new InvalidOperationException($"Remove command disabled on {marker.Tile}, marker #{marker.ID}: {command.disabledReason}");

        var openDialogs = Find.WindowStack.Windows.OfType<Dialog_MessageBox>().ToList();
        command.ProcessInput(null);
        var confirmation = Find.WindowStack.Windows.OfType<Dialog_MessageBox>().Except(openDialogs).Single();
        confirmation.buttonAAction();
        confirmation.Close(false);
    }

    private static void ExpectPair(string phase, AbandonedSettlement surface, AbandonedSettlement orbit,
        bool keepSurface, bool keepOrbit)
    {
        if (surface.Spawned != keepSurface || orbit.Spawned != keepOrbit)
            throw new InvalidOperationException($"{phase}: markers at {surface.Tile} and {orbit.Tile} " +
                $"spawned={surface.Spawned}/{orbit.Spawned}, expected {keepSurface}/{keepOrbit} (surface/orbit).");
    }
}
