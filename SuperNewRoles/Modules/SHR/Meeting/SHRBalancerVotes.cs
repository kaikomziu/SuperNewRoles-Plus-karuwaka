using System.Collections.Generic;
using System;
using System.Linq;
using HarmonyLib;
using InnerNet;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Crewmate;
using UnityEngine;
using AmongUs.GameOptions;

namespace SuperNewRoles.Mode;

internal sealed class SHRBalancerSelection
{
    internal enum Action { Vote, Arm, First, Duplicate, Cancel, Start }
    internal bool Armed { get; private set; }
    internal byte? First { get; private set; }
    internal Action Receive(byte source, byte target)
    {
        if (source == target) { Armed = true; First = null; return Action.Arm; }
        if (!Armed) return Action.Vote;
        if (target >= 252) { Armed = false; First = null; return Action.Cancel; }
        if (!First.HasValue) { First = target; return Action.First; }
        if (First.Value == target) return Action.Duplicate;
        Armed = false;
        return Action.Start;
    }
}

public static class SHRBalancerVotes
{
    private static readonly Dictionary<byte, SHRBalancerSelection> Selections = new();
    private static float meetingStartedAt;
    private static int? nativeVotingTime;
    private static bool nativeRestarted;
    private static bool nativeClockCaptured;
    internal static int? NativeVotingTime => SHRBalancerMeeting.Active
        || MeetingHud.Instance != null && BalancerAbility.BalancingAbility != null ? nativeVotingTime : null;
    internal static int? NativeDiscussionTime => NativeVotingTime.HasValue && nativeRestarted ? 0 : null;

    internal static void RestartNativeClock(float openingWait)
    {
        nativeRestarted = true;
        nativeClockCaptured = false;
        meetingStartedAt = Time.unscaledTime;
        nativeVotingTime = Math.Max(1, (int)Math.Ceiling(Balancer.BalancerVoteTime + 6.5f + openingWait));
    }

    internal static float EpochFromElapsed(float now, float elapsed) => now - Math.Max(0f, elapsed);

    internal static void CaptureNativeClock(float elapsed)
    {
        if (!nativeRestarted || nativeClockCaptured) return;
        meetingStartedAt = EpochFromElapsed(Time.unscaledTime, elapsed);
        nativeClockCaptured = true;
    }

    internal static int VotingTimeForElapsed(float elapsed, int discussion, float remaining)
        => Math.Max(1, (int)Math.Ceiling(Math.Max(0f, elapsed) - discussion + Math.Max(0f, remaining)));

    internal static void SyncNativeTime(float remaining)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)) return;
        int discussion = nativeRestarted ? 0 : GameOptionsManager.Instance.CurrentGameOptions.GetInt(Int32OptionNames.DiscussionTime);
        nativeVotingTime = VotingTimeForElapsed(Time.unscaledTime - meetingStartedAt, discussion, remaining);
        foreach (var viewer in PlayerControl.AllPlayerControls)
            if (SHRPlayerOptions.IsVanillaGuest(viewer)) SHRPlayerOptions.Send(viewer);
    }

    internal static (int Total, float Remaining) AlignVoteDeadline(float elapsed, float duration)
    {
        elapsed = Math.Max(0f, elapsed);
        int total = Math.Max(1, (int)Math.Floor(elapsed + Math.Max(0f, duration)));
        return (total, Math.Max(0f, total - elapsed));
    }

    internal static float BeginNativeVoting(float duration)
    {
        if (!nativeRestarted || !PlayerControl.AllPlayerControls.ToArray().Any(SHRPlayerOptions.IsVanillaGuest)) return duration;
        var aligned = AlignVoteDeadline(Time.unscaledTime - meetingStartedAt, duration);
        nativeVotingTime = aligned.Total;
        foreach (var viewer in PlayerControl.AllPlayerControls)
            if (SHRPlayerOptions.IsVanillaGuest(viewer)) SHRPlayerOptions.Send(viewer);
        return aligned.Remaining;
    }

    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Update))]
    public static class CountdownPatch
    {
        public static void Postfix(MeetingHud __instance)
        {
            var ability = BalancerAbility.BalancingAbility;
            if (!ModeManager.IsMode(ModeId.SuperHostRoles) || ability?.CurrentState != BalancerAbility.BalancerState.WaitVote
                || __instance.state is MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding) return;
            __instance.UpdateTimerText(StringNames.MeetingVotingEnds, Mathf.CeilToInt(ability.SHRRemainingVoteTime));
        }
    }
    internal static bool AcceptVote(bool waiting, byte target, byte left, byte right)
        => waiting && (target == left || target == right);

    internal static float Remaining(float now, float deadline) => Math.Max(0f, deadline - now);

    internal static void Announce(PlayerControl left, PlayerControl right)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)) return;
        string text = ModTranslation.GetString("SHR.Balancer.Pair", SHRCamouflagerController.OriginalName(left),
            SHRCamouflagerController.OriginalName(right));
        foreach (var viewer in PlayerControl.AllPlayerControls)
            if (SHRPlayerOptions.IsVanillaGuest(viewer))
                SHRChatCommands.Reply(viewer, "<size=135%>" + ModTranslation.GetString("SHR.Balancer.VoteTitle") + "</size>", text);
    }

    internal static void ClearNativeVotes()
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles) || MeetingHud.Instance == null) return;
        Selections.Clear();
        foreach (var viewer in PlayerControl.AllPlayerControls.ToArray())
            if (SHRPlayerOptions.IsVanillaGuest(viewer)) MeetingHud.Instance.RpcClearVote(viewer.PlayerId);
    }

    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.CastVote))]
    public static class VotePatch
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix(MeetingHud __instance, [HarmonyArgument(0)] PlayerId source, [HarmonyArgument(1)] PlayerId target)
        {
            if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
                || __instance.state is MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding) return true;
            if (SHRBalancerMeeting.Active)
            {
                __instance.RpcClearVote(source);
                return false;
            }
            if (BalancerAbility.BalancingAbility is { } balancing)
            {
                if (balancing.AcceptVoteSHR(target)) return true;
                __instance.RpcClearVote(source);
                return false;
            }
            var player = ExPlayerControl.ById(source);
            if (player?.Role != RoleId.Balancer || !SHRPlayerOptions.IsVanillaGuest(player.Player) || !player.IsAlive()) return true;
            var ability = player.GetAbility<BalancerAbility>();
            if (ability == null || !ability.HasCount || ability.isAbilityUsed) return true;
            if (!Selections.TryGetValue(source, out var selection)) Selections[source] = selection = new();
            var candidate = ExPlayerControl.ById(target);
            if (target < 252 && target != source && (candidate == null || !candidate.IsAlive() || candidate.Data.Disconnected))
            {
                if (!selection.Armed) return true;
                __instance.RpcClearVote(source);
                return false;
            }
            var action = selection.Receive(source, target);
            if (action == SHRBalancerSelection.Action.Vote) return true;
            __instance.RpcClearVote(source);
            if (action == SHRBalancerSelection.Action.Arm)
                SHRVoteAbilityInstructions.Send(player, "SHR.VoteAbility.BalancerFirst");
            else if (action is SHRBalancerSelection.Action.First or SHRBalancerSelection.Action.Duplicate)
                SHRVoteAbilityInstructions.Send(player, "SHR.VoteAbility.Second");
            if (action == SHRBalancerSelection.Action.Start)
            {
                ability.TryStartSHR(ExPlayerControl.ById(selection.First.Value), candidate);
                Selections.Remove(source);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    public static class ResetPatch
    {
        public static void Prefix()
        {
            Selections.Clear();
            nativeVotingTime = null;
            nativeRestarted = false;
            nativeClockCaptured = false;
            meetingStartedAt = Time.unscaledTime;
        }
    }

    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Close))]
    public static class ClosePatch
    {
        public static void Prefix() { Selections.Clear(); nativeVotingTime = null; nativeRestarted = false; nativeClockCaptured = false; }
    }
}
