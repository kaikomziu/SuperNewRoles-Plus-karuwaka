using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using InnerNet;
using SuperNewRoles.Modules;
using SuperNewRoles.Patches;
using SuperNewRoles.Roles;
using UnityEngine;

namespace SuperNewRoles.Mode;

/// <summary>
/// ロビーのお知らせ・入退室ログ・ホスト不在の案内・MVP・試合結果の送信・勝利陣営の予想（/bet）。
/// </summary>
internal static class SHRMoreTools2
{
    private static bool IsHostSHR => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost
        && ModeManager.IsMode(ModeId.SuperHostRoles);
    private static bool InLobby => AmongUsClient.Instance?.GameState == InnerNetClient.GameStates.Joined;
    private static void Say(PlayerControl to, string text) => SHRChatCommands.Reply(to, SHRChatCommands.CommanderTitle, text);

    // ================= 1. ロビーのお知らせ =================
    private const string AnnounceFile = "announce.txt";
    private static float nextAnnounce = -1f;
    private static int announceIndex;

    private static void EnsureAnnounceFile()
    {
        string path = SHRUserFiles.PathOf(AnnounceFile);
        if (File.Exists(path)) return;
        File.WriteAllLines(path, new[]
        {
            "# ロビーで一定時間ごとに流すお知らせ（1行に1つ、上から順番に流れます）",
            "# 間隔はゲーム内設定「モード設定 > SuperHostRoles」の「ロビーのお知らせを流す間隔」で決めます（0でオフ）",
            "コマンドの一覧は /cmd で見られます",
            "ルールは /rules で確認してね",
            "実績サイト: kaikomziu.github.io/shr-records（/title で自分のページ）",
        }, new UTF8Encoding(false));
    }

    private static void UpdateAnnounce()
    {
        int minutes = SHRModeOptions.SHRPlusAnnounceMinutes;
        if (minutes <= 0 || !InLobby) { nextAnnounce = -1f; return; }
        if (nextAnnounce < 0f) { nextAnnounce = Time.unscaledTime + minutes * 60f; return; }
        if (Time.unscaledTime < nextAnnounce) return;
        nextAnnounce = Time.unscaledTime + minutes * 60f;
        EnsureAnnounceFile();
        var lines = SHRUserFiles.Lines(AnnounceFile).Where(l => l.Trim().Length > 0).ToArray();
        if (lines.Length == 0) return;
        SHRChatCommands.AnnounceToAll(lines[announceIndex++ % lines.Length]);
    }

    // ================= 2. 入退室ログ =================
    private static readonly List<string> joinLog = new();

    private static void AddLog(string text)
    {
        string line = $"{DateTime.Now:HH:mm:ss} {text}";
        joinLog.Add(line);
        while (joinLog.Count > 100) joinLog.RemoveAt(0);
        try { File.AppendAllText(SHRUserFiles.PathOf("joinlog.txt"), $"{DateTime.Now:yyyy/MM/dd} {line}{Environment.NewLine}", new UTF8Encoding(false)); }
        catch (Exception error) { Logger.Error($"SHR join log: {error.Message}"); }
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerJoined))]
    public static class JoinPatch
    {
        public static void Postfix([HarmonyArgument(0)] ClientData client)
        {
            if (!IsHostSHR || client == null) return;
            AddLog($"入室 {client.PlayerName}（{client.FriendCode}）");
        }
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerLeft))]
    public static class LeavePatch
    {
        public static void Prefix([HarmonyArgument(0)] ClientData data, [HarmonyArgument(1)] DisconnectReasons reason)
        {
            if (!IsHostSHR || data == null) return;
            bool inGame = AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started;
            string why = reason switch
            {
                DisconnectReasons.ExitGame => "退出",
                DisconnectReasons.Kicked => "キック",
                DisconnectReasons.Banned => "BAN",
                _ => reason.ToString(),
            };
            AddLog($"退室 {data.PlayerName}（{data.FriendCode}）{why}{(inGame ? " ※試合中" : "")}");
        }
    }

    internal static void ShowLog(PlayerControl source)
    {
        if (joinLog.Count == 0) { Say(source, "まだ入退室の記録がありません。"); return; }
        Say(source, "<b>入退室の記録（新しい15件）</b>\n<size=70%>" + string.Join("\n", joinLog.TakeLast(15)) + "</size>\n<size=65%>全部の記録は SHRSettings\\joinlog.txt</size>");
    }

    // ================= 4. ホスト不在の案内 =================
    private static Vector2 hostPosition;
    private static float hostIdleSince;
    private static bool absentNotified;
    private const float AbsentSeconds = 180f;

    internal static void HostActive()
    {
        hostIdleSince = Time.unscaledTime;
        absentNotified = false;
    }

    private static void UpdateHostAbsent()
    {
        var host = PlayerControl.LocalPlayer;
        if (!InLobby || host == null) { HostActive(); return; }
        Vector2 position = host.transform.position;
        if ((position - hostPosition).sqrMagnitude > 0.01f) { hostPosition = position; HostActive(); return; }
        if (absentNotified || Time.unscaledTime - hostIdleSince < AbsentSeconds) return;
        absentNotified = true;
        var mods = SHRModerators.Numbered().Where(p => !p.AmOwner && SHRModerators.IsModerator(p)).Select(p => p.Data.PlayerName).ToArray();
        string text = mods.Length > 0
            ? $"ホストが{AbsentSeconds / 60:0}分ほど操作していません。\nモデレーター（{string.Join("・", mods)}）は /start で開始できます。"
            : $"ホストが{AbsentSeconds / 60:0}分ほど操作していません。少し待ってね。";
        SHRChatCommands.AnnounceToAll(text);
    }

    [HarmonyPatch(typeof(ChatController), nameof(ChatController.SendChat))]
    public static class HostChatPatch
    {
        public static void Postfix() => HostActive();
    }

    // ================= 11. 勝利陣営の予想（/bet） =================
    private static readonly Dictionary<byte, string> bets = new();
    private static readonly Dictionary<byte, string> betNames = new();

    internal static void Bet(PlayerControl source, string argument)
    {
        if (!InLobby) { Say(source, "/bet は開始前（ロビー）だけ使えます。"); return; }
        string team = argument.Trim().ToLowerInvariant() switch
        {
            "c" or "crew" or "クルー" or "くるー" => "crew",
            "i" or "imp" or "impostor" or "インポスター" or "いんぽ" => "impostor",
            "n" or "neutral" or "第三" or "第三陣営" => "neutral",
            _ => null,
        };
        if (team == null) { Say(source, "使い方: /bet c（クルー）・/bet i（インポスター）・/bet n（第三陣営）"); return; }
        bets[source.PlayerId] = team;
        betNames[source.PlayerId] = source.Data.PlayerName;
        Say(source, $"「{TeamName(team)}」の勝ちを予想しました。試合後に発表します。");
    }

    private static string TeamName(string team) => team switch { "crew" => "クルー", "impostor" => "インポスター", "neutral" => "第三陣営", _ => team };

    // ================= 5. MVP と 8. 試合結果 =================
    private static string pendingMvp;
    private static string pendingBet;

    private static string WinnerTeam(EndGameCondition cond)
    {
        var winners = AdditionalTempData.playerRoles.Where(d => cond.winners != null && cond.winners.Contains((byte)d.PlayerId)).ToList();
        if (winners.Count == 0) return null;
        if (winners.Any(d => d.roleBase?.AssignedTeam == AssignedTeamType.Neutral)
            && winners.All(d => d.roleBase?.AssignedTeam != AssignedTeamType.Crewmate)) return "neutral";
        if (winners.Any(d => d.roleBase?.AssignedTeam == AssignedTeamType.Impostor)) return "impostor";
        return "crew";
    }

    private static string MapName(byte id) => id switch
    {
        0 => "Skeld", 1 => "MIRA HQ", 2 => "Polus", 3 => "反転Skeld", 4 => "Airship", 5 => "Fungle", _ => $"Map{id}",
    };

    private static void Capture()
    {
        var cond = EndGameManagerSetUpPatch.endGameCondition;
        pendingMvp = null;
        pendingBet = null;
        if (cond == null || cond.IsHaison) { bets.Clear(); return; }
        var data = AdditionalTempData.playerRoles.ToList();
        string team = WinnerTeam(cond);

        // MVP
        var lines = new List<string>();
        var kills = SHRMoreTools.gameKills;
        if (kills.Count > 0)
        {
            int best = kills.Values.Max();
            var names = data.Where(d => kills.GetValueOrDefault((byte)d.PlayerId) == best).Select(d => d.PlayerName).ToArray();
            if (best > 0) lines.Add($"最多キル: <b>{string.Join("・", names)}</b>（{best}キル）");
        }
        var worker = data.Where(d => d.TasksTotal > 0).OrderByDescending(d => d.TasksCompleted).FirstOrDefault();
        if (worker != null && worker.TasksCompleted > 0) lines.Add($"働き者: <b>{worker.PlayerName}</b>（タスク {worker.TasksCompleted}/{worker.TasksTotal}）");
        var survivors = data.Where(d => d.Status == FinalStatus.Alive && cond.winners != null && cond.winners.Contains((byte)d.PlayerId)).Select(d => d.PlayerName).ToArray();
        if (survivors.Length > 0 && survivors.Length <= 3) lines.Add($"生き残り: <b>{string.Join("・", survivors)}</b>");
        if (lines.Count > 0 && SHRModeOptions.SHRPlusMvp) pendingMvp = "<b><color=#ffc542>今回のMVP</color></b>\n" + string.Join("\n", lines);

        // 予想の答え合わせ
        if (bets.Count > 0 && team != null)
        {
            var hit = bets.Where(b => b.Value == team).Select(b => betNames.GetValueOrDefault(b.Key, "?")).ToArray();
            pendingBet = $"<b>予想の結果</b>：勝ったのは「{TeamName(team)}」\n" +
                (hit.Length > 0 ? $"当たり: {string.Join("・", hit)}" : "当たった人はいませんでした");
        }
        bets.Clear();
        betNames.Clear();

        // 実績サイトに試合結果を送る
        string mvpName = kills.Count > 0 && kills.Values.Max() > 0
            ? data.FirstOrDefault(d => kills.GetValueOrDefault((byte)d.PlayerId) == kills.Values.Max())?.PlayerName ?? "" : "";
        byte map = GameOptionsManager.Instance?.CurrentGameOptions?.MapId ?? 0;
        // 試合のまとめ画像用の詳細（各プレイヤーと、ふり返り）
        string Hex(UnityEngine.Color32 c) => $"#{c.r:x2}{c.g:x2}{c.b:x2}";
        var players = data.Select(d => "{" +
            $"\"name\":{SHRMoreTools.Json(d.PlayerName)},\"role\":{SHRMoreTools.Json(System.Text.RegularExpressions.Regex.Replace(d.RoleString ?? "", "<[^>]*>", ""))}," +
            $"\"color\":{SHRMoreTools.Json(d.roleBase != null ? Hex(d.roleBase.RoleColor) : "#ffffff")},\"kills\":{kills.GetValueOrDefault((byte)d.PlayerId)}," +
            $"\"alive\":{(d.Status == FinalStatus.Alive ? "true" : "false")},\"win\":{(cond.winners != null && cond.winners.Contains((byte)d.PlayerId) ? "true" : "false")}," +
            $"\"tasks\":{d.TasksCompleted},\"tasksTotal\":{d.TasksTotal}" + "}");
        var events = SHRReplay.Last.Take(60).Select(e => $"{{\"t\":{SHRMoreTools.Json(SHRReplay.TimeText(e.Time))},\"text\":{SHRMoreTools.Json(e.Text)}}}");
        string details = $"{{\"players\":[{string.Join(",", players)}],\"events\":[{string.Join(",", events)}]}}";
        UploadMatch(team == null ? "" : TeamName(team), MapName(map), data.Count, mvpName, details);
    }

    private static void UploadMatch(string winner, string map, int players, string mvp, string details)
    {
        var config = SHRMoreTools.ReadSupabaseConfig();
        if (!config.TryGetValue("Url", out string url) || !config.TryGetValue("Key", out string key) || !config.TryGetValue("Secret", out string secret)) return;
        if (config.TryGetValue("Enabled", out string enabled) && enabled.ToLowerInvariant() is "off" or "false" or "0") return;
        string body = $"{{\"p_secret\":{SHRMoreTools.Json(secret)},\"p_winner\":{SHRMoreTools.Json(winner)},\"p_map\":{SHRMoreTools.Json(map)},\"p_players\":{players},\"p_mvp\":{SHRMoreTools.Json(mvp)},\"p_details\":{details}}}";
        System.Threading.Tasks.Task.Run(async () =>
        {
            try
            {
                using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(15) };
                http.DefaultRequestHeaders.Add("apikey", key);
                var res = await http.PostAsync(url.TrimEnd('/') + "/rest/v1/rpc/shr_add_match2", new System.Net.Http.StringContent(body, Encoding.UTF8, "application/json"));
                Logger.Info($"試合結果を送信: {(int)res.StatusCode}", "SHR.Records");
            }
            catch (Exception error) { Logger.Error($"試合結果の送信に失敗: {error.Message}"); }
        });
    }

    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
    public static class LobbyPatch
    {
        public static void Postfix()
        {
            if (!IsHostSHR) return;
            HostActive();
            nextAnnounce = -1f;
            try { Capture(); } catch (Exception error) { Logger.Error($"SHR MVP: {error}"); }
            string mvp = pendingMvp, bet = pendingBet;
            pendingMvp = pendingBet = null;
            if (mvp == null && bet == null) return;
            // まとめ（4秒）・死亡ログ（7秒）のあとに出す
            new LateTask(() =>
            {
                if (!IsHostSHR) return;
                if (mvp != null) SHRChatCommands.AnnounceToAll(mvp);
                if (bet != null) SHRChatCommands.AnnounceToAll(bet);
            }, 10f, "SHR MVP and bets");
        }
    }

    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    public static class UpdatePatch
    {
        private static float next;
        public static void Postfix()
        {
            if (!IsHostSHR || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            try
            {
                UpdateAnnounce();
                UpdateHostAbsent();
            }
            catch (Exception error) { Logger.Error($"SHRMoreTools2 update: {error}"); }
        }
    }
}
