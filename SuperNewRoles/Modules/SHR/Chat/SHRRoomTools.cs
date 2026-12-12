using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using InnerNet;
using SuperNewRoles.Modules;
using SuperNewRoles.Patches;
using UnityEngine;

namespace SuperNewRoles.Mode;

/// <summary>
/// 部屋運営の道具：BAN・NGワード・自動開始・戦績・ルーレット・ホスト用メモ。
/// どれも自分がホストの SHR モードの部屋でだけ動く。
/// </summary>
internal static class SHRRoomTools
{
    internal const string BanFile = "ban.txt";
    internal const string NgFile = "ngwords.txt";
    internal const string MemoFile = "memo.txt";

    private static bool IsHostSHR => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost
        && ModeManager.IsMode(ModeId.SuperHostRoles);
    private static bool InLobby => AmongUsClient.Instance?.GameState == InnerNetClient.GameStates.Joined;
    private static readonly System.Random random = new();

    // 行の最初の語（フレンドコードには # が入るので空白で区切る）
    private static string FirstWord(string line)
    {
        string t = line.Trim();
        int space = t.IndexOfAny(new[] { ' ', '\t', '　' });
        return space < 0 ? t : t[..space];
    }

    private static List<string> ReadRaw(string name)
    {
        SHRUserFiles.EnsureDefaults();
        string path = SHRUserFiles.PathOf(name);
        return File.Exists(path) ? File.ReadAllLines(path, Encoding.UTF8).ToList() : new();
    }

    private static void WriteRaw(string name, IEnumerable<string> lines)
        => File.WriteAllLines(SHRUserFiles.PathOf(name), lines, new UTF8Encoding(false));

    internal static void EnsureFiles()
    {
        try
        {
            SHRUserFiles.EnsureDefaults();
            if (!File.Exists(SHRUserFiles.PathOf(BanFile)))
                WriteRaw(BanFile, new[] { "# BAN したフレンドコード（1行に1つ。/ban 番号 でも追加できます）" });
            if (!File.Exists(SHRUserFiles.PathOf(NgFile)))
                WriteRaw(NgFile, new[] { "# NGワード（1行に1つ。言った人に警告し、何回も言うとキック）", "# 例:", "# しね" });
            if (!File.Exists(SHRUserFiles.PathOf(MemoFile)))
                WriteRaw(MemoFile, new[] { "# /memo で書いたメモ" });
        }
        catch (Exception error) { Logger.Error($"SHRRoomTools files: {error}"); }
    }

    private static void Kick(PlayerControl target, bool ban)
    {
        int id = AmongUsClient.Instance.GetClientIdFromCharacter(target);
        if (id >= 0) AmongUsClient.Instance.KickPlayer(id, ban);
    }

    // ================= 1. BAN =================
    internal static bool IsBanned(PlayerControl player)
    {
        string code = player?.Data?.FriendCode;
        if (string.IsNullOrEmpty(code) || player.AmOwner) return false;
        return SHRUserFiles.Lines(BanFile).Any(line => FirstWord(line).Equals(code, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>/ban 番号 ・ /ban list ・ /unban 番号（/ban list の番号）</summary>
    internal static string Ban(PlayerControl source, string argument, bool unban)
    {
        EnsureFiles();
        string arg = argument.Trim();
        var lines = ReadRaw(BanFile);
        var entries = lines.Where(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith('#')).ToList();
        if (!unban && (arg.Length == 0 || arg.Equals("list", StringComparison.OrdinalIgnoreCase)) || unban && arg.Length == 0)
        {
            var text = new StringBuilder($"<size=80%>BAN リスト {entries.Count}人\n");
            for (int i = 0; i < entries.Count; i++) text.Append($"<b>{i + 1}.</b> {entries[i]}\n");
            return text.Append("<size=70%>/ban 番号（/players の番号）で BAN ・ /unban 番号（この一覧の番号）で解除</size></size>").ToString();
        }
        if (unban)
        {
            if (!int.TryParse(arg, out int n) || n < 1 || n > entries.Count) return "使い方: /unban 番号（/ban list の番号）";
            string removed = entries[n - 1];
            lines.Remove(removed);
            WriteRaw(BanFile, lines);
            return $"BAN を解除しました: {removed}";
        }
        var target = SHRModerators.FindByColorOrName(arg);
        if (target == null || target.AmOwner || (!source.AmOwner && SHRModerators.IsModerator(target)))
            return "使い方: /ban 番号・色・名前（ホストとモデレーターは BAN できません）";
        string code = target.Data.FriendCode;
        if (!string.IsNullOrEmpty(code) && !lines.Any(l => FirstWord(l).Equals(code, StringComparison.OrdinalIgnoreCase)))
        {
            lines.Add($"{code} # {target.Data.PlayerName}");
            WriteRaw(BanFile, lines);
        }
        SHRChatCommands.AnnounceToAll($"{source.Data.PlayerName} が {target.Data.PlayerName} を BAN しました");
        Kick(target, true);
        return null;
    }

    private static bool filesReady;
    private static float nextBanCheck;
    private static void UpdateBan()
    {
        if (Time.unscaledTime < nextBanCheck) return;
        nextBanCheck = Time.unscaledTime + 2f;
        foreach (var player in PlayerControl.AllPlayerControls.ToArray())
        {
            if (player?.Data == null || player.Data.Disconnected || !IsBanned(player)) continue;
            Logger.Info($"BAN リストの人を自動キック: {player.Data.PlayerName}", "SHR.Room");
            SHRChatCommands.AnnounceToAll($"{player.Data.PlayerName} は BAN されているためキックしました");
            Kick(player, true);
        }
    }

    // ================= 2. NG ワード =================
    private static readonly Dictionary<string, int> ngCounts = new();

    internal static void CheckNgWord(PlayerControl source, string text)
    {
        if (source == null || source.AmOwner || SHRModerators.IsModerator(source) || string.IsNullOrEmpty(text)) return;
        string normalized = text.Normalize(NormalizationForm.FormKC).ToLowerInvariant().Replace(" ", "").Replace("　", "");
        string hit = SHRUserFiles.Lines(NgFile).Select(w => w.Trim().Normalize(NormalizationForm.FormKC).ToLowerInvariant())
            .FirstOrDefault(w => w.Length > 0 && normalized.Contains(w));
        if (hit == null) return;
        string key = source.Data.FriendCode is { Length: > 0 } code ? code : source.PlayerId.ToString();
        int count = ngCounts[key] = ngCounts.GetValueOrDefault(key) + 1;
        int limit = (int)SHRUserFiles.GetFloat("NgWordKickCount", 3f, 1f, 20f);
        Logger.Info($"NGワード: {source.Data.PlayerName} {count}/{limit}", "SHR.Room");
        if (count >= limit)
        {
            SHRChatCommands.AnnounceToAll($"{source.Data.PlayerName} は NG ワードを繰り返したためキックしました");
            Kick(source, false);
            ngCounts.Remove(key);
            return;
        }
        SHRChatCommands.Reply(source, SHRChatCommands.CommanderTitle,
            $"<color=#ff4040>NG ワードが含まれています（{count}/{limit}）</color>\n{limit}回でキックされます。");
        SHRMeetingChat.ShowLocalSystemMessage($"{source.Data.PlayerName} が NG ワードを言いました（{count}/{limit}）", SHRChatCommands.CommanderTitle);
    }

    // ================= 3. 自動開始 =================
    private static float autoStartAt = -1f;
    private static int lastAnnounced = -1;

    private static void UpdateAutoStart()
    {
        int need = (int)SHRUserFiles.GetFloat("AutoStartPlayers", 0f, 0f, 15f);
        var manager = GameStartManager.Instance;
        if (need <= 0 || !InLobby || manager == null)
        {
            autoStartAt = -1f;
            return;
        }
        int count = PlayerControl.AllPlayerControls.ToArray().Count(p => p?.Data != null && !p.Data.Disconnected && !p.notRealPlayer);
        if (count < need)
        {
            if (autoStartAt >= 0f) SHRChatCommands.AnnounceToAll($"人数が {need}人を下回ったので自動開始を取り消しました");
            autoStartAt = -1f;
            return;
        }
        float seconds = SHRUserFiles.GetFloat("AutoStartSeconds", 15f, 5f, 120f);
        if (autoStartAt < 0f)
        {
            autoStartAt = Time.unscaledTime + seconds;
            lastAnnounced = -1;
            SHRChatCommands.AnnounceToAll($"{need}人そろったので {seconds:0}秒後に自動で開始します\n<size=70%>ホスト・モデレーターは /cancel で取り消し</size>");
        }
        int left = Mathf.CeilToInt(autoStartAt - Time.unscaledTime);
        if (left is 10 or 5 && left != lastAnnounced)
        {
            lastAnnounced = left;
            SHRChatCommands.AnnounceToAll($"あと {left}秒で開始します");
        }
        if (left <= 0)
        {
            autoStartAt = -1f;
            manager.BeginGame();
        }
    }

    /// <summary>/cancel で自動開始も止める（次に人数が変わるまで止めたまま）</summary>
    internal static bool CancelAutoStart()
    {
        if (autoStartAt < 0f) return false;
        autoStartAt = float.MaxValue; // 取り消し中（人数が減ったら -1 に戻る）
        return true;
    }

    // ================= 4. 戦績 =================
    private sealed class PlayerStats { public string Name; public int Games; public int Wins; }
    private static readonly Dictionary<string, PlayerStats> stats = new();
    private static readonly List<string> history = new();
    private static int lastRecordedGame = -1;

    private static void RecordGame()
    {
        var cond = EndGameManagerSetUpPatch.endGameCondition;
        if (cond == null) return;
        int game = AmongUsClient.Instance.GameId ^ cond.GetHashCode();
        if (game == lastRecordedGame) return;
        lastRecordedGame = game;
        string result = cond.IsHaison ? "廃村" : System.Text.RegularExpressions.Regex.Replace(cond.UpperText ?? "", "<[^>]*>", "");
        history.Add($"{DateTime.Now:HH:mm} {result}");
        foreach (var data in AdditionalTempData.playerRoles)
        {
            string name = data.PlayerName ?? "?";
            if (!stats.TryGetValue(name, out var s)) stats[name] = s = new PlayerStats { Name = name };
            s.Games++;
            if (cond.winners != null && cond.winners.Contains((byte)data.PlayerId)) s.Wins++;
        }
    }

    internal static string StatsText(string argument)
    {
        if (argument.Trim().Equals("reset", StringComparison.OrdinalIgnoreCase))
        {
            stats.Clear();
            history.Clear();
            return "戦績をリセットしました。";
        }
        if (history.Count == 0) return "まだ試合の記録がありません。";
        var text = new StringBuilder($"<b>今日の戦績</b>（{history.Count}試合）\n<size=70%>");
        foreach (string h in history.TakeLast(10)) text.Append(h).Append('\n');
        text.Append("</size><size=80%>");
        foreach (var s in stats.Values.OrderByDescending(s => s.Wins).ThenBy(s => s.Games))
            text.Append($"{s.Name} {s.Wins}勝/{s.Games}戦\n");
        return text.ToString().TrimEnd() + "</size>";
    }

    // ================= 5. ルーレット =================
    internal static void Roulette(PlayerControl source, string argument)
    {
        var players = SHRModerators.Numbered();
        if (players.Length == 0) return;
        var pick = players[random.Next(players.Length)];
        string what = string.IsNullOrWhiteSpace(argument) ? "" : $"「{argument.Trim()}」\n";
        SHRChatCommands.AnnounceToAll($"<b>ルーレット</b> {what}→ <size=150%>{pick.Data.PlayerName}</size>");
    }

    // ================= 8. メモ（一人ずつ別々・本人にだけ見える） =================
    // memo.txt の1行は「フレンドコード\t日時 内容」
    private static string MemoOwner(PlayerControl player)
        => player.Data.FriendCode is { Length: > 0 } code ? code : "id" + player.PlayerId;

    internal static string Memo(PlayerControl source, string argument)
    {
        EnsureFiles();
        string owner = MemoOwner(source) + "\t";
        string arg = argument.Trim();
        var lines = ReadRaw(MemoFile);
        if (arg.Equals("clear", StringComparison.OrdinalIgnoreCase) || arg == "消す" || arg == "けす")
        {
            WriteRaw(MemoFile, lines.Where(l => !l.StartsWith(owner)));
            return "あなたのメモを全部消しました。";
        }
        if (arg.Length == 0)
        {
            var memos = lines.Where(l => l.StartsWith(owner)).Select(l => l[owner.Length..]).TakeLast(10).ToArray();
            return memos.Length == 0 ? "メモはありません。/memo 内容 で書けます（自分にだけ見えます）。"
                : "<b>あなたのメモ（新しい10件）</b>\n<size=80%>" + string.Join("\n", memos) + "</size>\n<size=70%>/memo clear で全部消す</size>";
        }
        lines.Add($"{owner}{DateTime.Now:HH:mm} {arg.Replace("\n", " ").Replace("\t", " ")}");
        WriteRaw(MemoFile, lines);
        return $"メモしました（自分にだけ見えます）: {arg}";
    }

    // ================= 陣営チャット（/ic インポスター・/jc ジャッカル） =================
    internal static void TeamChat(PlayerControl source, string argument, bool jackal)
    {
        string label = jackal ? "ジャッカルチャット" : "インポスターチャット";
        string usage = jackal ? "/jc" : "/ic";
        if (AmongUsClient.Instance.GameState != InnerNetClient.GameStates.Started)
        {
            SHRChatCommands.Reply(source, SHRChatCommands.CommanderTitle, $"{usage} は試合中だけ使えます。");
            return;
        }
        ExPlayerControl me = source;
        bool Member(ExPlayerControl p) => p?.Data != null && !p.Data.Disconnected
            && (jackal ? p.IsJackalTeam() : p.roleBase?.AssignedTeam == SuperNewRoles.Roles.AssignedTeamType.Impostor || p.IsImpostor());
        if (!Member(me))
        {
            SHRChatCommands.Reply(source, SHRChatCommands.CommanderTitle, $"{usage} は{(jackal ? "ジャッカル陣営" : "インポスター")}だけが使えます。");
            return;
        }
        if (me.IsDead())
        {
            SHRChatCommands.Reply(source, SHRChatCommands.CommanderTitle, $"死んでいると {usage} は使えません。");
            return;
        }
        if (string.IsNullOrWhiteSpace(argument))
        {
            SHRChatCommands.Reply(source, SHRChatCommands.CommanderTitle, $"使い方: {usage} 内容（仲間にだけ届きます）");
            return;
        }
        string color = jackal ? "#00b4eb" : "#ff1919";
        string title = $"<color={color}>{label}</color> {source.Data.PlayerName}";
        string text = argument.Trim();
        if (text.Length > 120) text = text[..120];
        int sent = 0;
        foreach (var p in ExPlayerControl.ExPlayerControls.ToArray())
        {
            if (!Member(p) || p.IsDead()) continue;
            if (p.Player.AmOwner) SHRMeetingChat.ShowLocalSystemMessage(text, title);
            else SHRChatCommands.Reply(p.Player, title, text);
            sent++;
        }
        Logger.Info($"{label}: {source.Data.PlayerName} -> {sent}人", "SHR.Room");
    }

    // ================= コマンドを隠す（EHR と同じ方法） =================
    // MOD なしの人が打ったチャットはホストを通らず全員に届くので、消すことはできない。
    // そこで、とても大きな「.」を送ってチャット欄から押し出し、そのあと直前までの会話を送り直す。
    private static readonly List<(byte id, string name, string text, bool deadChat)> chatHistory = new();

    /// <summary>普通のチャット（コマンド以外）を覚えておく</summary>
    internal static void RecordChat(PlayerControl source, string text)
    {
        if (source?.Data == null || string.IsNullOrWhiteSpace(text)) return;
        bool inGame = AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started;
        chatHistory.Add((source.PlayerId, source.Data.PlayerName, text.Replace("\n", " "), inGame && source.Data.IsDead));
        while (chatHistory.Count > 12) chatHistory.RemoveAt(0);
    }

    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
    public static class ClearHistoryOnLobbyPatch
    {
        public static void Postfix() => chatHistory.Clear();
    }

    [HarmonyPatch(typeof(IntroCutscene), nameof(IntroCutscene.CoBegin))]
    public static class ClearHistoryOnStartPatch
    {
        public static void Postfix() => chatHistory.Clear();
    }

    /// <summary>MOD なしの人が打ったコマンドを、ほかの人のチャット欄から見えなくする</summary>
    internal static void HideCommandFromOthers(PlayerControl source)
    {
        if (!IsHostSHR || source == null || source.AmOwner) return;
        var client = AmongUsClient.Instance;
        bool inGame = client.GameState == InnerNetClient.GameStates.Started;
        // 押し出し用の「.」は、生きている人から送る（死んだ人の発言は生きている人に見えないため）
        var speaker = PlayerControl.AllPlayerControls.ToArray()
            .Where(p => p?.Data != null && !p.Data.Disconnected && !p.notRealPlayer && (!inGame || !p.Data.IsDead))
            .OrderBy(p => p.AmOwner ? 0 : 1).ThenBy(p => p.PlayerId).FirstOrDefault();
        if (speaker == null) return;
        foreach (var viewer in PlayerControl.AllPlayerControls.ToArray())
        {
            if (viewer?.Data == null || viewer.Data.Disconnected || viewer.notRealPlayer || viewer.AmOwner) continue;
            int id = client.GetClientIdFromCharacter(viewer);
            if (id < 0) continue;
            var writer = client.StartRpcImmediately(speaker.NetId, (byte)RpcCalls.SendChat, Hazel.SendOption.Reliable, id);
            writer.Write("<size=32767>.");
            client.FinishRpcImmediately(writer);
        }
        // 直前の会話を、その人に見えていた分だけまとめて送り直す
        new LateTask(() =>
        {
            foreach (var viewer in PlayerControl.AllPlayerControls.ToArray())
            {
                if (viewer?.Data == null || viewer.Data.Disconnected || viewer.notRealPlayer || viewer.AmOwner) continue;
                bool viewerDead = inGame && viewer.Data.IsDead;
                var lines = chatHistory.Where(h => viewerDead || !h.deadChat).Select(h => $"<b>{h.name}</b>: {h.text}").ToArray();
                if (lines.Length == 0) continue;
                SHRChatCommands.Reply(viewer, "<size=70%>これまでの会話</size>", "<size=80%>" + string.Join("\n", lines) + "</size>");
            }
        }, 0.3f, "SHR resend chat chatHistory");
    }

    // ================= 毎フレーム =================
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    public static class UpdatePatch
    {
        public static void Postfix()
        {
            if (!IsHostSHR) return;
            try
            {
                if (!filesReady) { filesReady = true; EnsureFiles(); }
                UpdateBan();
                UpdateAutoStart();
            }
            catch (Exception error) { Logger.Error($"SHRRoomTools update: {error}"); }
        }
    }

    // ロビーに戻ったときに試合結果を記録する
    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
    public static class RecordOnLobbyPatch
    {
        public static void Postfix()
        {
            if (!IsHostSHR) return;
            autoStartAt = -1f;
            try { RecordGame(); }
            catch (Exception error) { Logger.Error($"SHR stats record: {error}"); }
        }
    }
}
