using System;
using System.Text;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles.Ability;
using UnityEngine;

namespace SuperNewRoles.Mode;

/// <summary>
/// SHR で MOD 未導入の人の名前欄に出す補助表示。
/// ・役職ナビ: 試合開始時と会議明けに、能力の操作方法を数秒だけ出す
/// ・クールダウン: 能力の残り秒数を出す
/// ・会議中ヒント: 生存している陣営ごとの人数を出す
/// </summary>
internal static class SHRAbilityGuide
{
    // 試合開始時はイントロ(約7秒)の分も含めて長めに出す
    private const float StartNavSeconds = 18f;
    private const float WrapUpNavSeconds = 8f;
    private static float navUntil;
    private static bool startNavShown;

    internal static void Reset()
    {
        navUntil = 0f;
        startNavShown = false;
    }

    /// <summary>試合中に毎回呼ぶ。最初の1回で開始時のナビ表示を始める。</summary>
    internal static void OnUpdate()
    {
        if (startNavShown) return;
        startNavShown = true;
        navUntil = Time.unscaledTime + StartNavSeconds;
    }

    internal static void OnMeetingClosed() => navUntil = Time.unscaledTime + WrapUpNavSeconds;

    private static bool NavActive => Time.unscaledTime < navUntil;

    /// <summary>役職ナビ。表示期間外や能力が無ければ空文字。</summary>
    internal static string NavText(ExPlayerControl player)
    {
        if (!SHRUserFiles.GetBool("AbilityGuide", true)) return "";
        if (!NavActive || player == null) return "";
        SHRAbilityTrigger triggers = 0;
        foreach (var ability in player.GetAbilities<SHRAbilityTriggerAbility>())
            triggers |= ability.Triggers;
        if (triggers == 0) return "";

        var builder = new StringBuilder();
        Append(builder, triggers, SHRAbilityTrigger.Pet, "SHRGuide.Pet");
        Append(builder, triggers, SHRAbilityTrigger.Phantom, "SHRGuide.Phantom");
        Append(builder, triggers, SHRAbilityTrigger.Shapeshift, "SHRGuide.Shapeshift");
        Append(builder, triggers, SHRAbilityTrigger.ShapeshiftSelf, "SHRGuide.ShapeshiftSelf");
        return "\n<size=60%>" + ModHelpers.Cs(Color.cyan, builder.ToString()) + "</size>";
    }

    private static void Append(StringBuilder builder, SHRAbilityTrigger triggers, SHRAbilityTrigger flag, string key)
    {
        if (!triggers.HasFlag(flag)) return;
        if (builder.Length > 0) builder.Append(" / ");
        builder.Append(ModTranslation.GetString(key));
    }

    /// <summary>能力の残りクールダウン。1秒未満(連打防止の待ち)は出さない。</summary>
    internal static string CooldownText(ExPlayerControl player)
    {
        if (!SHRUserFiles.GetBool("AbilityGuide", true)) return "";
        if (player == null) return "";
        float remaining = 0f;
        float now = Time.unscaledTime;
        foreach (var ability in player.GetAbilities<SHRAbilityTriggerAbility>())
            remaining = Math.Max(remaining, ability.RemainingCooldown(now));
        if (remaining < 1f) return "";
        // 名前は0.5秒ごとに送り直すので、整数秒にして送信回数を抑える
        int seconds = Mathf.CeilToInt(remaining);
        return " " + ModHelpers.Cs(Color.gray, "[" + ModTranslation.GetString("SHRGuide.Cooldown") + " " + seconds + "s]");
    }

    /// <summary>会議中だけ出す、生存している陣営ごとの人数。</summary>
    internal static string MeetingHintText(bool inMeeting)
    {
        if (!SHRUserFiles.GetBool("AbilityGuide", true)) return "";
        if (!inMeeting) return "";
        int crew = 0, impostor = 0, neutral = 0;
        foreach (var player in ExPlayerControl.ExPlayerControls)
        {
            if (player?.Data == null || player.Data.Disconnected || !player.IsAlive()) continue;
            if ((player.roleBase?.AssignedTeam == SuperNewRoles.Roles.AssignedTeamType.Impostor || player.IsImpostor())) impostor++;
            else if (player.IsNeutral()) neutral++;
            else crew++;
        }
        string text = ModTranslation.GetString("SHRGuide.MeetingHint")
            .Replace("{crew}", crew.ToString())
            .Replace("{impostor}", impostor.ToString())
            .Replace("{neutral}", neutral.ToString());
        return "\n<size=60%>" + ModHelpers.Cs(Color.yellow, text) + "</size>";
    }
}
