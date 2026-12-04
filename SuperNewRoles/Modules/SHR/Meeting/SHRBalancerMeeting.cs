using System;
using HarmonyLib;
using InnerNet;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles.Crewmate;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SuperNewRoles.Mode;

internal sealed class SHRMeetingRestartState
{
    internal uint OriginalMeetingId { get; }
    internal uint? NewMeetingId { get; private set; }
    internal bool ResumeRequested { get; private set; }
    internal SHRMeetingRestartState(uint originalMeetingId) => OriginalMeetingId = originalMeetingId;
    internal bool BindNewMeeting(uint meetingId)
    {
        if (meetingId == OriginalMeetingId || NewMeetingId.HasValue && NewMeetingId.Value != meetingId) return false;
        NewMeetingId = meetingId;
        return true;
    }
    internal void RequestResume() => ResumeRequested = true;
    internal bool CanResume(uint currentMeetingId, bool introductionComplete)
        => ResumeRequested && NewMeetingId == currentMeetingId && introductionComplete;
}

public static class SHRBalancerMeeting
{
    private sealed record Transition(int GameId, ExPlayerControl Source,
        PlayerControl Left, PlayerControl Right, ulong AbilityId, float StartedAt, SHRMeetingRestartState State)
    {
        internal float NewMeetingStartedAt;
        internal bool NewMeetingStarted;
    }
    private static Transition pending;
    private static GameObject overlay;
    private static TextMeshProUGUI message;
    internal static bool Active => pending != null;

    internal static string Dots(float elapsed) => new('.', 1 + (Math.Max(0, (int)(elapsed / 0.4f)) % 3));
    internal static float OpeningWait(int ping) => 4.5f + Math.Clamp(ping, 0, 2000) / 500f;

    internal static void Begin(ExPlayerControl source, PlayerControl left, PlayerControl right, ulong abilityId)
    {
        if (Active || source?.Data == null || left?.Data == null || right?.Data == null || MeetingHud.Instance == null) return;
        var client = AmongUsClient.Instance;
        var oldMeeting = MeetingHud.Instance;
        pending = new Transition(client.GameId, source, left, right, abilityId, Time.unscaledTime,
            new SHRMeetingRestartState(oldMeeting.NetId));
        var transition = pending;
        ShowOverlay(oldMeeting);
        if (!client.AmHost) return;
        SHRMeetingChat.Restore();
        oldMeeting.Despawn();
        if (oldMeeting != null)
        {
            oldMeeting.DespawnOnDestroy = false;
            Object.Destroy(oldMeeting.gameObject);
        }
        new LateTask(() =>
        {
            if (!IsCurrent(transition)) return;
            try
            {
                var reporter = PlayerControl.LocalPlayer;
                if (reporter?.Data == null || HudManager.Instance == null) { Clear(); return; }
                SHRBalancerVotes.RestartNativeClock(OpeningWait(client.Ping));
                foreach (var viewer in PlayerControl.AllPlayerControls)
                    if (SHRPlayerOptions.IsVanillaGuest(viewer)) SHRPlayerOptions.Send(viewer);
                MeetingRoomManager.Instance.AssignSelf(reporter, null);
                HudManager.Instance.OpenMeetingRoom(reporter);
                reporter.RpcStartMeeting(null);
                Logger.Info($"Opened a new meeting for all players: old={transition.State.OriginalMeetingId} new={MeetingHud.Instance?.NetId}", "SHR.Balancer");
            }
            catch (Exception error)
            {
                Logger.Error($"SHR balancer meeting reopen failed: {error}");
                Clear();
            }
        }, 0.35f, "SHR balancer open a new meeting");
    }

    private static bool IsCurrent(Transition transition)
        => ReferenceEquals(pending, transition) && AmongUsClient.Instance?.GameId == transition.GameId
            && AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started && !AmongUsClient.Instance.IsGameOver
            && ModeManager.IsMode(ModeId.SuperHostRoles);

    [CustomRPC]
    public static void RpcResume(ExPlayerControl source, PlayerControl left, PlayerControl right, ulong abilityId, uint meetingId)
    {
        var transition = pending;
        if (transition == null || !IsCurrent(transition) || transition.State.OriginalMeetingId != meetingId
            || transition.Source != source || transition.AbilityId != abilityId) return;
        transition.State.RequestResume();
        TryResume(transition);
    }

    private static void TryResume(Transition transition)
    {
        var meeting = MeetingHud.Instance;
        if (!IsCurrent(transition) || !transition.NewMeetingStarted || meeting == null
            || !transition.State.CanResume(meeting.NetId, meeting.state is MeetingHud.MeetingStates.Discussion
                or MeetingHud.MeetingStates.NotVoted or MeetingHud.MeetingStates.Voted)) return;
        Clear();
        if (transition.Source.GetAbility(transition.AbilityId) is BalancerAbility ability)
            ability.StartAbility(transition.Source, transition.Left, transition.Right);
        SHRMeetingChat.Refresh();
    }

    private static void OnMeetingStarted(MeetingHud meeting)
    {
        var transition = pending;
        if (transition == null || !IsCurrent(transition) || transition.NewMeetingStarted
            || !transition.State.BindNewMeeting(meeting.NetId)) return;
        transition.NewMeetingStarted = true;
        transition.NewMeetingStartedAt = Time.unscaledTime;
        if (AmongUsClient.Instance.AmHost)
        {
            SHRBalancerVotes.RestartNativeClock(OpeningWait(AmongUsClient.Instance.Ping));
            foreach (var viewer in PlayerControl.AllPlayerControls)
                if (SHRPlayerOptions.IsVanillaGuest(viewer)) SHRPlayerOptions.Send(viewer);
        }
    }

    private static void ShowOverlay(MeetingHud meeting)
    {
        var hud = HudManager.Instance;
        if (hud == null || meeting?.TitleText == null) return;
        overlay = new GameObject("SHRBalancerSynchronization");
        overlay.layer = hud.gameObject.layer;
        overlay.AddComponent<RectTransform>();
        var canvas = overlay.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = short.MaxValue;
        var scaler = overlay.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        var background = CreateFullScreenElement("Background").gameObject.AddComponent<Image>();
        background.color = Color.black;
        background.raycastTarget = false;
        message = CreateFullScreenElement("Message").gameObject.AddComponent<TextMeshProUGUI>();
        message.font = meeting.TitleText.font;
        message.alignment = TextAlignmentOptions.Center;
        message.enableAutoSizing = false;
        message.enableWordWrapping = false;
        message.overflowMode = TextOverflowModes.Overflow;
        message.maxVisibleCharacters = int.MaxValue;
        message.fontSize = 36f;
        message.color = Color.white;
        message.raycastTarget = false;
        message.text = ModTranslation.GetString("SHR.Balancer.Synchronizing") + ".";
        hud.Chat?.ForceClosed();

        RectTransform CreateFullScreenElement(string name)
        {
            var child = new GameObject(name);
            child.layer = overlay.layer;
            var rect = child.AddComponent<RectTransform>();
            rect.SetParent(overlay.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }
    }

    internal static void Clear()
    {
        pending = null;
        if (overlay != null) Object.Destroy(overlay);
        message = null;
        overlay = null;
    }

    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    public static class UpdatePatch
    {
        public static void Postfix()
        {
            var transition = pending;
            if (transition == null) return;
            if (!IsCurrent(transition)) { Clear(); return; }
            if (Time.unscaledTime - transition.StartedAt > 20f)
            {
                Logger.Error("SHR balancer meeting synchronization timed out.");
                Clear();
                return;
            }
            var meeting = MeetingHud.Instance;
            if (AmongUsClient.Instance.AmHost && transition.NewMeetingStarted && meeting != null
                && meeting.NetId == transition.State.NewMeetingId && meeting.state != MeetingHud.MeetingStates.Animating)
                SHRBalancerVotes.CaptureNativeClock(meeting.discussionTimer);
            if (AmongUsClient.Instance.AmHost && transition.NewMeetingStarted && !transition.State.ResumeRequested
                && meeting != null && meeting.NetId == transition.State.NewMeetingId
                && meeting.state is MeetingHud.MeetingStates.Discussion or MeetingHud.MeetingStates.NotVoted or MeetingHud.MeetingStates.Voted
                && Time.unscaledTime - transition.NewMeetingStartedAt >= OpeningWait(AmongUsClient.Instance.Ping))
                RpcResume(transition.Source, transition.Left, transition.Right, transition.AbilityId, transition.State.OriginalMeetingId);
            if (!ReferenceEquals(pending, transition)) return;
            TryResume(transition);
            if (message != null)
                message.text = ModTranslation.GetString("SHR.Balancer.Synchronizing") + Dots(Time.unscaledTime - transition.StartedAt);
        }
    }

    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Select))]
    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Confirm))]
    public static class BlockInputPatch { public static bool Prefix() => !Active; }

    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    public static class StartPatch
    {
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(MeetingHud __instance) => OnMeetingStarted(__instance);
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd))]
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnDisconnected))]
    public static class CleanupPatch { public static void Prefix() => Clear(); }
}
