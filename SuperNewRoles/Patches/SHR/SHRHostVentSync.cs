using AmongUs.InnerNet.GameDataMessages;
using HarmonyLib;
using Hazel;
using SuperNewRoles.Modules;

namespace SuperNewRoles.Mode;

[HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.RpcExitVent))]
public static class SHRHostVentSync
{
    public static void Postfix(PlayerPhysics __instance, int ventId)
    {
        var client = AmongUsClient.Instance;
        var player = __instance.myPlayer;
        if (client?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || player?.Data == null || !player.AmOwner || player.Data.IsDead || player.Data.Disconnected) return;
        ExPlayerControl target = player;
        foreach (var viewer in PlayerControl.AllPlayerControls)
        {
            if (!SHRPlayerOptions.IsVanillaGuest(viewer) || SHRPrivatePlayerEffects.IsHiddenFrom(target, viewer)) continue;
            int id = client.GetClientIdFromCharacter(viewer);
            if (id < 0) continue;
            var writer = client.StartRpcImmediately(__instance.NetId, (byte)RpcCalls.BootFromVent, SendOption.Reliable, id);
            try
            {
                new RpcBootFromVentMessage(__instance.NetId, ventId).SerializeRpcValues(writer);
                client.FinishRpcImmediately(writer);
            }
            catch
            {
                writer.Recycle();
                throw;
            }
            Logger.Debug($"Host vent exit restored player={player.PlayerId} viewer={viewer.PlayerId} vent={ventId}", "SHR.Vent");
        }
    }
}
