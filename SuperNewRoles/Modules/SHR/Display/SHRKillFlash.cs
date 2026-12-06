using InnerNet;
using SuperNewRoles.Modules;
using UnityEngine;

namespace SuperNewRoles.Mode;

public static class SHRKillFlash
{
    internal const float Duration = 0.3f;

    internal static bool ReceivesFlash(bool hostRequest, byte requester, byte viewer)
        => hostRequest || requester == viewer;

    public static void Request(PlayerControl source)
    {
        var client = AmongUsClient.Instance;
        if (client?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || client.GameState != InnerNetClient.GameStates.Started || client.IsGameOver
            || ShipStatus.Instance == null || source?.Data == null || source.Data.Disconnected) return;
        foreach (var viewer in PlayerControl.AllPlayerControls)
        {
            if (viewer?.Data == null || viewer.Data.Disconnected || viewer.notRealPlayer
                || !ReceivesFlash(source.AmOwner, source.PlayerId, viewer.PlayerId)) continue;
            if (viewer.AmOwner)
            {
                if (HudManager.Instance != null)
                    FlashHandler.ShowFlash(new Color(1f, 0f, 0f, 0.5f), Duration);
            }
            else SHRCrewRoleAbility.Flash(viewer, Duration, allowModded: true);
        }
    }
}
