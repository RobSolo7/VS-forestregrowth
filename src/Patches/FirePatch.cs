using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace ForestRegrowth.Patches
{
    /// <summary>
    /// Fire burning out: BEBehaviorBurning.KillFire(consumeFuel: true) deletes the block that was
    /// burning. Just before it does, tell the mod what burned there.
    /// </summary>
    [HarmonyPatch(typeof(BEBehaviorBurning), nameof(BEBehaviorBurning.KillFire))]
    public static class FirePatch
    {
        public static void Prefix(BEBehaviorBurning __instance, bool consumeFuel)
        {
            if (!consumeFuel) return;
            var api = __instance?.Api;
            if (api == null || api.Side != EnumAppSide.Server) return;   // singleplayer runs a client copy in the same process
            ForestRegrowthModSystem.Instance?.Disturbances?.OnBurnedOut(__instance.FuelPos);
        }
    }
}
