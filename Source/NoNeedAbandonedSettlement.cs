using System.Reflection;
using HarmonyLib;
using Verse;

namespace NoNeedAbandonedSettlement
{
    [StaticConstructorOnStartup]
    public static class NoNeedAbandonedSettlement
    {
        private const string HarmonyId = "NoNeedAbandonedSettlement.Jellypowered";

        static NoNeedAbandonedSettlement()
        {
            var harmony = new Harmony(HarmonyId);
            harmony.PatchAll(Assembly.GetExecutingAssembly());

            LogCompat.Message("[DAS] Mod initialized.");
        }
    }
}
