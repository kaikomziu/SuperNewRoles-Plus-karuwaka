using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using InnerNet;
using SuperNewRoles.Modules;
using UnityEngine;

namespace SuperNewRoles.Mode;

/// <summary>
/// 試合のふり返り（/replay）。キル・通報・緊急会議・追放などを時系列で記録し、試合後に見られるようにする。
/// 記録は実績サイトの試合詳細にも送る。
/// </summary>
internal static class SHRReplay
{
    internal sealed class Event { public float Time; public string Text; }

    private static readonly List<Event> current = new();
    internal static List<Event> Last { get; private set; } = new();
    private static float startedAt;
    private static bool recording;

    private static bool IsHostSHR => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost
        && ModeManager.IsMode(ModeId.SuperHostRoles);

    internal static string TimeText(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

    private static void Add(string text)
    {
        if (!recording || current.Count >= 80) return;
        current.Add(new Event { Time = Time.unscaledTime - startedAt, Text = text });
    }

    private static string Name(PlayerControl p) => p?.Data?.PlayerName ?? "?";

    // 開始演出が終わった時点を 0:00 にする
    [HarmonyPatch(typeof(IntroCutscene), nameof(IntroCutscene.OnDestroy))]
    public static class StartPatch
    {
        public static void Postfix()
        {
            if (!IsHostSHR) return;
            current.Clear();
            startedAt = Time.unscaledTime;
            recording = true;
        }
    }

    [HarmonyPatch(typeof(MurderDataManager), nameof(MurderDataManager.AddMurderData))]
    public static class KillPatch
    {
        public static void Postfix(ExPlayerControl killer, ExPlayerControl target)
        {
            if (!IsHostSHR || target?.Data == null) return;
            if (killer == null || killer == target) Add($"{target.Data.PlayerName} が死亡");
            else Add($"{killer.Data?.PlayerName ?? "?"} が {target.Data.PlayerName} をキル");
        }
    }

    // ホストのところで実際に会議が始まるときに呼ばれる
    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.ReportDeadBody))]
    public static class ReportPatch
    {
        public static void Prefix(PlayerControl __instance, NetworkedPlayerInfo target)
        {
            if (!IsHostSHR || AmongUsClient.Instance.GameState != InnerNetClient.GameStates.Started || MeetingHud.Instance != null) return;
            Add(target == null ? $"{Name(__instance)} が緊急会議" : $"{Name(__instance)} が {target.PlayerName} の死体を通報");
        }
    }

    [HarmonyPatch(typeof(FinalStatusManager), nameof(FinalStatusManager.SetFinalStatus))]
    public static class StatusPatch
    {
        public static void Postfix(ExPlayerControl exPlayer, FinalStatus finalStatus)
        {
            if (!IsHostSHR || exPlayer?.Data == null) return;
            if (finalStatus == FinalStatus.Exiled) Add($"{exPlayer.Data.PlayerName} が追放");
        }
    }

    // 試合が終わったら確定する
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd))]
    public static class EndPatch
    {
        public static void Postfix()
        {
            if (!IsHostSHR || !recording) return;
            recording = false;
            Add("試合終了");
            Last = current.ToList();
        }
    }

    internal static void Show(PlayerControl source)
    {
        if (Last.Count == 0) { SHRChatCommands.Reply(source, SHRChatCommands.CommanderTitle, "まだふり返りの記録がありません（試合が終わると見られます）。"); return; }
        // 長いと送れないので、20件ずつに分ける
        for (int i = 0; i < Last.Count; i += 20)
        {
            var part = Last.Skip(i).Take(20).Select(e => $"{TimeText(e.Time)} {e.Text}");
            string head = i == 0 ? "<b>前の試合のふり返り</b>\n" : "";
            SHRChatCommands.Reply(source, SHRChatCommands.CommanderTitle, head + "<size=70%>" + string.Join("\n", part) + "</size>");
        }
    }
}

/// <summary>
/// 観戦（/spec）。ロビーで /spec と打った人は、次の試合を役職なしで始めて、開始演出のあとに退場して観戦する。
/// 仕組みは GM と同じ（配役から外し、クルーとして演出を通してから、死体なしで退場させる）。
/// </summary>
internal static class SHRSpectators
{
    private static readonly HashSet<string> codes = new();

    private static bool IsHostSHR => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost
        && ModeManager.IsMode(ModeId.SuperHostRoles);

    internal static void Toggle(PlayerControl source)
    {
        if (AmongUsClient.Instance.GameState != InnerNetClient.GameStates.Joined)
        { SHRChatCommands.Reply(source, SHRChatCommands.CommanderTitle, "/spec はロビーで使えます。"); return; }
        string code = source.Data?.FriendCode;
        if (string.IsNullOrEmpty(code)) return;
        bool on = codes.Add(code);
        if (!on) codes.Remove(code);
        SHRChatCommands.Reply(source, SHRChatCommands.CommanderTitle, on
            ? "次の試合は観戦にします。役職なしで始まり、開始演出のあとに退場して見ていられます。\nやめるときはもう一度 /spec。"
            : "観戦をやめました。次の試合に普通に参加します。");
    }

    /// <summary>次の試合で観戦する人（ホストの GM は含まない）</summary>
    internal static List<PlayerControl> Targets() => !IsHostSHR ? new() : PlayerControl.AllPlayerControls.ToArray()
        .Where(p => p != null && !p.AmOwner && p.Data != null && !p.Data.Disconnected && codes.Contains(p.Data.FriendCode)).ToList();

    internal static bool IsSpectator(PlayerControl p) => p?.Data != null && codes.Contains(p.Data.FriendCode);

    internal static int Count => codes.Count;
}
