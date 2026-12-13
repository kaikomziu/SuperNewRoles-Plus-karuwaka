using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using InnerNet;
using UnityEngine;
using SuperNewRoles.HelpMenus;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;

namespace SuperNewRoles.Mode;

public static class SHRChatCommands
{
    internal enum Command { None, List, EnabledRoles, RoleInfo, Welcome, Version, AllRoles, Settings, Winners, Template, Say, MyRole, KillFlash, EightBall, Dice, Coin, TohRoles, Glossary, Choose, Rps, Omikuji, Rules, Players, Quiz, Vote, Deco, Teleport, Tutorial, Rename, Moderator, Start, CancelStart, Kick, GameMaster, Ban, Unban, Stats, Roulette, Memo, ImpostorChat, JackalChat, Death, Whisper, KillCount, Ready, Ok, Afk, MeetingVote, Title, Site, Edit, Log, Bet, Replay, Spectate, OpenChat }
    internal const string CommanderTitle = "<size=200%><color=#ffa500>Super</color><color=#ff0000>Host</color><color=#00ff00>Roles</color></size>";
    private const string Separator = "<color=#4d4398><size=80%>|-----------------------------------------------------------------------------|</size></color>\n";
    private static readonly Dictionary<byte, (int GameId, Queue<(string Title, string Text)> Messages)> pendingReplies = new();
    // /ar の連続送信を止めるための世代番号。会議が始まったら進めて、残りの送信を捨てる
    private static int allRolesGeneration;
    private static readonly System.Random random = new();
    internal const string ForkNotice = "みつや氏が作成したSuperNewRolesPlusをかるわかが独自にフォークしたものです。";

    /// <summary>会議・追放中かどうか。この間は役職説明などの返信を出さない。</summary>
    private static bool InMeeting => MeetingHud.Instance != null || ExileController.Instance != null;

    /// <summary>会議開始時に呼ぶ。送信待ちの返信と /ar の残りをすべて捨てる。</summary>
    internal static void CancelPendingReplies()
    {
        allRolesGeneration++;
        pendingReplies.Clear();
    }

    internal static Command Parse(string text, out string argument)
    {
        argument = "";
        if (string.IsNullOrWhiteSpace(text)) return Command.None;
        string value = text.Trim();
        int separator = value.IndexOfAny(new[] { ' ', '\t', '\r', '\n', '　' });
        string name = separator < 0 ? value : value[..separator];
        if (separator >= 0) argument = value[(separator + 1)..].Trim();
        return name.Normalize(NormalizationForm.FormKC).ToLowerInvariant() switch
        {
            // TOH(TownOfHost系)のコマンドも同じ意味で使えるようにする
            "/cmd" or "/commands" or "/h" or "/help" => Command.List,
            "/n" or "/now" => Command.Settings,
            "/l" or "/lastresult" => Command.Winners,
            "/r" or "/roles" => Command.TohRoles,
            "/gr" or "/getinroles" => Command.EnabledRoles,
            "/ri" or "/roleinfo" => Command.RoleInfo,
            "/welcome" or "/wlc" => Command.Welcome,
            "/version" or "/v" => Command.Version,
            "/allroles" or "/ar" => Command.AllRoles,
            "/getsettings" or "/gs" => Command.Settings,
            "/winners" or "/w" or "/lastresult" or "/lr" or "/前回" => Command.Winners,
            "/death" or "/死因" => Command.Death,
            "/ws" or "/whisper" or "/ささやき" => Command.Whisper,
            "/kcount" or "/kc" or "/残り" => Command.KillCount,
            "/ready" or "/準備" => Command.Ready,
            "/ok" => Command.Ok,
            "/afk" => Command.Afk,
            "/mv" or "/meetingvote" => Command.MeetingVote,
            "/title" or "/称号" => Command.Title,
            "/site" or "/web" or "/サイト" or "/実績" => Command.Site,
            "/openchat" or "/oc" or "/line" or "/オープンチャット" or "/オプチャ" => Command.OpenChat,
            "/log" or "/ログ" => Command.Log,
            "/replay" or "/rp" or "/ふりかえり" or "/振り返り" => Command.Replay,
            "/spec" or "/観戦" => Command.Spectate,
            "/bet" or "/予想" => Command.Bet,
            "/t" or "/template" => Command.Template,
            "/say" => Command.Say,
            "/m" or "/myrole" => Command.MyRole,
            "/kf" => Command.KillFlash,
            "/8ball" or "/8" => Command.EightBall,
            "/dice" or "/d" => Command.Dice,
            "/coin" => Command.Coin,
            "/yougo" or "/glossary" or "/用語" => Command.Glossary,
            "/choose" or "/pick" or "/えらぶ" => Command.Choose,
            "/rps" or "/janken" or "/じゃんけん" => Command.Rps,
            "/omikuji" or "/おみくじ" => Command.Omikuji,
            "/rules" or "/rule" or "/ルール" => Command.Rules,
            "/players" or "/pl" => Command.Players,
            "/quiz" or "/クイズ" => Command.Quiz,
            "/c" or "/deco" or "/装飾" => Command.Deco,
            "/tp" or "/tpin" or "/tpout" => Command.Teleport,
            "/tutorial" or "/tuto" or "/チュートリアル" or "/kinamo" or "/近アモ" => Command.Tutorial,
            "/rename" or "/rn" or "/名前" => Command.Rename,
            "/mod" or "/moderator" or "/モデレーター" => Command.Moderator,
            "/start" or "/開始" => Command.Start,
            "/cancel" or "/stop" => Command.CancelStart,
            "/kick" or "/キック" => Command.Kick,
            "/gm" => Command.GameMaster,
            "/ban" => Command.Ban,
            "/unban" => Command.Unban,
            "/stats" or "/戦績" => Command.Stats,
            "/roulette" or "/ルーレット" => Command.Roulette,
            // スラッシュを付け忘れた「memo ～」もメモとして扱い、みんなに見せない
            "/memo" or "/メモ" or "/めも" or "memo" or "メモ" or "めも" => Command.Memo,
            "/ic" or "/impchat" => Command.ImpostorChat,
            "/jc" or "/jackalchat" => Command.JackalChat,
            "/vote" or "/投票" => Command.Vote,
            "/edit" or "/編集" => Command.Edit,
            _ => Command.None,
        };
    }

    internal static bool IsCommand(string text) => Parse(text, out _) != Command.None;
    internal static bool IsAllowed(Command command, bool host) => command is not (Command.Say or Command.Vote or Command.Start or Command.CancelStart or Command.Kick or Command.Ban or Command.Unban or Command.Ready or Command.MeetingVote or Command.Edit or Command.Log) || host;

    internal static bool IsEnabled(bool supported, bool hidden, bool availableOnMap, int count, int percentage)
        => supported && !hidden && availableOnMap && count > 0 && percentage > 0;

    internal static string FormatCommandList(string help, string heading)
    {
        var lines = help.Replace("\r", "").Split('\n');
        int firstCommand = Array.FindIndex(lines, line => line.StartsWith('/'));
        if (firstCommand < 0) firstCommand = lines.Length;
        var result = new StringBuilder("<align=left><size=60%>");
        result.Append(Separator).Append(string.Join("\n", lines.Take(firstCommand))).Append("\n\n").Append(Separator)
            .Append($"<size=100%><b>{heading}</b></size>\n");
        foreach (var line in lines.Skip(firstCommand))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            int colon = line.IndexOf(':');
            if (colon < 0 || !line.StartsWith('/'))
            {
                // 見出し・説明行
                result.Append($"<size=90%><b><color=#b8860b>{line}</color></b></size>\n\n");
                continue;
            }
            string color = CommandColor(line[..colon]);
            result.Append($"<color={color}><size=80%><b>{line[..colon]}</b></size></color> : \n{line[(colon + 1)..].TrimStart()}")
                .Append("\n\n");
        }
        return result.Append(Separator).Append("</size></align>").ToString();
    }

    // /cmd の色分け（チャットの背景が白なので濃いめの色）
    private static string CommandColor(string usage)
    {
        string name = usage.Split(' ', '(', '[')[0].ToLowerInvariant();
        return name switch
        {
            "/roulette" or "/stats" or "/8ball" or "/dice" or "/coin" or "/choose" or "/rps" or "/omikuji" or "/quiz" or "/c" => "#d2691e", // 遊び: オレンジ
            "/ban" or "/unban" or "/edit" or "/memo" or "/gm" or "/mod" or "/start" or "/cancel" or "/kick" or "/rename" or "/rules" or "/players" or "/vote" or "/say" or "/kf" or "/tp" or "/t" or "/template" => "#2e8b57", // 部屋運営: 緑
            "/h" or "/n" or "/r" or "/l" => "#8a2be2", // TOH系: 紫
            "/tutorial" or "/yougo" or "/ri" or "/roleinfo" or "/gr" or "/getinroles" or "/m" or "/myrole" or "/ar" => "#1e64c8", // 役職・解説: 青
            _ => "#4d4398",
        };
    }

    internal static string FormatRoleTitle(string coloredName)
        => $"<align=left><size=180%>{coloredName}</size></align>";

    internal static string FormatRoleInfo(string team, string intro, string description, string settingsTitle, string settings, string roleKey)
        => $"<align=left><size=80%>\n{team}\n</size>"
            + (string.IsNullOrWhiteSpace(intro) ? "" : $"<size=100%>「{intro}」</size>\n\n")
            + $"<size=80%>{description}\n</size>"
            + $"<size=70%>{settingsTitle}:\n{settings}\n<color=#00000000>{roleKey}</color></size></align>";

    public static void Handle(PlayerControl source, string text)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || source?.Data == null || source.Data.Disconnected) return;
        var command = Parse(text, out string argument);
        // 会議中に全役職の説明を流すと画面が埋まるので、/ar だけは会議中に使えない
        if (command == Command.AllRoles && InMeeting) return;
        if (!IsAllowed(command, SHRModerators.IsModerator(source)))
        {
            Reply(source, CommanderTitle, ModTranslation.GetString("SHR.Commands.HostOnly"));
            return;
        }
        switch (command)
        {
            case Command.List:
                Reply(source, CommanderTitle, FormatCommandList(ModTranslation.GetString("SHR.Commands.Help") + "\n" + ModTranslation.GetString("SHR.Commands.ExtraHelp")
                    + "\n" + ModTranslation.GetString("SHR.Commands.TemplateHelp") + "\n" + ModTranslation.GetString("SHR.Commands.SayMyRoleHelp")
                    + "\n" + ModTranslation.GetString("SHR.Commands.KillFlashHelp"),
                    ModTranslation.GetString("SHR.Commands.RoleCommandsHeading")));
                break;
            case Command.EnabledRoles:
                Reply(source, CommanderTitle, EnabledRoles(), wrapLongLines: false);
                break;
            case Command.RoleInfo:
                RoleInfo(source, argument);
                break;
            case Command.Welcome:
                foreach (var viewer in Recipients(source, false)) SendWelcome(viewer);
                break;
            case Command.Version:
                PublicReply(source, "SuperHostRoles / SuperNewRoles " + VersionInfo.VersionString + "\n" + ForkNotice);
                break;
            case Command.AllRoles:
                AllRoles(source, argument);
                break;
            case Command.Settings:
                PublicReply(source, Settings());
                break;
            case Command.Winners:
                PublicReply(source, SuperNewRoles.Patches.SendChatPatch.GetWinnerMessage());
                break;
            case Command.Template:
                SendTemplate(source, argument);
                break;
            case Command.Say:
                if (string.IsNullOrWhiteSpace(argument))
                    Reply(source, CommanderTitle, ModTranslation.GetString("SHR.Commands.SayUsage"));
                else
                    foreach (var viewer in Recipients(source, false))
                        Reply(viewer, "<color=#ff0000>" + ModTranslation.GetString("SHR.Commands.MessageFromHost") + "</color>", argument);
                break;
            case Command.MyRole:
                if (AmongUsClient.Instance.GameState != InnerNetClient.GameStates.Started || ((ExPlayerControl)source)?.roleBase == null)
                    Reply(source, CommanderTitle, ModTranslation.GetString("HelpMenu.MyRoleInformation.InLobbyText"));
                else SendRoleInfo(source, ((ExPlayerControl)source).roleBase);
                break;
            case Command.KillFlash:
                SHRKillFlash.Request(source);
                break;
            case Command.TohRoles:
                // TOH の /r は「役職名あり → 説明」「なし → 役職一覧」
                if (string.IsNullOrWhiteSpace(argument)) Reply(source, CommanderTitle, EnabledRoles(), wrapLongLines: false);
                else RoleInfo(source, argument);
                break;
            case Command.Choose:
                Choose(source, argument);
                break;
            case Command.Rps:
                Rps(source, argument);
                break;
            case Command.Omikuji:
                AnnounceToAll(source, source.Data.PlayerName + " のおみくじ → <size=150%>" + Pick(SHRUserFiles.Lines(SHRUserFiles.OmikujiFile) is { Length: > 0 } o ? o : OmikujiResults) + "</size>");
                break;
            case Command.Edit:
                Reply(source, CommanderTitle, SHRFileEditor.Handle(source, argument));
                break;
            case Command.Rules:
                Reply(source, CommanderTitle, ReadRules());
                break;
            case Command.Tutorial:
                Reply(source, CommanderTitle, SHRTutorial.Get(text, argument));
                break;
            case Command.Moderator:
                Reply(source, CommanderTitle, SHRModerators.Handle(source, argument));
                break;
            case Command.Start:
                if (AmongUsClient.Instance.GameState != InnerNetClient.GameStates.Joined || GameStartManager.Instance == null)
                    Reply(source, CommanderTitle, "/start はロビーでだけ使えます。");
                else
                {
                    AnnounceToAll($"{source.Data.PlayerName} がゲームを開始しました");
                    GameStartManager.Instance.BeginGame();
                }
                break;
            case Command.CancelStart:
                if (SHRRoomTools.CancelAutoStart())
                    AnnounceToAll($"{source.Data.PlayerName} が自動開始を取り消しました");
                if (GameStartManager.Instance != null && AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Joined)
                {
                    GameStartManager.Instance.ResetStartState();
                    AnnounceToAll($"{source.Data.PlayerName} が開始を取り消しました");
                }
                break;
            case Command.Ban:
            case Command.Unban:
                if (SHRRoomTools.Ban(source, argument, command == Command.Unban) is { } banReply) Reply(source, CommanderTitle, banReply);
                break;
            case Command.Stats:
                if (argument.Trim().Equals("reset", StringComparison.OrdinalIgnoreCase) && !source.AmOwner)
                    Reply(source, CommanderTitle, ModTranslation.GetString("SHR.Commands.HostOnly"));
                else Reply(source, CommanderTitle, SHRRoomTools.StatsText(argument));
                break;
            case Command.Roulette:
                SHRRoomTools.Roulette(source, argument);
                break;
            case Command.Memo:
                // メモは一人ずつ別々で、書いた本人にだけ見える
                SHRRoomTools.HideCommandFromOthers(source);
                Reply(source, CommanderTitle, SHRRoomTools.Memo(source, argument));
                break;
            case Command.Death:
                SHRMoreTools.DeathCommand(source);
                break;
            case Command.Whisper:
                SHRMoreTools.Whisper(source, argument);
                break;
            case Command.KillCount:
                SHRMoreTools.KillCount(source);
                break;
            case Command.Ready:
                SHRMoreTools.ReadyCheck(source);
                break;
            case Command.Ok:
                SHRMoreTools.ReadyOk(source);
                break;
            case Command.Afk:
                SHRMoreTools.ToggleAfk(source);
                break;
            case Command.MeetingVote:
                SHRMoreTools.MeetingVote(source);
                break;
            case Command.Replay:
                SHRReplay.Show(source);
                break;
            case Command.Spectate:
                SHRSpectators.Toggle(source);
                break;
            case Command.Log:
                SHRMoreTools2.ShowLog(source);
                break;
            case Command.Bet:
                SHRMoreTools2.Bet(source, argument);
                break;
            case Command.OpenChat:
                // https:// を付けると伏せられるので付けない
                Reply(source, CommanderTitle, "<b>LINE オープンチャット</b>\n「アモアス（Among Us）MODかるわか村！ 雑談多め！」\nline.me/ti/g2/skGzwxaXbcREVKG_sCj-kLBKzBf3gJtPONSgHA\n<size=75%>LINE で名前を検索するか、上のアドレスをブラウザで開いてね。</size>");
                break;
            case Command.Site:
                // Among Us は https:// が付くと伏せるので、付けずに書く
                Reply(source, CommanderTitle, "<b>実績・ランキングのサイト</b>\nkaikomziu.github.io/shr-records\n<size=75%>ブラウザのアドレス欄にそのまま打ってね。\nフレンドコードを入れると自分の称号と戦績が見られます。</size>");
                break;
            case Command.Title:
                SHRMoreTools.TitleCommand(source, argument);
                break;
            case Command.ImpostorChat:
            case Command.JackalChat:
                SHRRoomTools.HideCommandFromOthers(source);
                SHRRoomTools.TeamChat(source, argument, command == Command.JackalChat);
                break;
            case Command.GameMaster:
                if (!source.AmOwner) Reply(source, CommanderTitle, ModTranslation.GetString("SHR.Commands.HostOnly"));
                else if (AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started) Reply(source, CommanderTitle, "/gm はロビーでだけ切り替えられます。");
                else AnnounceToAll(SHRGameMaster.Toggle(argument));
                break;
            case Command.Kick:
            {
                var target = SHRModerators.FindByColorOrName(argument);
                if (target == null || target.AmOwner || (!source.AmOwner && SHRModerators.IsModerator(target)))
                {
                    Reply(source, CommanderTitle, "使い方: /kick 番号・色・名前（番号は /players で確認。ホストとモデレーターはキックできません）");
                    break;
                }
                int clientId = AmongUsClient.Instance.GetClientIdFromCharacter(target);
                if (clientId < 0) break;
                AnnounceToAll($"{source.Data.PlayerName} が {target.Data.PlayerName} をキックしました");
                AmongUsClient.Instance.KickPlayer(clientId, false);
                break;
            }
            case Command.Rename:
                Rename(source, argument);
                break;
            case Command.Teleport:
                LobbyTeleport(source, text.TrimStart().Split(new[] { ' ', '\u3000' })[0].ToLowerInvariant(), argument);
                break;
            case Command.Deco:
                Deco(source, argument);
                break;
            case Command.Quiz:
                SHRExtras.StartQuiz(source);
                break;
            case Command.Vote:
                SHRExtras.HandleVote(source, argument);
                break;
            case Command.Players:
                Reply(source, CommanderTitle, PlayerList(), wrapLongLines: false);
                break;
            case Command.Glossary:
                // 用語解説は本人にだけ返す
                Reply(source, CommanderTitle, SHRGlossary.Lookup(argument));
                break;
            case Command.EightBall:
                EightBall(source, argument);
                break;
            case Command.Dice:
                Dice(source, argument);
                break;
            case Command.Coin:
                AnnounceToAll(source, ModTranslation.GetString("SHR.Fun.Coin", source.Data.PlayerName,
                    ModTranslation.GetString(random.Next(2) == 0 ? "SHR.Fun.CoinHeads" : "SHR.Fun.CoinTails")));
                break;
        }
    }

    // ---- お遊びコマンド（結果は全員に見える） ----
    private static void EightBall(PlayerControl source, string question)
    {
        if (string.IsNullOrWhiteSpace(question))
        {
            Reply(source, CommanderTitle, ModTranslation.GetString("SHR.Fun.EightBallUsage"));
            return;
        }
        string[] answers = SHRUserFiles.Lines(SHRUserFiles.EightBallFile);
        if (answers.Length == 0) answers = ModTranslation.GetString("SHR.Fun.EightBallAnswers").Split('|');
        string answer = answers[random.Next(answers.Length)];
        AnnounceToAll(source, ModTranslation.GetString("SHR.Fun.EightBall", source.Data.PlayerName, question, answer));
    }

    private static void Dice(PlayerControl source, string argument)
    {
        // 面の数は 2〜1000。省略時は6面
        int sides = 6;
        if (!string.IsNullOrWhiteSpace(argument) && (!int.TryParse(argument.Trim(), out sides) || sides < 2 || sides > 1000))
        {
            Reply(source, CommanderTitle, ModTranslation.GetString("SHR.Fun.DiceUsage"));
            return;
        }
        AnnounceToAll(source, ModTranslation.GetString("SHR.Fun.Dice", source.Data.PlayerName, sides, random.Next(1, sides + 1)));
    }

    // /c <size=150%>本文 … タグ付きの発言を、名前欄の仕組みで全員に送り直す（MODなしの人にもタグが効く）
    private static float DecoMaxSizePercent => SHRUserFiles.GetFloat("DecoMaxSizePercent", 300f, 100f, 500f);
    private static void Deco(PlayerControl source, string argument)
    {
        if (string.IsNullOrWhiteSpace(argument))
        {
            Reply(source, CommanderTitle, "使い方: /c 本文（<size=150%> <color=#ff0000> <b> <i> <u> <s> などのタグが使えます）\n例: /c <size=200%><color=red>集合！</color></size>");
            return;
        }
        // マイナスのサイズ（文字が裏返る・巨大化する）は EHR と同じく無効にする
        argument = Regex.Replace(argument, @"<size=-[^>]*>", "", RegexOptions.IgnoreCase);
        // 大きすぎる文字は画面を埋めるので上限をかける
        string text = Regex.Replace(argument, @"<size=(\d+(?:\.\d+)?)(%?)>", match =>
        {
            if (!float.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)) return "";
            if (match.Groups[2].Value != "%") value *= 100f / 2.5f; // 単位なしは文字サイズ指定なので % に直す(既定約2.5)
            return $"<size={Math.Min(value, DecoMaxSizePercent).ToString("0", CultureInfo.InvariantCulture)}%>";
        }, RegexOptions.IgnoreCase);
        // 名前欄を壊すタグ・画像は使わせない
        text = Regex.Replace(text, @"</?(align|br|sprite|link|pos|voffset|line-height|page|space|width|margin|indent|rotate)\b[^>]*>", "", RegexOptions.IgnoreCase);
        if (VisibleReplyLength(text) > 120) text = Regex.Replace(text, "<[^>]*>", "")[..120] + "…";
        AnnounceToAll($"<b>{source.Data.PlayerName}</b>\n" + text);
    }

    // /rename 新しい名前 … ロビーで自分の名前を変える（ホストは /rename 色 名前 で他の人も変えられる）
    private static void Rename(PlayerControl source, string argument)
    {
        if (AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started)
        {
            Reply(source, CommanderTitle, "/rename はロビーでだけ使えます。");
            return;
        }
        PlayerControl target = source;
        string name = argument.Trim();
        if (SHRModerators.IsModerator(source))
        {
            // ホスト・モデレーターは先頭に色名を付けると、その色の人の名前を変えられる
            var parts = name.Split(new[] { ' ', '\u3000' }, 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2)
            {
                var other = PlayerControl.AllPlayerControls.ToArray().FirstOrDefault(p => p?.Data != null && !p.Data.Disconnected
                    && Palette.GetColorName(p.Data.DefaultOutfit.ColorId).Equals(parts[0], StringComparison.OrdinalIgnoreCase));
                if (other != null) { target = other; name = parts[1].Trim(); }
            }
        }
        // タグは使わせない（名前欄が壊れるため）、長さはバニラと同じ10文字まで
        name = Regex.Replace(name, "<[^>]*>", "").Trim();
        if (name.Length == 0 || name.Length > 10)
        {
            Reply(source, CommanderTitle, "使い方: /rename 新しい名前（1〜10文字）" + (SHRModerators.IsModerator(source) ? "\nホスト・モデレーターは /rename 色 名前 で他の人の名前も変えられます" : ""));
            return;
        }
        string old = target.Data.PlayerName;
        target.RpcSetName(name);
        AnnounceToAll($"{old} → {name} に名前を変えました");
    }

    // /tp i（中）・/tp o（外）… ロビーの船の中と外に移動（EHR と同じ座標）
    private static void LobbyTeleport(PlayerControl source, string commandName, string argument)
    {
        if (AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started)
        {
            Reply(source, CommanderTitle, "/tp はロビーでだけ使えます。");
            return;
        }
        string where = commandName == "/tpin" ? "i" : commandName == "/tpout" ? "o" : argument.Trim().ToLowerInvariant();
        Vector2? position = where switch
        {
            "i" or "in" or "中" or "なか" => new Vector2(-0.2f, 1.3f),
            "o" or "out" or "外" or "そと" => new Vector2(0.1f, 3.8f),
            _ => null,
        };
        if (position == null)
        {
            Reply(source, CommanderTitle, "使い方: /tp i（船の中へ） / /tp o（船の外へ）");
            return;
        }
        source.NetTransform.RpcSnapTo(position.Value);
        // 外に出た人を覚えておき、開始のカウントダウンで中に戻す
        if (position.Value.y > 3f) OutsidePlayers.Add(source.PlayerId);
        else OutsidePlayers.Remove(source.PlayerId);
    }

    internal static readonly HashSet<byte> OutsidePlayers = new();

    /// <summary>開始のカウントダウンが始まったら、外にいる人を船の中に戻す</summary>
    [HarmonyLib.HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.BeginGame))]
    public static class ReturnInsideOnStartPatch
    {
        public static void Postfix()
        {
            if (AmongUsClient.Instance == null || !AmongUsClient.Instance.AmHost || OutsidePlayers.Count == 0) return;
            foreach (var player in PlayerControl.AllPlayerControls.ToArray())
            {
                if (player?.Data == null || player.Data.Disconnected || !OutsidePlayers.Contains(player.PlayerId)) continue;
                player.NetTransform.RpcSnapTo(new Vector2(-0.2f, 1.3f));
            }
            OutsidePlayers.Clear();
        }
    }

    private static readonly string[] OmikujiResults = { "大吉", "中吉", "小吉", "吉", "末吉", "凶", "大凶", "インポスター吉" };
    private static readonly string[] RpsHands = { "グー", "チョキ", "パー" };

    private static string Pick(string[] values) => values[random.Next(values.Length)];

    // /choose A B C … から1つ選ぶ
    private static void Choose(PlayerControl source, string argument)
    {
        var options = argument.Split(new[] { ' ', '\t', '　', ',', '、' }, StringSplitOptions.RemoveEmptyEntries);
        if (options.Length < 2)
        {
            Reply(source, CommanderTitle, "使い方: /choose 選択肢1 選択肢2 …（2つ以上、スペースか「、」区切り）");
            return;
        }
        AnnounceToAll(source, source.Data.PlayerName + " の「" + string.Join(" / ", options) + "」\n→ <size=150%>" + Pick(options) + "</size>");
    }

    // /rps グー|チョキ|パー でホスト(MOD)とじゃんけん
    private static void Rps(PlayerControl source, string argument)
    {
        string hand = argument.Trim() switch
        {
            "グー" or "ぐー" or "g" or "rock" => "グー",
            "チョキ" or "ちょき" or "c" or "scissors" => "チョキ",
            "パー" or "ぱー" or "p" or "paper" => "パー",
            _ => null,
        };
        if (hand == null)
        {
            Reply(source, CommanderTitle, "使い方: /rps グー / チョキ / パー");
            return;
        }
        string mine = Pick(RpsHands);
        int a = Array.IndexOf(RpsHands, hand), c = Array.IndexOf(RpsHands, mine);
        // グー(0)はチョキ(1)に、チョキ(1)はパー(2)に、パー(2)はグー(0)に勝つ
        string result = a == c ? "あいこ" : (a + 1) % 3 == c ? "勝ち！" : "負け…";
        AnnounceToAll(source, source.Data.PlayerName + " " + hand + " vs SHR " + mine + " → <size=150%>" + result + "</size>");
    }

    // ホストが書いた部屋ルール（rules.txt）を出す
    private static string ReadRulesOrNull() => SHRUserFiles.Text(SHRUserFiles.RulesFile) is { Length: > 0 } t ? t : null;
    private static string ReadRules() => ReadRulesOrNull() ?? "この部屋のルールは設定されていません（SHRSettings\\rules.txt）。";

    // 部屋にいる人と MOD の有無
    private static string PlayerList() => SHRModerators.NumberedList(true);

    private static void AnnounceToAll(PlayerControl source, string text) => AnnounceToAll(text);

    internal static void AnnounceToAll(string text)
    {
        foreach (var viewer in PlayerControl.AllPlayerControls.ToArray())
            if (viewer?.Data != null && !viewer.Data.Disconnected && !viewer.notRealPlayer)
                Reply(viewer, CommanderTitle, text);
    }

    private static void SendTemplate(PlayerControl source, string argument)
    {
        string tag = argument.Split(new[] { ' ', '\t', '　' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        try
        {
            var messages = SHRTemplates.Read(tag ?? "", out var tags);
            if (messages.Length == 0)
            {
                Reply(source, CommanderTitle, ModTranslation.GetString("SHR.Commands.TemplateUsage", tag ?? "", string.Join(" / ", tags)));
                return;
            }
            foreach (string message in messages) PublicReply(source, message);
        }
        catch (Exception error)
        {
            Logger.Error($"SHR template read failed: {error}");
            Reply(source, CommanderTitle, ModTranslation.GetString("SHR.Commands.TemplateReadFailed"));
        }
    }

    private static void SendWelcome(PlayerControl player)
        => Reply(player, CommanderTitle, ModTranslation.GetString("SHR.Commands.Welcome", VersionInfo.VersionString) + "\n" + ForkNotice
            + (SHRUserFiles.Text(SHRUserFiles.WelcomeFile) is { Length: > 0 } extra ? "\n" + extra : ""));

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerJoined))]
    public static class WelcomeOnJoinPatch
    {
        public static void Postfix([HarmonyArgument(0)] ClientData data)
        {
            var client = AmongUsClient.Instance;
            if (client?.AmHost != true || data == null || data.Id == client.ClientId
                || !ModeManager.IsMode(ModeId.SuperHostRoles)) return;
            int gameId = client.GameId;
            int attempts = 0;
            new LateTask(TrySend, 2f, "SHR welcome new player");

            void TrySend()
            {
                var current = AmongUsClient.Instance;
                if (current?.AmHost != true || current.GameId != gameId
                    || current.GameState != InnerNetClient.GameStates.Joined
                    || !ModeManager.IsMode(ModeId.SuperHostRoles)
                    || current.GetClient(data.Id)?.Pointer != data.Pointer) return;
                var player = data.Character;
                if (player?.Data == null || PlayerControl.LocalPlayer?.Data == null || HudManager.Instance?.Chat == null)
                {
                    if (++attempts < 60) new LateTask(TrySend, 0.5f, "SHR wait for welcome recipient");
                    return;
                }
                if (!player.Data.Disconnected && !player.notRealPlayer)
                {
                    SendWelcome(player);
                    // rules.txt があればルールも一緒に案内する
                    if (SHRUserFiles.GetBool("SendRulesOnJoin", true) && ReadRulesOrNull() is not null) Reply(player, CommanderTitle, ReadRules());
                }
            }
        }
    }

    private static void PublicReply(PlayerControl source, string text)
    {
        foreach (var viewer in Recipients(source, false)) Reply(viewer, CommanderTitle, text);
    }

    private static PlayerControl[] Recipients(PlayerControl source, bool personal)
        => SHRModerators.IsModerator(source) && !personal ? PlayerControl.AllPlayerControls.ToArray()
            .Where(player => player?.Data != null && !player.Data.Disconnected && !player.notRealPlayer).ToArray() : new[] { source };

    internal static bool TryAllRolesArguments(string argument, out float interval, out bool personal)
    {
        interval = 1f;
        personal = false;
        var args = argument.Split(new[] { ' ', '\t', '\u3000' }, StringSplitOptions.RemoveEmptyEntries);
        if (args.Length == 0) return true;
        if (args.Length > 2 || !float.TryParse(args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out interval)
            || !float.IsFinite(interval) || interval < 0f) return false;
        if (args.Length == 2)
        {
            personal = args[1].Equals("mp", StringComparison.OrdinalIgnoreCase)
                || args[1].Equals("myp", StringComparison.OrdinalIgnoreCase) || args[1].Equals("myplayer", StringComparison.OrdinalIgnoreCase);
            if (!personal) return false;
        }
        return true;
    }

    private static void AllRoles(PlayerControl source, string argument)
    {
        if (!TryAllRolesArguments(argument, out float interval, out bool personal))
        {
            Reply(source, CommanderTitle, ModTranslation.GetString("SHR.Commands.AllRolesUsage"));
            return;
        }
        var roles = CustomRoleManager.AllRoles.Where(role => SHRRoleTypes.HasImplementedSupport(role.Role)
            && !role.HiddenOption && !RoleReleaseLock.IsLocked(role.Role)).ToArray();
        var recipients = Recipients(source, personal);
        int game = AmongUsClient.Instance.GameId;
        int generation = allRolesGeneration;
        for (int i = 0; i < roles.Length; i++)
        {
            string name = roles[i].Role.ToString();
            new LateTask(() =>
            {
                if (AmongUsClient.Instance?.AmHost != true || AmongUsClient.Instance.GameId != game
                    || !ModeManager.IsMode(ModeId.SuperHostRoles)
                    || generation != allRolesGeneration || InMeeting) return;
                foreach (var viewer in recipients)
                    if (viewer?.Data != null && !viewer.Data.Disconnected && PlayerControl.AllPlayerControls.Contains(viewer)) RoleInfo(viewer, name);
            }, i * interval, "SHR all role descriptions");
        }
    }

    private static string Settings()
    {
        var text = new StringBuilder();
        var options = GameOptionsManager.Instance.CurrentGameOptions;
        text.AppendLine(ModTranslation.GetString("SHR.Commands.SettingsTitle"));
        text.AppendLine(IGameOptionsExtensions.ToHudString(options, PlayerControl.AllPlayerControls.Count));
        var listed = new HashSet<CustomOption>();
        foreach (var category in CustomOptionManager.GetOptionCategories())
        {
            if (category.IsModifier) continue;
            var visible = category.Options.Where(option => option.ShouldDisplay()).ToArray();
            if (visible.Length == 0) continue;
            text.AppendLine().AppendLine(ModTranslation.GetString(category.Name));
            foreach (var option in visible)
                Append(option, 0);
        }
        return text.ToString();

        void Append(CustomOption option, int depth)
        {
            if (!option.ShouldDisplay() || !listed.Add(option)) return;
            text.AppendLine(new string(' ', depth * 2) + ModTranslation.GetString(option.Name) + ": " + option.GetCurrentSelectionString());
            foreach (var child in option.ChildrenOption) Append(child, depth + 1);
        }
    }

    internal static void Reply(PlayerControl source, string title, string text, bool wrapLongLines = true)
    {
        var platform = AmongUsClient.Instance.GetClientFromCharacter(source)?.PlatformData?.Platform
            ?? AmongUsClient.Instance.GetClient(source.OwnerId)?.PlatformData?.Platform;
        bool isSwitch = platform == null || platform == Platforms.Switch;
        if (isSwitch && wrapLongLines) text = WrapLongReplyLines(text);
        Logger.Info($"Command reply: player={source.PlayerId}, platform={platform?.ToString() ?? "Unknown"}, shortLines={isSwitch}, longestLine={text.Split('\n').Max(VisibleReplyLength)}", "SHRChatCommands");
        int gameId = AmongUsClient.Instance.GameId;
        bool running = pendingReplies.TryGetValue(source.PlayerId, out var pending) && pending.GameId == gameId;
        var messages = running ? pending.Messages : new Queue<(string Title, string Text)>();
        bool first = true;
        foreach (string part in SplitReply(title, text))
        {
            messages.Enqueue((first ? title : null, part));
            first = false;
        }
        if (running || messages.Count == 0) return;
        pendingReplies[source.PlayerId] = (gameId, messages);
        SendNext();

        void SendNext()
        {
            if (!pendingReplies.TryGetValue(source.PlayerId, out var current) || current.Messages != messages) return;
            if (AmongUsClient.Instance?.AmHost != true || AmongUsClient.Instance.GameId != gameId
                || !ModeManager.IsMode(ModeId.SuperHostRoles) || source?.Data == null || source.Data.Disconnected)
            {
                pendingReplies.Remove(source.PlayerId);
                return;
            }
            var message = messages.Dequeue();
            SHRMeetingChat.Reply(source, message.Text, message.Title, textInName: true);
            if (messages.Count == 0) pendingReplies.Remove(source.PlayerId);
            else new LateTask(SendNext, 0.5f, "SHR command reply");
        }
    }

    internal static string FormatReplyName(string title, string text)
        => "<align=left>" + ((string.IsNullOrEmpty(title) ? "" : title + "\n") + text)
            .Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "<br>");

    internal static string WrapLongReplyLines(string text)
    {
        var result = new StringBuilder();
        bool firstLine = true;
        foreach (string line in text.Split('\n'))
        {
            if (!firstLine) result.Append('\n');
            firstLine = false;
            var remaining = new StringBuilder();
            int count = 0, boundary = 0;
            foreach (Match token in Regex.Matches(line, @"<[^>]*>|[\uD800-\uDBFF][\uDC00-\uDFFF]|[\s\S]"))
            {
                remaining.Append(token.Value);
                if (token.Value.StartsWith('<')) continue;
                count++;
                if ("。、，,.!?！？；;：: \t".Contains(token.Value) && count >= 16) boundary = remaining.Length;
                if (count < 24) continue;
                int length = boundary > 0 ? boundary : remaining.Length;
                result.Append(remaining.ToString(0, length)).Append('\n');
                remaining.Remove(0, length);
                count = VisibleReplyLength(remaining.ToString());
                boundary = 0;
            }
            result.Append(remaining);
        }
        return result.ToString();
    }

    private static int VisibleReplyLength(string text)
        => Regex.Matches(Regex.Replace(text, "<[^>]*>", ""), @"[\uD800-\uDBFF][\uDC00-\uDFFF]|[\s\S]").Count;

    internal static IEnumerable<string> SplitReply(string title, string text)
    {
        const int maximumBytes = 1000;
        var openTags = new List<(string Name, string Text)>();
        var result = new List<string>();
        var current = new StringBuilder();
        bool hasContent = false;
        int lineEnd = 0;
        int nextLineToken = 0;
        var lineTags = new List<(string Name, string Text)>();
        string ClosingTags() => string.Concat(openTags.AsEnumerable().Reverse().Select(tag => $"</{tag.Name}>"));
        bool ExceedsLimit(string body) => Encoding.UTF8.GetByteCount(FormatReplyName(result.Count == 0 ? title : null, body)) + 1 > maximumBytes;
        var tokens = Regex.Matches(text, @"<[^>]*>|[\uD800-\uDBFF][\uDC00-\uDFFF]|[\s\S]");
        for (int index = 0; index < tokens.Count; index++)
        {
            string value = tokens[index].Value;
            var nextTags = new List<(string Name, string Text)>(openTags);
            var tag = Regex.Match(value, @"^<(/?)(align|size|color|b|i|u|s|mark|voffset|indent|line-height|cspace|mspace|nobr)(?:=[^>]*)?>$", RegexOptions.IgnoreCase);
            if (tag.Success)
            {
                string name = tag.Groups[2].Value.ToLowerInvariant();
                if (tag.Groups[1].Length == 0) nextTags.Add((name, value));
                else if (nextTags.Count > 0 && nextTags[^1].Name == name) nextTags.RemoveAt(nextTags.Count - 1);
            }
            string nextClosing = string.Concat(nextTags.AsEnumerable().Reverse().Select(entry => $"</{entry.Name}>"));
            if (ExceedsLimit(current.ToString() + value + nextClosing))
            {
                if (!hasContent) throw new ArgumentException("Chat title or formatting exceeds the reply byte limit.");
                if (lineEnd > 0)
                {
                    current.Length = lineEnd;
                    openTags = lineTags;
                    result.Add(current.ToString() + ClosingTags());
                    current.Clear();
                    foreach (var entry in openTags) current.Append(entry.Text);
                    hasContent = false;
                    lineEnd = 0;
                    index = nextLineToken - 1;
                    continue;
                }
                result.Add(current.ToString() + ClosingTags());
                current.Clear();
                foreach (var entry in openTags) current.Append(entry.Text);
                hasContent = false;
                if (ExceedsLimit(current.ToString() + value + nextClosing))
                    throw new ArgumentException("Chat title or formatting exceeds the reply byte limit.");
            }
            current.Append(value);
            openTags = nextTags;
            hasContent = true;
            if (value == "\n")
            {
                lineEnd = current.Length;
                nextLineToken = index + 1;
                lineTags = new List<(string Name, string Text)>(openTags);
            }
        }
        if (hasContent) result.Add(current.ToString() + ClosingTags());
        return result;
    }

    internal static string FormatEnabledRoleRows(IEnumerable<string> entries)
        => string.Join("\n", entries.Select(entry => $"<nobr>{entry}</nobr>").Chunk(4)
            .Select(row => string.Join("　", row)));

    internal static string EnabledRoles()
    {
        byte map = GameOptionsManager.Instance.CurrentGameOptions.MapId;
        var entries = RoleOptionManager.RoleOptions.Select(option =>
            (Option: option, Role: CustomRoleManager.AllRoles.FirstOrDefault(role => role.Role == option.RoleId)))
            .Where(entry => entry.Role != null && IsEnabled(SHRRoleTypes.HasImplementedSupport(entry.Option.RoleId),
                entry.Role.HiddenOption, SHRRoleTypes.IsAvailableOnMap(entry.Option.RoleId, map)
                    && (entry.Role.AvailableMaps.Length == 0 || entry.Role.AvailableMaps.Any(value => (byte)value == map)),
                entry.Option.NumberOfCrews, entry.Option.Percentage))
            .OrderBy(entry => entry.Option.AssignTeam == AssignedTeamType.Impostor ? 0
                : entry.Option.AssignTeam == AssignedTeamType.Crewmate ? 1 : 2)
            .ThenByDescending(entry => entry.Option.Percentage).ToArray();
        if (entries.Length == 0) return "<size=80%><color=#FFFFFF><u>" + ModTranslation.GetString("SHR.Commands.NoneEnabled") + "</u></color></size>";
        var result = new StringBuilder("<size=80%><color=#FFFFFF><u>");
        result.AppendLine(ModTranslation.GetString("SHR.Commands.LegacyEnabledRoles")).AppendLine();
        foreach (var team in entries.GroupBy(entry => entry.Option.AssignTeam))
        {
            string name = TeamName(team.Key);
            int maximum = team.Key == AssignedTeamType.Impostor ? AssignRoles.MaxImpostors
                : team.Key == AssignedTeamType.Crewmate ? AssignRoles.MaxCrews : AssignRoles.MaxNeutrals;
            result.AppendLine(ModTranslation.GetString("SHR.Commands.TeamRoles", name)
                + ModTranslation.GetString("SHR.Commands.MaximumRoles", maximum));
            result.AppendLine(FormatEnabledRoleRows(team.Select(entry => ModTranslation.GetString("SHR.Commands.RoleEntry",
                ModTranslation.GetString(entry.Option.RoleId.ToString()), entry.Option.NumberOfCrews, entry.Option.Percentage))));
            result.AppendLine("　");
        }
        return result.ToString().TrimEnd() + "</u></color></size>";
    }

    private static void RoleInfo(PlayerControl source, string name)
    {
        string title = CommanderTitle;
        if (string.IsNullOrWhiteSpace(name))
        {
            Reply(source, title, ModTranslation.GetString("SHR.Commands.RoleInfoUsage"));
            return;
        }
        bool hackerMadmate = ((ExPlayerControl)source)?.GetAbility<SHRHackerMadmateAbility>() != null;
        var matches = CustomRoleManager.AllRoles.Where(role => (SHRRoleTypes.HasImplementedSupport(role.Role)
                || hackerMadmate && role.Role == RoleId.Madmate)
            && !RoleReleaseLock.IsLocked(role.Role)
            && SHRGuesserCommands.MatchesRole(name, role.Role, ModTranslation.GetString(role.Role.ToString()))).ToArray();
        if (matches.Length != 1)
        {
            Reply(source, title, ModTranslation.GetString("SHR.Commands.RoleNotFound"));
            return;
        }
        var role = matches[0];
        SendRoleInfo(source, role);
    }

    private static void SendRoleInfo(PlayerControl source, IRoleBase role)
    {
        string description = RoleDetailMenu.GetDescriptionKey(role.RoleName, true,
            key => ModTranslation.TryGetString(key, out var value) && !string.IsNullOrWhiteSpace(value));
        if (AmongUsClient.Instance.GetClientFromCharacter(source)?.PlatformData?.Platform == Platforms.Switch
            && ModTranslation.TryGetString(description + ".Switch", out var switchDescription)
            && !string.IsNullOrWhiteSpace(switchDescription)) description += ".Switch";
        var lines = new List<string>();
        var assignment = RoleOptionManager.RoleOptions.FirstOrDefault(option => option.RoleId == role.Role);
        if (assignment != null)
        {
            lines.Add($"  {ModTranslation.GetString("NumberOfCrews")}:{assignment.NumberOfCrews}");
            lines.Add($"  {ModTranslation.GetString("AssignPer")}:{assignment.Percentage}%");
        }
        foreach (var option in role.Options.Where(option => option.ShouldDisplay()))
        {
            int depth = 1;
            for (var parent = option.ParentOption; parent != null && role.Options.Contains(parent); parent = parent.ParentOption) depth++;
            lines.Add($"{new string(' ', depth * 2)}{ModTranslation.GetString(option.Name)}:{option.GetCurrentSelectionString()}");
        }
        lines.Add(ShrControlText(source, role));
        string intro = ModTranslation.TryGetString($"{role.RoleName}Intro1", out var quote)
            ? ModHelpers.Cs(role.RoleColor, quote) : "";
        Reply(source, FormatRoleTitle(ModHelpers.Cs(role.RoleColor, ModTranslation.GetString(role.RoleName))),
            FormatRoleInfo(ModTranslation.GetString("SHR.Commands.Team", TeamName(role.AssignedTeam)), intro,
                ModTranslation.GetString(description), ModTranslation.GetString("SHR.Commands.SettingsTitle"),
                string.Join("\n", lines), role.RoleName));
    }

    // /ri・/m に出す「SHR での操作」。自分の役職なら実際の操作、それ以外は開始時のバニラ役職から分かる操作
    private static string ShrControlText(PlayerControl source, IRoleBase role)
    {
        var parts = new List<string>();
        ExPlayerControl ex = source;
        if (ex?.Role == role.Role)
        {
            SuperNewRoles.Roles.Ability.SHRAbilityTrigger triggers = 0;
            foreach (var ability in ex.GetAbilities<SuperNewRoles.Roles.Ability.SHRAbilityTriggerAbility>()) triggers |= ability.Triggers;
            if (triggers.HasFlag(SuperNewRoles.Roles.Ability.SHRAbilityTrigger.Pet)) parts.Add("ペットを撫でる");
            if (triggers.HasFlag(SuperNewRoles.Roles.Ability.SHRAbilityTrigger.Phantom)) parts.Add("消える");
            if (triggers.HasFlag(SuperNewRoles.Roles.Ability.SHRAbilityTrigger.Shapeshift)) parts.Add("変身先を選ぶ");
            if (triggers.HasFlag(SuperNewRoles.Roles.Ability.SHRAbilityTrigger.ShapeshiftSelf)) parts.Add("自分に変身");
        }
        string start = SHRRoleTypes.GetInitialRole(role.Role) switch
        {
            AmongUs.GameOptions.RoleTypes.Engineer => "エンジニア（ベントが使える）",
            AmongUs.GameOptions.RoleTypes.Shapeshifter => "シェイプシフター（変身ボタン）",
            AmongUs.GameOptions.RoleTypes.Phantom => "ファントム（消えるボタン）",
            AmongUs.GameOptions.RoleTypes.Impostor => "インポスター（キルボタン）",
            AmongUs.GameOptions.RoleTypes.Scientist => "科学者（バイタル）",
            _ => role.AssignedTeam == AssignedTeamType.Impostor ? "インポスター" : "クルーメイト",
        };
        return "  SHRでの見え方: " + start + (parts.Count > 0 ? "\n  能力の操作: " + string.Join(" / ", parts) : "");
    }

    private static string TeamName(AssignedTeamType team)
        => ModTranslation.GetString(team.ToString()).Replace("陣営", "").Replace("阵营", "").Replace("陣營", "");

    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.StartMeeting))]
    public static class CancelRepliesOnMeetingPatch
    {
        public static void Prefix() => CancelPendingReplies();
    }
}
