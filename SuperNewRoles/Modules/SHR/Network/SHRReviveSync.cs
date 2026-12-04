using AmongUs.GameOptions;
using System;
using System.Collections.Generic;
using HarmonyLib;
using InnerNet;
using SuperNewRoles.Modules;

namespace SuperNewRoles.Mode;

internal static class SHRReviveSync
{
    private sealed record Restoration(PlayerControl Subject, PlayerControl Viewer, int GameId);
    private static readonly Dictionary<(byte Subject, byte Viewer), Restoration> Pending = new();

    internal static bool CanRestore(bool connected, bool alive, bool started, bool gameOver)
        => connected && alive && started && !gameOver;

    internal static void WriteRestoreSequence(RoleTypes aliveRole, Action<RoleTypes, bool> state, Action<RoleTypes> role,
        Action<Action> afterRole)
    {
        state(RoleTypes.CrewmateGhost, true);
        role(aliveRole);
        afterRole(() => state(aliveRole, false));
    }

    internal static bool IsRestoring(PlayerControl subject, PlayerControl viewer)
        => subject?.Data != null && viewer?.Data != null && !subject.Data.IsDead
            && Pending.TryGetValue((subject.PlayerId, viewer.PlayerId), out var restoration)
            && restoration.Subject == subject && restoration.Viewer == viewer
            && AmongUsClient.Instance?.GameId == restoration.GameId;

    internal static void NotifyRevived(ExPlayerControl player)
    {
        var client = AmongUsClient.Instance;
        if (client?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles) || player?.Data == null
            || !CanRestore(!player.Data.Disconnected, player.IsAlive(),
                client.GameState == InnerNetClient.GameStates.Started, client.IsGameOver)) return;
        if (SHRAntiBlackout.DeferRevive(player.Player)) return;
        foreach (var viewer in PlayerControl.AllPlayerControls)
            if (SHRPlayerOptions.IsVanillaGuest(viewer)) RestoreViewer(player.Player, viewer);
        SHRPlayerOptions.Send(player.Player);
        SHRRoleNameDisplay.Refresh();
        SHRRedRidingHoodGhosts.Refresh(player.Player);
    }

    internal static void RestoreViewer(PlayerControl subject, PlayerControl viewer)
    {
        if (!SHRPlayerOptions.IsVanillaGuest(viewer) || subject?.Data == null
            || subject.Data.Disconnected || subject.Data.IsDead) return;
        var role = SHRMeetingChat.GetCurrentViewRole(viewer, subject);
        var key = (subject.PlayerId, viewer.PlayerId);
        var restoration = new Restoration(subject, viewer, AmongUsClient.Instance.GameId);
        Pending[key] = restoration;
        WriteRestoreSequence(role,
            (viewRole, dead) => SHRMeetingChat.SendState(viewer, subject, hide: false, overrideRole: viewRole, overrideDead: dead),
            viewRole => SHRTestRoleAbility.SendRoleView(subject, viewer, viewRole, allowDuringTransition: true),
            finish => new LateTask(() =>
            {
                if (!Pending.TryGetValue(key, out var current) || !ReferenceEquals(current, restoration)) return;
                Pending.Remove(key);
                var client = AmongUsClient.Instance;
                if (client?.AmHost != true || client.GameId != restoration.GameId
                    || !ModeManager.IsMode(ModeId.SuperHostRoles) || client.IsGameOver
                    || client.GameState != InnerNetClient.GameStates.Started || subject?.Data == null
                    || subject.Data.Disconnected || subject.Data.IsDead || viewer?.Data == null || viewer.Data.Disconnected) return;
                finish();
            }, 0.25f, "SHR finish native revival"));
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.CoStartGame))]
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd))]
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnDisconnected))]
    public static class CleanupPatch { public static void Prefix() => Pending.Clear(); }
}
