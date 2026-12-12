using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using InnerNet;
using SuperNewRoles.Modules;
using UnityEngine;

namespace SuperNewRoles.Mode;

/// <summary>
/// かるわか版で追加した SHR ホスト向けの機能。
/// ・AFK 検出 ・ロビークイズ ・ロビー投票 ・試合後の成績 ・試合開始時の陣営人数
/// どれも「自分がホストで SHR モード」のときだけ動く。
/// </summary>
internal static class SHRExtras
{
    private static bool IsHostSHR => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost
        && ModeManager.IsMode(ModeId.SuperHostRoles);
    private static bool InGame => AmongUsClient.Instance?.GameState == InnerNetClient.GameStates.Started;
    private static bool InMeeting => MeetingHud.Instance != null || ExileController.Instance != null;
    private static readonly System.Random random = new();

    /// <summary>コマンド以外の発言を受け取る（クイズの解答・投票）。</summary>
    internal static void OnChat(PlayerControl source, string text)
    {
        if (!IsHostSHR || source?.Data == null || string.IsNullOrWhiteSpace(text)) return;
        SHRRoomTools.CheckNgWord(source, text);
        SHRRoomTools.RecordChat(source, text);
        string answer = text.Normalize(NormalizationForm.FormKC).Trim().ToLowerInvariant();
        CheckQuizAnswer(source, answer);
        CheckVote(source, answer);
    }

    // ================= AFK 検出 =================
    // 試合中(会議以外)に一定時間まったく動かない生存者を、ホストにだけ知らせる
    private static float AfkSeconds => SHRUserFiles.GetFloat("AfkSeconds", 60f, 10f, 600f);
    private static readonly Dictionary<byte, (Vector2 Position, float Since, bool Notified)> afk = new();
    private static float nextAfkCheck;

    private static void UpdateAfk()
    {
        if (!InGame || InMeeting || !SHRUserFiles.GetBool("AfkEnabled", true))
        {
            // 会議中・試合外は計測し直す
            afk.Clear();
            return;
        }
        float now = Time.unscaledTime;
        if (now < nextAfkCheck) return;
        nextAfkCheck = now + 1f;
        foreach (var player in PlayerControl.AllPlayerControls.ToArray())
        {
            if (player == null || player.AmOwner || player.Data == null || player.Data.Disconnected || player.Data.IsDead
                || SHRMoreTools.AfkExempt.Contains(player.PlayerId))
            {
                if (player != null) afk.Remove(player.PlayerId);
                continue;
            }
            Vector2 position = player.transform.position;
            if (!afk.TryGetValue(player.PlayerId, out var state) || (state.Position - position).sqrMagnitude > 0.01f)
            {
                afk[player.PlayerId] = (position, now, false);
                continue;
            }
            if (state.Notified || now - state.Since < AfkSeconds) continue;
            afk[player.PlayerId] = (state.Position, state.Since, true);
            SHRMeetingChat.ShowLocalSystemMessage($"{player.Data.PlayerName} が {AfkSeconds:0}秒以上動いていません（AFKかも）",
                SHRChatCommands.CommanderTitle);
        }
    }

    // ================= クイズ =================
    internal sealed record Quiz(string Question, string[] Answers);
    internal static readonly Quiz[] DefaultQuizzes =
    {
        new("Among Us で、タスクをしない陣営は？", new[] { "インポスター", "いんぽすたー", "インポ", "impostor" }),
        new("スケルドで、各部屋の人数が分かる機械は？", new[] { "アドミン", "あどみん", "admin" }),
        new("死亡者が誰か分かる機械（ポーラス等）は？", new[] { "バイタル", "ばいたる", "vitals" }),
        new("インポスターが床の穴で移動することを何という？", new[] { "ベント", "べんと", "vent" }),
        new("SHR は何の略？", new[] { "superhostroles", "スーパーホストロールズ" }),
        new("推理せずにキルして自爆するシェリフを何という？（漢字2文字）", new[] { "猿凸", "さるとつ" }),
        new("Among Us の初期マップの名前は？", new[] { "スケルド", "すけるど", "skeld", "theskeld" }),
        new("サボタージュで、時間内に直さないと負けるのは「リアクター」と何？", new[] { "酸素", "さんそ", "o2", "酸素妨害" }),
        new("通報や緊急ボタンで始まる話し合いを何という？", new[] { "会議", "かいぎ", "meeting" }),
        new("インポスターの味方をするクルーを何という？", new[] { "狂人", "マッド", "まっど", "マッドメイト", "madmate" }),
    };
    private static Quiz[] Quizzes
    {
        get
        {
            var list = SHRUserFiles.Lines(SHRUserFiles.QuizFile).Select(l => l.Split('|')).Where(p => p.Length >= 2)
                .Select(p => new Quiz(p[0].Trim(), p.Skip(1).Select(a => a.Trim()).Where(a => a.Length > 0).ToArray()))
                .Where(q => q.Answers.Length > 0).ToArray();
            return list.Length > 0 ? list : DefaultQuizzes;
        }
    }
    private static Quiz currentQuiz;
    private static float quizEndsAt;

    internal static void StartQuiz(PlayerControl source)
    {
        if (currentQuiz != null)
        {
            SHRChatCommands.Reply(source, SHRChatCommands.CommanderTitle, "クイズ出題中です: " + currentQuiz.Question);
            return;
        }
        currentQuiz = Quizzes[random.Next(Quizzes.Length)];
        float quizSeconds = SHRUserFiles.GetFloat("QuizSeconds", 60f, 10f, 600f);
        quizEndsAt = Time.unscaledTime + quizSeconds;
        SHRChatCommands.AnnounceToAll("<b>クイズ！</b>\n" + currentQuiz.Question + $"\n<size=70%>チャットで答えてね（{quizSeconds:0}秒）</size>");
    }

    private static void CheckQuizAnswer(PlayerControl source, string answer)
    {
        if (currentQuiz == null) return;
        if (!currentQuiz.Answers.Any(a => a.Normalize(NormalizationForm.FormKC).ToLowerInvariant().Replace(" ", "") == answer.Replace(" ", ""))) return;
        var quiz = currentQuiz;
        currentQuiz = null;
        SHRChatCommands.AnnounceToAll($"正解！ {source.Data.PlayerName}\n答え: {quiz.Answers[0]}");
    }

    private static void UpdateQuiz()
    {
        if (currentQuiz == null || Time.unscaledTime < quizEndsAt) return;
        var quiz = currentQuiz;
        currentQuiz = null;
        SHRChatCommands.AnnounceToAll($"時間切れ！\n答え: {quiz.Answers[0]}");
    }

    // ================= ロビー投票 =================
    private static string voteQuestion;
    private static string[] voteOptions;
    private static readonly Dictionary<byte, int> votes = new();
    private static float voteEndsAt;

    /// <summary>/vote 質問 選択肢1 選択肢2 … ／ /vote end で締め切り（ホスト専用）</summary>
    internal static void HandleVote(PlayerControl source, string argument)
    {
        var args = argument.Split(new[] { ' ', '\t', '　' }, StringSplitOptions.RemoveEmptyEntries);
        if (args.Length == 1 && args[0].Equals("end", StringComparison.OrdinalIgnoreCase))
        {
            if (voteQuestion == null) SHRChatCommands.Reply(source, SHRChatCommands.CommanderTitle, "投票は行われていません。");
            else FinishVote();
            return;
        }
        if (args.Length < 3)
        {
            SHRChatCommands.Reply(source, SHRChatCommands.CommanderTitle,
                "使い方: /vote 質問 選択肢1 選択肢2 …（ホスト専用・60秒で締め切り）\n/vote end で今すぐ締め切り");
            return;
        }
        StartVote(args[0], args.Skip(1).Take(9).ToArray());
    }

    /// <summary>投票を始める（/vote と会議中の /mv から使う）</summary>
    internal static void StartVote(string question, string[] options)
    {
        voteQuestion = question;
        voteOptions = options;
        votes.Clear();
        float voteSeconds = SHRUserFiles.GetFloat("VoteSeconds", 60f, 10f, 600f);
        voteEndsAt = Time.unscaledTime + voteSeconds;
        var text = new StringBuilder("<b>投票：" + voteQuestion + "</b>\n");
        for (int i = 0; i < voteOptions.Length; i++) text.Append($"{i + 1}. {voteOptions[i]}\n");
        text.Append($"<size=70%>チャットに番号を書いて投票（{voteSeconds:0}秒）</size>");
        SHRChatCommands.AnnounceToAll(text.ToString());
    }

    private static void CheckVote(PlayerControl source, string answer)
    {
        if (voteQuestion == null || !int.TryParse(answer, out int number) || number < 1 || number > voteOptions.Length) return;
        votes[source.PlayerId] = number - 1;
    }

    private static void UpdateVote()
    {
        if (voteQuestion != null && Time.unscaledTime >= voteEndsAt) FinishVote();
    }

    private static void FinishVote()
    {
        var text = new StringBuilder("<b>投票結果：" + voteQuestion + "</b>\n");
        int best = votes.Count == 0 ? -1 : votes.Values.GroupBy(v => v).OrderByDescending(g => g.Count()).First().Count();
        for (int i = 0; i < voteOptions.Length; i++)
        {
            int count = votes.Values.Count(v => v == i);
            string line = $"{i + 1}. {voteOptions[i]} … {count}票";
            text.Append(count == best && best > 0 ? $"<color=#ffd700>{line}</color>" : line).Append('\n');
        }
        voteQuestion = null;
        voteOptions = null;
        votes.Clear();
        SHRChatCommands.AnnounceToAll(text.ToString().TrimEnd());
    }

    // ================= 試合後の成績 =================
    private static readonly Dictionary<byte, int> kills = new();
    private static string pendingSummary;

    [HarmonyPatch(typeof(IntroCutscene), nameof(IntroCutscene.CoBegin))]
    public static class ResetOnIntroPatch
    {
        public static void Prefix()
        {
            kills.Clear();
            afk.Clear();
        }
    }

    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.MurderPlayer))]
    public static class CountKillPatch
    {
        public static void Postfix(PlayerControl __instance, PlayerControl target)
        {
            if (!IsHostSHR || __instance == null || target?.Data == null || __instance == target || !target.Data.IsDead) return;
            kills[__instance.PlayerId] = kills.TryGetValue(__instance.PlayerId, out int count) ? count + 1 : 1;
        }
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd))]
    public static class SummaryOnGameEndPatch
    {
        // 役職などの情報が消える前に、成績を作っておく
        public static void Prefix()
        {
            if (!IsHostSHR || !SHRUserFiles.GetBool("GameSummary", true)) return;
            try { pendingSummary = BuildSummary(); }
            catch (Exception error) { Logger.Error($"SHR summary failed: {error}"); }
        }
    }

    private static string BuildSummary()
    {
        var text = new StringBuilder("<b>試合の成績</b>\n<size=70%>");
        foreach (var player in PlayerControl.AllPlayerControls.ToArray())
        {
            if (player?.Data == null || player.Data.Disconnected || player.notRealPlayer) continue;
            ExPlayerControl ex = player;
            string role = ex?.roleBase != null ? NameText.GetRoleInfoText(ex) : "";
            int done = 0, all = 0;
            foreach (var task in player.Data.Tasks.ToArray())
            {
                all++;
                if (task.Complete) done++;
            }
            int killCount = kills.TryGetValue(player.PlayerId, out int k) ? k : 0;
            string state = player.Data.IsDead ? "死亡" : "生存";
            text.Append($"{player.Data.PlayerName} {role} {state}");
            if (killCount > 0) text.Append($" キル{killCount}");
            if (all > 0) text.Append($" タスク{done}/{all}");
            text.Append('\n');
        }
        return text.ToString().TrimEnd() + "</size>";
    }

    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
    public static class SummaryInLobbyPatch
    {
        // ロビーに戻ってから、少し待って全員に出す
        public static void Postfix()
        {
            teamCountsSent = false;
            if (pendingSummary == null) return;
            string summary = pendingSummary;
            pendingSummary = null;
            teamCountsSent = false;
            new LateTask(() =>
            {
                if (IsHostSHR) SHRChatCommands.AnnounceToAll(summary);
            }, 4f, "SHR game summary");
        }
    }

    // ================= 試合開始時の陣営人数 =================
    private static bool teamCountsSent;

    /// <summary>試合が始まってから最初に呼ばれたときに、陣営ごとの人数を全員に知らせる。</summary>
    internal static void AnnounceTeamCountsOnce()
    {
        if (teamCountsSent || !IsHostSHR || !InGame || !SHRUserFiles.GetBool("AnnounceTeamCounts", true)) return;
        // 配役前（開始演出の前）に数えると全員クルーになるので、演出が終わって役職が付いてから数える
        if (IntroCutscene.Instance != null || ShipStatus.Instance == null
            || !ExPlayerControl.ExPlayerControls.Any(p => p?.roleBase != null && p.Role != SuperNewRoles.Roles.RoleId.None && p.Role != SuperNewRoles.Roles.RoleId.Crewmate)) return;
        teamCountsSent = true;
        // 配役が終わってイントロが明けてから数えて出す
        new LateTask(() =>
        {
            if (!IsHostSHR || !InGame) return;
            int crew = 0, impostor = 0, neutral = 0;
            foreach (var player in ExPlayerControl.ExPlayerControls)
            {
                if (player?.Data == null || player.Data.Disconnected) continue;
                // GM（観戦するホスト）は数えない
                if ((player.AmOwner && SHRGameMaster.Active) || SHRSpectators.IsSpectator(player)) continue;
                if ((player.roleBase?.AssignedTeam == SuperNewRoles.Roles.AssignedTeamType.Impostor || player.IsImpostor())) impostor++;
                else if (player.IsNeutral()) neutral++;
                else crew++;
            }
            SHRChatCommands.AnnounceToAll($"この試合の陣営\nクルー側 {crew} / インポスター {impostor} / 第三陣営 {neutral}");
        }, 3f, "SHR team counts");
    }

    // ================= 毎フレーム =================
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    public static class UpdatePatch
    {
        public static void Postfix()
        {
            if (!IsHostSHR)
            {
                currentQuiz = null;
                voteQuestion = null;
                return;
            }
            UpdateAfk();
            UpdateQuiz();
            UpdateVote();
            if (InGame) AnnounceTeamCountsOnce();
        }
    }
}
