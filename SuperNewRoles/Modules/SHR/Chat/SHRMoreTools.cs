using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using InnerNet;
using SuperNewRoles.CustomOptions;
using SuperNewRoles.CustomOptions.Categories;
using SuperNewRoles.Modules;
using SuperNewRoles.Patches;
using SuperNewRoles.Roles;
using UnityEngine;

namespace SuperNewRoles.Mode;

/// <summary>
/// ゲーム内の「モード設定 > SuperHostRoles」に出す、この改造版の設定。
/// ここにある項目は settings.txt より優先される。
/// </summary>
public static class SHRModeOptions
{
    private const DisplayModeId Mode = DisplayModeId.SuperHostRolesOnly;
    private const string Parent = nameof(Categories.ModeOption);

    [CustomOptionBool("SHRPlusAnnounceTeamCounts", true, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static bool SHRPlusAnnounceTeamCounts;

    [CustomOptionBool("SHRPlusGameSummary", true, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static bool SHRPlusGameSummary;

    [CustomOptionBool("SHRPlusKillLog", true, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static bool SHRPlusKillLog;

    [CustomOptionBool("SHRPlusAbilityGuide", true, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static bool SHRPlusAbilityGuide;

    [CustomOptionBool("SHRPlusSendRulesOnJoin", true, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static bool SHRPlusSendRulesOnJoin;

    [CustomOptionBool("SHRPlusDeathCommand", true, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static bool SHRPlusDeathCommand;

    [CustomOptionBool("SHRPlusKillCountCommand", false, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static bool SHRPlusKillCountCommand;

    [CustomOptionBool("SHRPlusAfkEnabled", true, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static bool SHRPlusAfkEnabled;

    [CustomOptionInt("SHRPlusAfkSeconds", 10, 300, 10, 60, displayMode: Mode, parentFieldName: nameof(SHRPlusAfkEnabled), parentActiveValue: true)]
    public static int SHRPlusAfkSeconds;

    [CustomOptionInt("SHRPlusAutoStartPlayers", 0, 15, 1, 0, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static int SHRPlusAutoStartPlayers;

    [CustomOptionInt("SHRPlusAutoStartSeconds", 5, 60, 5, 15, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static int SHRPlusAutoStartSeconds;

    [CustomOptionInt("SHRPlusNgWordKickCount", 1, 10, 1, 3, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static int SHRPlusNgWordKickCount;

    [CustomOptionInt("SHRPlusMinLevel", 0, 100, 1, 0, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static int SHRPlusMinLevel;

    [CustomOptionInt("SHRPlusAutoPlayAgainSeconds", 0, 60, 5, 0, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static int SHRPlusAutoPlayAgainSeconds;

    [CustomOptionInt("SHRPlusAnnounceMinutes", 0, 30, 1, 0, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static int SHRPlusAnnounceMinutes;

    [CustomOptionBool("SHRPlusMvp", true, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles)]
    public static bool SHRPlusMvp;

    [CustomOptionInt("SHRPlusDleksPercent", 0, 100, 10, 0, displayMode: Mode, parentFieldName: Parent, parentActiveValue: ModeId.SuperHostRoles, suffix: "%")]
    public static int SHRPlusDleksPercent;

    /// <summary>settings.txt の名前で、ゲーム内の設定値を返す</summary>
    internal static bool TryGet(string key, out object value)
    {
        value = key switch
        {
            "AnnounceTeamCounts" => SHRPlusAnnounceTeamCounts,
            "GameSummary" => SHRPlusGameSummary,
            "KillLog" => SHRPlusKillLog,
            "AbilityGuide" => SHRPlusAbilityGuide,
            "SendRulesOnJoin" => SHRPlusSendRulesOnJoin,
            "DeathCommand" => SHRPlusDeathCommand,
            "KillCountCommand" => SHRPlusKillCountCommand,
            "AfkEnabled" => SHRPlusAfkEnabled,
            "AfkSeconds" => (float)SHRPlusAfkSeconds,
            "AutoStartPlayers" => (float)SHRPlusAutoStartPlayers,
            "AutoStartSeconds" => (float)SHRPlusAutoStartSeconds,
            "NgWordKickCount" => (float)SHRPlusNgWordKickCount,
            "MinLevel" => (float)SHRPlusMinLevel,
            _ => null,
        };
        return value != null;
    }
}

/// <summary>
/// 死因・ささやき・残り人数・死亡ログ・準備確認・前回の結果・レベル制限・AFK 免除・会議の投票・称号・連勝。
/// </summary>
internal static class SHRMoreTools
{
    private static bool IsHostSHR => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost
        && ModeManager.IsMode(ModeId.SuperHostRoles);
    private static bool InGame => AmongUsClient.Instance?.GameState == InnerNetClient.GameStates.Started;
    private static bool InLobby => AmongUsClient.Instance?.GameState == InnerNetClient.GameStates.Joined;
    private static bool InMeeting => MeetingHud.Instance != null;
    private static void Say(PlayerControl to, string text) => SHRChatCommands.Reply(to, SHRChatCommands.CommanderTitle, text);

    // ================= 死亡の記録（/death と試合後の死亡ログ） =================
    private sealed class Death
    {
        public byte Id; public string Name; public float Time; public FinalStatus Status; public string Killer;
    }
    private static readonly List<Death> deaths = new();
    internal static readonly Dictionary<byte, int> gameKills = new();
    private static float gameStartedAt;

    [HarmonyPatch(typeof(IntroCutscene), nameof(IntroCutscene.CoBegin))]
    public static class GameStartPatch
    {
        public static void Postfix()
        {
            deaths.Clear();
            gameKills.Clear();
            gameStartedAt = Time.unscaledTime;
            AfkExempt.Clear();
        }
    }

    [HarmonyPatch(typeof(FinalStatusManager), nameof(FinalStatusManager.SetFinalStatus))]
    public static class RecordDeathPatch
    {
        public static void Postfix(ExPlayerControl exPlayer, FinalStatus finalStatus)
        {
            if (!IsHostSHR || !InGame || exPlayer?.Data == null || finalStatus == FinalStatus.Alive) return;
            var death = deaths.FirstOrDefault(d => d.Id == exPlayer.PlayerId);
            if (death == null)
                deaths.Add(death = new Death { Id = exPlayer.PlayerId, Name = exPlayer.Data.PlayerName, Time = Time.unscaledTime - gameStartedAt });
            death.Status = finalStatus;
        }
    }

    [HarmonyPatch(typeof(MurderDataManager), nameof(MurderDataManager.AddMurderData))]
    public static class RecordKillerPatch
    {
        public static void Postfix(ExPlayerControl killer, ExPlayerControl target)
        {
            if (!IsHostSHR || target == null) return;
            var death = deaths.FirstOrDefault(d => d.Id == target.PlayerId);
            if (death != null && killer?.Data != null && killer != target) death.Killer = killer.Data.PlayerName;
            if (killer != null && killer != target) gameKills[killer.PlayerId] = gameKills.GetValueOrDefault(killer.PlayerId) + 1;
        }
    }

    private static string StatusName(FinalStatus status) => ModTranslation.GetString("FinalStatus." + status);
    private static string TimeText(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

    /// <summary>1. /death：死んだ人だけ、自分の死因を見られる</summary>
    internal static void DeathCommand(PlayerControl source)
    {
        if (!SHRUserFiles.GetBool("DeathCommand", true)) { Say(source, "/death は今オフになっています。"); return; }
        if (!InGame || source.Data == null || !source.Data.IsDead) { Say(source, "/death は試合中に死んだあとで使えます。"); return; }
        var death = deaths.FirstOrDefault(d => d.Id == source.PlayerId);
        if (death == null) { Say(source, "死因の記録が見つかりませんでした。"); return; }
        string killer = death.Killer != null ? $"\n相手: <b>{death.Killer}</b>" : "";
        string role = "";
        if (death.Killer != null)
        {
            var k = ExPlayerControl.ExPlayerControls.FirstOrDefault(p => p?.Data?.PlayerName == death.Killer);
            if (k != null) role = $"（{ModHelpers.Cs(k.roleBase.RoleColor, CustomRoleManager.GetRoleName(k.Role))}）";
        }
        Say(source, $"<b>あなたの死因</b>\n{StatusName(death.Status)}（開始から {TimeText(death.Time)}）{killer}{role}");
    }

    /// <summary>4. 試合後の死亡ログ</summary>
    private static string lastKillLog;
    internal static void CaptureKillLog()
    {
        if (deaths.Count == 0) { lastKillLog = null; return; }
        var text = new StringBuilder("<b>死亡ログ</b>\n<size=75%>");
        foreach (var d in deaths.OrderBy(d => d.Time))
            text.Append($"{TimeText(d.Time)} {d.Name} … {StatusName(d.Status)}{(d.Killer != null ? $"（{d.Killer}）" : "")}\n");
        lastKillLog = text.ToString().TrimEnd() + "</size>";
    }

    // ================= 2. ささやき =================
    internal static void Whisper(PlayerControl source, string argument)
    {
        var parts = argument.Trim().Split(new[] { ' ', '　' }, 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) { Say(source, "使い方: /ws 番号・色・名前 内容（その人にだけ届きます）"); return; }
        if (InGame && !InMeeting) { Say(source, "/ws はロビーと会議中だけ使えます。"); return; }
        var target = SHRModerators.FindByColorOrName(parts[0]);
        if (target == null || target == source) { Say(source, "相手が見つかりません。/players で番号を確かめてください。"); return; }
        bool sourceDead = InGame && source.Data.IsDead;
        if (sourceDead && !target.Data.IsDead) { Say(source, "死んでいると、生きている人にはささやけません。"); return; }
        SHRRoomTools.HideCommandFromOthers(source);
        string text = parts[1].Length > 120 ? parts[1][..120] : parts[1];
        string title = $"<color=#b07cff>ささやき</color> {source.Data.PlayerName} → {target.Data.PlayerName}";
        if (target.AmOwner) SHRMeetingChat.ShowLocalSystemMessage(text, title);
        else SHRChatCommands.Reply(target, title, text);
        if (source.AmOwner) SHRMeetingChat.ShowLocalSystemMessage(text, title);
        else SHRChatCommands.Reply(source, title, text);
    }

    // ================= 3. /kcount 残り人数 =================
    internal static void KillCount(PlayerControl source)
    {
        if (!SHRUserFiles.GetBool("KillCountCommand", false)) { Say(source, "/kcount は今オフになっています。"); return; }
        if (!InMeeting) { Say(source, "/kcount は会議中だけ使えます。"); return; }
        int crew = 0, impostor = 0, neutral = 0;
        foreach (var p in ExPlayerControl.ExPlayerControls)
        {
            if (p?.Data == null || p.Data.Disconnected || p.Data.IsDead) continue;
            if (p.roleBase?.AssignedTeam == AssignedTeamType.Impostor || p.IsImpostor()) impostor++;
            else if (p.IsNeutral()) neutral++;
            else crew++;
        }
        Say(source, $"<b>生存人数</b>\nクルー側 {crew} / インポスター {impostor} / 第三陣営 {neutral}");
    }

    // ================= 5. 準備確認 =================
    private static readonly HashSet<byte> ready = new();
    private static float readyUntil = -1f;

    internal static void ReadyCheck(PlayerControl source)
    {
        if (!InLobby) { Say(source, "/ready はロビーだけで使えます。"); return; }
        ready.Clear();
        readyUntil = Time.unscaledTime + 120f;
        SHRChatCommands.AnnounceToAll($"{source.Data.PlayerName} が準備確認をしています\n準備OKなら <b>/ok</b> と打ってください");
    }

    internal static void ReadyOk(PlayerControl source)
    {
        if (readyUntil < 0f || Time.unscaledTime > readyUntil || !InLobby) { Say(source, "今は準備確認をしていません。"); return; }
        if (!ready.Add(source.PlayerId)) return;
        var players = SHRModerators.Numbered();
        int total = players.Length;
        int count = players.Count(p => ready.Contains(p.PlayerId));
        if (count >= total)
        {
            readyUntil = -1f;
            SHRChatCommands.AnnounceToAll($"<color=#2e8b57>全員準備OK！</color>（{count}/{total}）");
            return;
        }
        string waiting = string.Join(" ", players.Where(p => !ready.Contains(p.PlayerId)).Select(p => p.Data.PlayerName));
        SHRMeetingChat.ShowLocalSystemMessage($"準備OK {count}/{total}\nまだ: {waiting}", SHRChatCommands.CommanderTitle);
        if (!source.AmOwner) Say(source, $"準備OKを受け付けました（{count}/{total}）");
    }

    // ================= 7. レベル制限 =================
    private static float nextLevelCheck;
    private static readonly HashSet<int> levelKicked = new();
    private static void UpdateLevel()
    {
        int min = (int)SHRUserFiles.GetFloat("MinLevel", 0f, 0f, 100f);
        if (min <= 0 || Time.unscaledTime < nextLevelCheck) return;
        nextLevelCheck = Time.unscaledTime + 2f;
        foreach (var player in PlayerControl.AllPlayerControls.ToArray())
        {
            if (player?.Data == null || player.AmOwner || player.Data.Disconnected || SHRModerators.IsModerator(player)) continue;
            uint level = player.Data.PlayerLevel + 1;
            // 入ってきた直後はレベルがまだ届いていないことがあるので 0 は見送る
            if (player.Data.PlayerLevel == 0 || level >= min) continue;
            int id = AmongUsClient.Instance.GetClientIdFromCharacter(player);
            if (id < 0 || !levelKicked.Add(id)) continue;
            SHRChatCommands.AnnounceToAll($"{player.Data.PlayerName} はレベル {level} のためキックしました（レベル {min} 以上で参加できます）");
            AmongUsClient.Instance.KickPlayer(id, false);
        }
    }

    // ================= 8. AFK 免除 =================
    internal static readonly HashSet<byte> AfkExempt = new();
    internal static void ToggleAfk(PlayerControl source)
    {
        if (AfkExempt.Remove(source.PlayerId)) Say(source, "AFK 免除を解除しました。");
        else
        {
            AfkExempt.Add(source.PlayerId);
            Say(source, "AFK 判定の対象から外しました（この試合のあいだ）。もう一度 /afk で解除。");
        }
    }

    // ================= 10. 会議中の投票アンケート =================
    internal static void MeetingVote(PlayerControl source)
    {
        if (!InMeeting) { Say(source, "/mv は会議中だけ使えます。"); return; }
        var alive = SHRModerators.Numbered().Where(p => !p.Data.IsDead).Select(p => p.Data.PlayerName).ToList();
        alive.Add("スキップ");
        SHRExtras.StartVote("誰に投票する？（アンケート）", alive.ToArray());
    }

    // ================= 11. 称号 / 12. 連勝 =================
    private const string TitleFile = "titles.txt";
    private sealed class Record { public int Games, Wins, ImpWins, CrewSurviveWins, NeutralWins, Streak, BestStreak, Kills, Survived, Exiled, CrewWins, Losses, LoseStreak, BestLoseStreak, Tasks; public HashSet<string> Titles = new(); }
    private static Dictionary<string, Record> records;

    private static readonly (string Id, string Name, Func<Record, bool> Check)[] TitleDefs =
    {
        ("first", "初勝利", r => r.Wins >= 1),
        ("games10", "常連さん（10戦）", r => r.Games >= 10),
        ("games50", "ベテラン（50戦）", r => r.Games >= 50),
        ("imp3", "影の実力者（インポスター3勝）", r => r.ImpWins >= 3),
        ("imp10", "インポスターの鑑（インポスター10勝）", r => r.ImpWins >= 10),
        ("crew3", "生き残りの達人（クルー生存勝利3回）", r => r.CrewSurviveWins >= 3),
        ("neutral1", "わが道を行く（第三陣営で勝利）", r => r.NeutralWins >= 1),
        ("streak3", "波に乗る（3連勝）", r => r.BestStreak >= 3),
        ("streak5", "止まらない（5連勝）", r => r.BestStreak >= 5),
        // ---- 追加分 ----
        ("hello", "はじめまして（初参加）", r => r.Games >= 1),
        ("games100", "主（100戦）", r => r.Games >= 100),
        ("games300", "生ける伝説（300戦）", r => r.Games >= 300),
        ("wins10", "勝ち慣れ（10勝）", r => r.Wins >= 10),
        ("wins50", "常勝（50勝）", r => r.Wins >= 50),
        ("wins100", "百戦錬磨（100勝）", r => r.Wins >= 100),
        ("crew10", "船の守り手（クルー10勝）", r => r.CrewWins >= 10),
        ("crew30", "宇宙船の英雄（クルー30勝）", r => r.CrewWins >= 30),
        ("imp30", "恐怖の象徴（インポスター30勝）", r => r.ImpWins >= 30),
        ("neutral5", "第三の勢力（第三陣営5勝）", r => r.NeutralWins >= 5),
        ("neutral15", "混沌の支配者（第三陣営15勝）", r => r.NeutralWins >= 15),
        ("survive10", "しぶとい（生存10回）", r => r.Survived >= 10),
        ("survive50", "不死身（生存50回）", r => r.Survived >= 50),
        ("kill1", "初キル", r => r.Kills >= 1),
        ("kill10", "ハンター（10キル）", r => r.Kills >= 10),
        ("kill50", "処刑人（50キル）", r => r.Kills >= 50),
        ("kill100", "死神（100キル）", r => r.Kills >= 100),
        ("exiled10", "吊られ慣れ（追放10回）", r => r.Exiled >= 10),
        ("tasks100", "働き者（タスク100個）", r => r.Tasks >= 100),
        ("tasks500", "社畜（タスク500個）", r => r.Tasks >= 500),
        ("streak7", "無双（7連勝）", r => r.BestStreak >= 7),
        ("streak10", "神（10連勝）", r => r.BestStreak >= 10),
        ("lose5", "七転び八起き（5連敗）", r => r.BestLoseStreak >= 5),
        ("lose10", "不屈の魂（10連敗）", r => r.BestLoseStreak >= 10),
        ("losses50", "負けても楽しい（50敗）", r => r.Losses >= 50),
    };

    private static void LoadRecords()
    {
        if (records != null) return;
        records = new();
        try
        {
            string path = SHRUserFiles.PathOf(TitleFile);
            if (!File.Exists(path)) return;
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
            {
                var c = line.Split('\t');
                if (c.Length < 8 || line.StartsWith('#')) continue;
                var r = new Record();
                int.TryParse(c[1], out r.Games); int.TryParse(c[2], out r.Wins); int.TryParse(c[3], out r.ImpWins);
                int.TryParse(c[4], out r.CrewSurviveWins); int.TryParse(c[5], out r.NeutralWins);
                int.TryParse(c[6], out r.Streak); int.TryParse(c[7], out r.BestStreak);
                if (c.Length > 8) r.Titles = c[8].Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
                // 追加の数字（古いファイルには無い）
                int Num(int i) => c.Length > i && int.TryParse(c[i], out int v) ? v : 0;
                r.Kills = Num(9); r.Survived = Num(10); r.Exiled = Num(11); r.CrewWins = Num(12);
                r.Losses = Num(13); r.LoseStreak = Num(14); r.BestLoseStreak = Num(15); r.Tasks = Num(16);
                records[c[0]] = r;
            }
        }
        catch (Exception error) { Logger.Error($"SHR titles load: {error}"); }
    }

    private static void SaveRecords()
    {
        try
        {
            var lines = new List<string> { "# 称号と戦績（フレンドコード 試合 勝利 インポスター勝利 クルー生存勝利 第三陣営勝利 連勝 最高連勝 称号）" };
            lines.AddRange(records.Select(kv => string.Join('\t', kv.Key, kv.Value.Games, kv.Value.Wins, kv.Value.ImpWins,
                kv.Value.CrewSurviveWins, kv.Value.NeutralWins, kv.Value.Streak, kv.Value.BestStreak, string.Join(',', kv.Value.Titles),
                kv.Value.Kills, kv.Value.Survived, kv.Value.Exiled, kv.Value.CrewWins, kv.Value.Losses, kv.Value.LoseStreak, kv.Value.BestLoseStreak, kv.Value.Tasks)));
            File.WriteAllLines(SHRUserFiles.PathOf(TitleFile), lines, new UTF8Encoding(false));
        }
        catch (Exception error) { Logger.Error($"SHR titles save: {error}"); }
    }

    // ================= 実績サイト（Supabase）へ送る =================
    // 設定は SHRSettings\supabase.txt（Url / Key / Secret / Enabled）。合言葉が合わないと書き込めない。
    private static readonly Dictionary<string, string> codeNames = new();

    internal static Dictionary<string, string> ReadSupabaseConfig()
    {
        // 接続先と公開用キー（publishable / anon）は埋め込み。公開しても問題ないキーで、
        // 書き込みは各ホストの合言葉（Secret）がないとサーバー側で拒否される
        var config = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Url"] = "https://dopygmihkhdqeybmleao.supabase.co",
            ["Key"] = "sb_publishable_5JfYsgahF7KMePmShtOk7g_GZ7jtCVe",
        };
        string path = SHRUserFiles.PathOf("supabase.txt");
        if (!File.Exists(path)) return config;
        foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
        {
            if (line.TrimStart().StartsWith('#')) continue;
            int eq = line.IndexOf('=');
            if (eq > 0) config[line[..eq].Trim()] = line[(eq + 1)..].Trim();
        }
        if (!config.TryGetValue("Secret", out string secret) || secret.Length == 0)
            config["Secret"] = CreateOwnSecret(path, config);
        return config;
    }

    // 合言葉がなければ自分で作って保存し、サーバーに自分の部屋として登録する（だれでも記録できる）
    private static string CreateOwnSecret(string path, Dictionary<string, string> config)
    {
        string secret = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.AppendAllText(path, $"{Environment.NewLine}# 自動で作った合言葉（人に見せないでください）{Environment.NewLine}Secret={secret}{Environment.NewLine}", new UTF8Encoding(false));
        }
        catch (Exception error) { Logger.Error($"合言葉の保存に失敗: {error.Message}"); return ""; }
        string name = PlayerControl.LocalPlayer?.Data?.PlayerName ?? AmongUs.Data.DataManager.Player.Customization.Name;
        if (name.StartsWith("SHR|")) name = name[4..];
        string url = config["Url"], key = config["Key"];
        string body = $"{{\"p_secret\":{Json(secret)},\"p_name\":{Json(name)}}}";
        try
        {
            using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            http.DefaultRequestHeaders.Add("apikey", key);
            var res = http.PostAsync(url.TrimEnd('/') + "/rest/v1/rpc/shr_register", new System.Net.Http.StringContent(body, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();
            Logger.Info($"実績サイトに部屋を登録: {(int)res.StatusCode}", "SHR.Records");
        }
        catch (Exception error) { Logger.Error($"部屋の登録に失敗: {error.Message}"); }
        return secret;
    }

    internal static string Json(string value)
    {
        var b = new StringBuilder("\"");
        foreach (char c in value ?? "")
        {
            if (c == '"' || c == '\\') b.Append('\\').Append(c);
            else if (c < ' ') b.Append($"\\u{(int)c:x4}");
            else b.Append(c);
        }
        return b.Append('"').ToString();
    }

    private static void UploadRecords()
    {
        var config = ReadSupabaseConfig();
        if (!config.TryGetValue("Url", out string url) || !config.TryGetValue("Key", out string key)
            || !config.TryGetValue("Secret", out string secret) || url.Length == 0 || secret.Length == 0) return;
        if (config.TryGetValue("Enabled", out string enabled) && enabled.ToLowerInvariant() is "off" or "false" or "0") return;
        var items = records.Select(kv =>
        {
            var r = kv.Value;
            string name = codeNames.TryGetValue(kv.Key, out string n) ? n : "";
            string titles = string.Join(",", TitleDefs.Where(d => r.Titles.Contains(d.Id)).Select(d => Json(d.Name)));
            return $"{{\"code\":{Json(kv.Key)},\"name\":{Json(name)},\"games\":{r.Games},\"wins\":{r.Wins},\"imp\":{r.ImpWins},\"crew\":{r.CrewSurviveWins},\"neutral\":{r.NeutralWins},\"streak\":{r.Streak},\"best\":{r.BestStreak},\"kills\":{r.Kills},\"survived\":{r.Survived},\"exiled\":{r.Exiled},\"crewWins\":{r.CrewWins},\"losses\":{r.Losses},\"loseStreak\":{r.LoseStreak},\"bestLoseStreak\":{r.BestLoseStreak},\"tasks\":{r.Tasks},\"titles\":[{titles}]}}";
        }).ToList();
        var bodies = new List<string>();
        for (int i = 0; i < items.Count; i += 50)
            bodies.Add($"{{\"p_secret\":{Json(secret)},\"p_records\":[{string.Join(",", items.Skip(i).Take(50))}]}}");
        System.Threading.Tasks.Task.Run(async () =>
        {
            try
            {
                using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(15) };
                http.DefaultRequestHeaders.Add("apikey", key);
                foreach (string body in bodies)
                {
                    var response = await http.PostAsync(url.TrimEnd('/') + "/rest/v1/rpc/shr_upsert",
                        new System.Net.Http.StringContent(body, Encoding.UTF8, "application/json"));
                    Logger.Info($"実績サイトへ送信: {(int)response.StatusCode}", "SHR.Records");
                }
            }
            catch (Exception error) { Logger.Error($"実績サイトへの送信に失敗: {error.Message}"); }
        });
    }

    private static int lastRecorded = -1;
    private static readonly List<string> pendingAnnouncements = new();

    /// <summary>試合の結果を称号・連勝に反映する（試合終了時に1回）</summary>
    internal static void RecordResult()
    {
        var cond = EndGameManagerSetUpPatch.endGameCondition;
        if (cond == null || cond.IsHaison) return;
        int key = cond.GetHashCode();
        if (key == lastRecorded) return;
        lastRecorded = key;
        LoadRecords();
        foreach (var data in AdditionalTempData.playerRoles)
        {
            var player = ExPlayerControl.ExPlayerControls.FirstOrDefault(p => p.PlayerId == data.PlayerId);
            string code = player?.Data?.FriendCode;
            if (string.IsNullOrEmpty(code) || (player.AmOwner && SHRGameMaster.Active) || SHRSpectators.IsSpectator(player)) continue;
            if (!records.TryGetValue(code, out var r)) records[code] = r = new Record();
            codeNames[code] = data.PlayerName ?? "";
            bool win = cond.winners != null && cond.winners.Contains((byte)data.PlayerId);
            var team = data.roleBase?.AssignedTeam;
            r.Games++;
            r.Kills += gameKills.GetValueOrDefault((byte)data.PlayerId);
            r.Tasks += Math.Max(0, data.TasksCompleted);
            if (data.Status == FinalStatus.Alive) r.Survived++;
            if (data.Status == FinalStatus.Exiled) r.Exiled++;
            if (win)
            {
                r.Wins++;
                r.LoseStreak = 0;
                if (team != AssignedTeamType.Impostor && team != AssignedTeamType.Neutral) r.CrewWins++;
                r.Streak++;
                r.BestStreak = Math.Max(r.BestStreak, r.Streak);
                if (team == AssignedTeamType.Impostor) r.ImpWins++;
                else if (team == AssignedTeamType.Neutral) r.NeutralWins++;
                else if (data.Status == FinalStatus.Alive) r.CrewSurviveWins++;
                if (r.Streak >= 3) pendingAnnouncements.Add($"<color=#ffb000>{data.PlayerName} が {r.Streak}連勝中！</color>");
            }
            else
            {
                r.Streak = 0;
                r.Losses++;
                r.LoseStreak++;
                r.BestLoseStreak = Math.Max(r.BestLoseStreak, r.LoseStreak);
            }
            foreach (var def in TitleDefs)
                if (!r.Titles.Contains(def.Id) && def.Check(r))
                {
                    r.Titles.Add(def.Id);
                    pendingAnnouncements.Add($"{data.PlayerName} が称号「<b>{def.Name}</b>」を獲得！");
                }
        }
        SaveRecords();
        UploadRecords();
    }

    /// <summary>/title：自分（または番号の人）の称号と通算成績</summary>
    internal static void TitleCommand(PlayerControl source, string argument)
    {
        LoadRecords();
        var target = string.IsNullOrWhiteSpace(argument) ? source : SHRModerators.FindByColorOrName(argument.Trim()) ?? source;
        string code = target.Data?.FriendCode;
        if (string.IsNullOrEmpty(code) || !records.TryGetValue(code, out var r)) { Say(source, $"{target.Data?.PlayerName} の記録はまだありません。"); return; }
        var names = TitleDefs.Where(d => r.Titles.Contains(d.Id)).Select(d => d.Name).ToArray();
        Say(source, $"<b>{target.Data.PlayerName} の称号</b>\n{(names.Length == 0 ? "まだありません" : string.Join("\n", names))}\n" +
            $"<size=75%>通算 {r.Wins}勝/{r.Games}戦・今 {r.Streak}連勝・最高 {r.BestStreak}連勝\n" +
            $"サイトで見る: kaikomziu.github.io/shr-records/#{Uri.EscapeDataString(code)}</size>");
    }

    // ================= 自動でもう一度（結果画面から自動でロビーに戻る） =================
    [HarmonyPatch(typeof(EndGameManager), nameof(EndGameManager.SetEverythingUp))]
    public static class AutoPlayAgainPatch
    {
        public static void Postfix(EndGameManager __instance)
        {
            if (!IsHostSHR) return;
            int seconds = SHRModeOptions.SHRPlusAutoPlayAgainSeconds;
            if (seconds <= 0) return;
            var manager = __instance;
            Logger.Info($"{seconds}秒後に自動でロビーに戻ります", "SHR.AutoPlayAgain");
            new LateTask(() =>
            {
                // 手で先に戻っていたら何もしない
                if (manager == null || manager.Navigation == null || !manager.gameObject.activeInHierarchy) return;
                manager.Navigation.NextGame();
            }, seconds, "SHR auto play again");
        }
    }

    // ================= 試合終了・ロビー =================
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd))]
    public static class GameEndPatch
    {
        public static void Prefix()
        {
            if (!IsHostSHR) return;
            try { CaptureKillLog(); } catch (Exception error) { Logger.Error($"SHR kill log: {error}"); }
        }
    }

    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
    public static class LobbyPatch
    {
        public static void Postfix()
        {
            if (!IsHostSHR) return;
            ready.Clear();
            readyUntil = -1f;
            levelKicked.Clear();
            try { RecordResult(); } catch (Exception error) { Logger.Error($"SHR titles record: {error}"); }
            string log = SHRUserFiles.GetBool("KillLog", true) ? lastKillLog : null;
            lastKillLog = null;
            var messages = pendingAnnouncements.ToList();
            pendingAnnouncements.Clear();
            if (log == null && messages.Count == 0) return;
            // 試合のまとめ（4秒後）と重ならないように少し遅らせる
            new LateTask(() =>
            {
                if (!IsHostSHR) return;
                if (log != null) SHRChatCommands.AnnounceToAll(log);
                if (messages.Count > 0) SHRChatCommands.AnnounceToAll(string.Join("\n", messages));
            }, 7f, "SHR kill log and titles");
        }
    }

    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    public static class UpdatePatch
    {
        public static void Postfix()
        {
            if (!IsHostSHR) return;
            try { UpdateLevel(); }
            catch (Exception error) { Logger.Error($"SHRMoreTools update: {error}"); }
        }
    }
}
