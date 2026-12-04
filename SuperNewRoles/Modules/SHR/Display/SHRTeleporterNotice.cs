using HarmonyLib;
using InnerNet;
using SuperNewRoles.Modules;
using UnityEngine;

namespace SuperNewRoles.Mode;

internal static class SHRTeleporterNotice
{
    private static float until;
    private static bool waiting;
    private static string destination;
    private static int gameId;

    internal static string Text
    {
        get
        {
            var client = AmongUsClient.Instance;
            if (!ModeManager.IsMode(ModeId.SuperHostRoles) || client?.AmHost != true || client.GameId != gameId
                || client.GameState != InnerNetClient.GameStates.Started || client.IsGameOver
                || MeetingHud.Instance != null || ExileController.Instance != null || Time.unscaledTime >= until) return "";
            return waiting ? ModTranslation.GetString("TeleporterWaitingText", Mathf.CeilToInt(until - Time.unscaledTime))
                : ModTranslation.GetString("TeleporterTeleportText", destination);
        }
    }

    internal static void Start(float seconds)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)) return;
        gameId = AmongUsClient.Instance.GameId;
        waiting = true;
        until = Time.unscaledTime + Mathf.Max(0f, seconds);
        SHRRoleNameDisplay.Refresh();
    }

    internal static void Complete(PlayerControl target)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)) return;
        gameId = AmongUsClient.Instance.GameId;
        waiting = false;
        destination = target?.Data == null ? "Unknown" : SHRCamouflagerController.OriginalName(target);
        until = Time.unscaledTime + 1f;
        SHRRoleNameDisplay.Refresh();
        new LateTask(SHRRoleNameDisplay.Refresh, 1f, "SHR clear teleporter result");
    }

    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.CoStartGame))]
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd))]
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnDisconnected))]
    public static class ClearPatch { public static void Prefix() { until = 0f; destination = null; } }
}
