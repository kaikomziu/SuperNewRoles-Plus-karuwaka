using InnerNet;

namespace SuperNewRoles.Mode;

public static class SHRGameLifecycle
{
    public static bool IsReady => AmongUsClient.Instance != null
        && AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started
        && !AmongUsClient.Instance.IsGameOver && !SHRRoleAssignment.Capturing
        && ShipStatus.Instance != null && HudManager.Instance != null;
}
