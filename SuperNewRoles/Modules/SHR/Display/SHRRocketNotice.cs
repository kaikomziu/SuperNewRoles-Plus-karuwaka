using SuperNewRoles.Modules;
using UnityEngine;

namespace SuperNewRoles.Mode;

internal static class SHRRocketNotice
{
    private static float until;
    private static int gameId;
    internal static string Text => ModeManager.IsMode(ModeId.SuperHostRoles)
        && AmongUsClient.Instance != null && AmongUsClient.Instance.GameId == gameId
        && AmongUsClient.Instance.GameState == InnerNet.InnerNetClient.GameStates.Started
        && Time.unscaledTime < until ? ModTranslation.GetString("SHR.Rocket.Launched") : "";

    internal static void Show()
    {
        gameId = AmongUsClient.Instance.GameId;
        until = Time.unscaledTime + 1f;
        SHRRoleNameDisplay.Refresh();
        new LateTask(SHRRoleNameDisplay.Refresh, 1f, "SHR rocket notice");
    }
}
