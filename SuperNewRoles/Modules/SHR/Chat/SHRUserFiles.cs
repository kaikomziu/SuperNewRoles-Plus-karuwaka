using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SuperNewRoles.Modules;

namespace SuperNewRoles.Mode;

/// <summary>
/// ゲームフォルダ内の SHRSettings フォルダにある、ホストが自由に書き換えられるファイル。
/// ファイルは保存したらすぐ反映される（読むたびに更新日時を見て読み直す）。
/// 無いファイルは起動時に初期内容で作る。
/// </summary>
internal static class SHRUserFiles
{
    // PC はゲームのフォルダ直下。Android（StarLight）はゲームのフォルダに書けないことがあるので、
    // SNR の保存データ（SuperNewRolesNext）と同じ場所に置く
    internal static string Directory => ModHelpers.IsAndroid()
        ? Path.Combine(SuperNewRolesPlugin.BaseDirectory, "SHRSettings")
        : Path.Combine(BepInEx.Paths.GameRootPath, "SHRSettings");

    internal const string RulesFile = "rules.txt";
    internal const string WelcomeFile = "welcome.txt";
    internal const string QuizFile = "quiz.txt";
    internal const string GlossaryFile = "yougo.txt";
    internal const string OmikujiFile = "omikuji.txt";
    internal const string EightBallFile = "8ball.txt";
    internal const string SettingsFile = "settings.txt";

    private static readonly Dictionary<string, (DateTime Time, string[] Lines)> cache = new();
    private static bool ensured;

    internal static string PathOf(string name) => Path.Combine(Directory, name);

    /// <summary>コメント(#)と空行を除いた行。ファイルが無ければ初期内容で作ってから読む。</summary>
    internal static string[] Lines(string name)
    {
        try
        {
            EnsureDefaults();
            string path = PathOf(name);
            if (!File.Exists(path)) return Array.Empty<string>();
            DateTime time = File.GetLastWriteTimeUtc(path);
            if (cache.TryGetValue(name, out var cached) && cached.Time == time) return cached.Lines;
            var lines = File.ReadAllLines(path, Encoding.UTF8)
                .Select(line => line.TrimEnd())
                .Where(line => line.Length > 0 && !line.TrimStart().StartsWith('#'))
                .ToArray();
            cache[name] = (time, lines);
            return lines;
        }
        catch (Exception error)
        {
            Logger.Error($"SHRSettings read failed ({name}): {error}");
            return Array.Empty<string>();
        }
    }

    /// <summary>ファイル全体を1つの文章として（\n は改行）。</summary>
    internal static string Text(string name) => string.Join("\n", Lines(name)).Replace("\\n", "\n").Trim();

    // ---- settings.txt（キー=値）----
    private static Dictionary<string, string> Settings()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in Lines(SettingsFile))
        {
            int equal = line.IndexOf('=');
            if (equal <= 0) continue;
            result[line[..equal].Trim()] = line[(equal + 1)..].Trim();
        }
        return result;
    }

    internal static float GetFloat(string key, float fallback, float min, float max)
        => SHRModeOptions.TryGet(key, out object option) ? Math.Clamp(Convert.ToSingle(option), min, max)
        : Settings().TryGetValue(key, out string value)
            && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float result)
            && float.IsFinite(result) ? Math.Clamp(result, min, max) : fallback;

    internal static bool GetBool(string key, bool fallback)
    {
        // ゲーム内の設定（モード設定 > SuperHostRoles）にある項目はそちらを使う
        if (SHRModeOptions.TryGet(key, out object option)) return (bool)option;
        if (!Settings().TryGetValue(key, out string value)) return fallback;
        return value.ToLowerInvariant() switch
        {
            "true" or "on" or "1" or "yes" or "オン" or "はい" => true,
            "false" or "off" or "0" or "no" or "オフ" or "いいえ" => false,
            _ => fallback,
        };
    }

    // ---- 初期内容 ----
    internal static void EnsureDefaults()
    {
        if (ensured) return;
        ensured = true;
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            // 以前の場所(SuperNewRolesNext\rules.txt)にルールがあれば引き継ぐ
            string oldRules = Path.Combine(SuperNewRolesPlugin.BaseDirectory, "rules.txt");
            if (!File.Exists(PathOf(RulesFile)) && File.Exists(oldRules)) File.Copy(oldRules, PathOf(RulesFile));

            Write("README.txt", """
                SHRSettings フォルダ（かるわか版 SuperNewRolesPlus）
                自分がホストで SuperHostRoles モードの部屋を立てたときに使われます。
                保存するとすぐ反映されます（ゲームの再起動はいりません）。
                # で始まる行はメモ（無視されます）。消したファイルは次の起動で初期内容に戻ります。

                rules.txt    … /rules と参加時に送る部屋のルール
                welcome.txt  … 参加時のようこそメッセージの最後に足す文
                quiz.txt     … /quiz の問題。「問題|答え|別の答え|…」を1行に1問
                yougo.txt    … /yougo の用語。「用語|別名,別名|説明」を1行に1つ
                omikuji.txt  … /omikuji の結果。1行に1つ
                8ball.txt    … /8ball の答え。1行に1つ
                settings.txt … 数値やオン・オフの設定
                moderators.txt … モデレーターのフレンドコード（/start などをホストの代わりに使える）
                ban.txt … BAN したフレンドコード（入ってきたら自動でキック）
                ngwords.txt … NGワード（言った人に警告、何回も言うとキック）
                memo.txt … /memo で書いたメモ
                """);
            Write(RulesFile, "この部屋のルール\n・なしなし10\n・暴言禁止\n");
            Write(WelcomeFile, "# 参加時のようこそメッセージの最後に足す文（空なら何も足さない）\nはじめての人は /yougo はじめて で遊び方を確認できます。\n");
            Write(QuizFile, "# 問題|答え|別の答え|…\n" + string.Join("\n", SHRExtras.DefaultQuizzes.Select(q => q.Question + "|" + string.Join("|", q.Answers))) + "\n");
            Write(GlossaryFile, "# 用語|別名,別名|説明\n" + string.Join("\n", SHRGlossary.DefaultTerms.Select(t => t.Name + "|" + string.Join(",", t.Aliases) + "|" + t.Text.Replace("\n", "\\n"))) + "\n");
            Write(SHRModerators.FileName, "# モデレーターのフレンドコードを1行に1つ（ゲーム内で /mod add 色 でも追加できます）\n# 例: abcdef#1234\n");
            Write(OmikujiFile, "大吉\n中吉\n小吉\n吉\n末吉\n凶\n大凶\nインポスター吉\n");
            Write(EightBallFile, string.Join("\n", ModTranslation.GetString("SHR.Fun.EightBallAnswers").Split('|')) + "\n");
            Write(SettingsFile, """
                # 数値やオン・オフ（on / off）の設定
                # AFKとして知らせるまでの秒数（10〜600）
                AfkSeconds=60
                # AFK検出を使うか
                AfkEnabled=on
                # ホストからのチャット送信の速さ（1秒あたりの通数、2〜15）。15人部屋で切断されるなら下げる
                ChatSendsPerSecond=6
                # ホストの入力欄の文字数上限（100〜1000）
                HostCharacterLimit=500
                # /c で使える文字サイズの上限（%、100〜500）
                DecoMaxSizePercent=300
                # 参加時にルールを送るか
                SendRulesOnJoin=on
                # 試合開始時に陣営の人数を知らせるか
                AnnounceTeamCounts=on
                # 試合後に成績を出すか
                GameSummary=on
                # この人数がそろったら自動で開始（0 でオフ、2〜15）
                AutoStartPlayers=0
                # 自動開始までの秒数（5〜120）
                AutoStartSeconds=15
                # NGワードを何回言ったらキックするか（1〜20）
                NgWordKickCount=3
                # GM（ホストは配役されず、開始時から幽霊で観戦する）。ロビーで /gm でも切り替えられる
                HostIsGM=off
                # 未導入の人の名前欄に役職ナビ・クールダウン・会議中の陣営人数を出すか
                AbilityGuide=on
                # /quiz と /vote の制限時間（秒、10〜600）
                QuizSeconds=60
                VoteSeconds=60
                """);
        }
        catch (Exception error)
        {
            Logger.Error($"SHRSettings create failed: {error}");
        }

        static void Write(string name, string content)
        {
            string path = PathOf(name);
            if (!File.Exists(path)) File.WriteAllText(path, content.Replace("\r\n", "\n"), new UTF8Encoding(false));
        }
    }
}
