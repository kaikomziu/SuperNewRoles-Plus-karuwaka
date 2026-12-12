using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SuperNewRoles.Modules;

namespace SuperNewRoles.Mode;

/// <summary>
/// /edit コマンド：SHRSettings の設定ファイルをチャットから編集する（ホスト・モデレーター限定）。
/// 本文の行（空行と # のコメント行以外）に 1 から番号を振って扱う。
/// </summary>
internal static class SHRFileEditor
{
    // 編集できるファイル（名前, ファイル, 別名）
    private static readonly (string Name, string File, string[] Aliases)[] Targets =
    {
        ("rules", SHRUserFiles.RulesFile, new[] { "rule", "ルール" }),
        ("welcome", SHRUserFiles.WelcomeFile, new[] { "wlc", "ようこそ", "歓迎" }),
        ("ngwords", SHRRoomTools.NgFile, new[] { "ng", "ngword", "NG", "NGワード", "ngワード" }),
        ("omikuji", SHRUserFiles.OmikujiFile, new[] { "おみくじ" }),
        ("8ball", SHRUserFiles.EightBallFile, new[] { "8", "占い" }),
        ("quiz", SHRUserFiles.QuizFile, new[] { "クイズ" }),
        ("yougo", SHRUserFiles.GlossaryFile, new[] { "glossary", "用語" }),
    };

    private const int MaxListLines = 30;

    private static string Usage()
        => "使い方（ホスト・モデレーター用）\n"
            + "/edit ファイル … 中身を番号付きで表示\n"
            + "/edit ファイル add 文章 … 末尾に1行追加\n"
            + "/edit ファイル del 番号 … その行を削除\n"
            + "/edit ファイル set 番号 文章 … その行を置き換え\n"
            + "/edit ファイル clear … 本文を全部消す（# の行は残る）\n"
            + "ファイル: " + string.Join(" / ", Targets.Select(t => t.Name + "(" + string.Join(",", t.Aliases.Take(2)) + ")"));

    private static (string Name, string File)? Find(string word)
    {
        string w = word.Normalize(NormalizationForm.FormKC).ToLowerInvariant().Replace(".txt", "");
        foreach (var t in Targets)
            if (t.Name == w || t.Aliases.Any(a => a.Normalize(NormalizationForm.FormKC).ToLowerInvariant() == w))
                return (t.Name, t.File);
        return null;
    }

    private static bool IsBody(string line) => line.Trim().Length > 0 && !line.TrimStart().StartsWith('#');

    private static string[] SplitWords(string text, int count)
    {
        // 先頭から count-1 語を切り出し、残りを最後の要素にする
        var result = new List<string>();
        string rest = text.Trim();
        while (result.Count < count - 1 && rest.Length > 0)
        {
            int sp = rest.IndexOfAny(new[] { ' ', '\t', '　' });
            if (sp < 0) { result.Add(rest); rest = ""; break; }
            result.Add(rest[..sp]);
            rest = rest[(sp + 1)..].Trim();
        }
        if (rest.Length > 0) result.Add(rest);
        return result.ToArray();
    }

    internal static string Handle(PlayerControl source, string argument)
    {
        if (string.IsNullOrWhiteSpace(argument)) return Usage();
        var words = SplitWords(argument, 4);
        var target = Find(words[0]);
        if (target == null) return $"「{words[0]}」は編集できません。\n" + Usage();
        var (name, file) = target.Value;
        string op = words.Length > 1 ? words[1].Normalize(NormalizationForm.FormKC).ToLowerInvariant() : "";
        try
        {
            SHRUserFiles.EnsureDefaults();
            string path = SHRUserFiles.PathOf(file);
            var raw = File.Exists(path) ? File.ReadAllLines(path, Encoding.UTF8).ToList() : new List<string>();
            var body = Enumerable.Range(0, raw.Count).Where(i => IsBody(raw[i])).ToList(); // 本文行の位置
            string who = source?.Data?.PlayerName ?? "?";

            if (op is "" or "list" or "show")
                return List(name, raw, body);

            int ParseNo(string s) => int.TryParse(s, out int n) && n >= 1 && n <= body.Count ? n : -1;
            string text;
            switch (op)
            {
                case "add":
                    text = words.Length > 2 ? string.Join(" ", words.Skip(2)).Trim() : "";
                    if (text.Length == 0) return $"使い方: /edit {name} add 文章";
                    raw.Add(text);
                    Save(path, raw);
                    Logger.Info($"[SHR /edit] {who} が {file} に追加: {text}");
                    return $"{name} の {body.Count + 1} 行目に追加しました:\n{body.Count + 1}. {text}";
                case "del" or "delete" or "rm" or "remove":
                {
                    int no = words.Length > 2 ? ParseNo(SplitWords(words[2], 1)[0]) : -1;
                    if (no < 0) return $"使い方: /edit {name} del 番号（1〜{body.Count}）";
                    string old = raw[body[no - 1]];
                    raw.RemoveAt(body[no - 1]);
                    Save(path, raw);
                    Logger.Info($"[SHR /edit] {who} が {file} の {no} 行目を削除: {old}");
                    return $"{name} の {no} 行目を削除しました:\n<s>{old}</s>";
                }
                case "set" or "edit" or "replace":
                {
                    int no = words.Length > 2 ? ParseNo(words[2]) : -1;
                    text = words.Length > 3 ? words[3].Trim() : "";
                    if (no < 0 || text.Length == 0) return $"使い方: /edit {name} set 番号 文章（番号は 1〜{body.Count}）";
                    string old = raw[body[no - 1]];
                    raw[body[no - 1]] = text;
                    Save(path, raw);
                    Logger.Info($"[SHR /edit] {who} が {file} の {no} 行目を変更: {old} → {text}");
                    return $"{name} の {no} 行目を置き換えました:\n{no}. {text}";
                }
                case "clear":
                {
                    int count = body.Count;
                    raw = raw.Where(l => !IsBody(l)).ToList();
                    Save(path, raw);
                    Logger.Info($"[SHR /edit] {who} が {file} の本文 {count} 行を全部消去");
                    return $"{name} の本文 {count} 行を消しました（# の行は残しています）。";
                }
                default:
                    return $"「{words[1]}」は分かりません。\n" + Usage();
            }
        }
        catch (Exception error)
        {
            Logger.Error($"SHR /edit failed ({file}): {error}");
            return $"{name} の編集に失敗しました。";
        }
    }

    private static string List(string name, List<string> raw, List<int> body)
    {
        if (body.Count == 0) return $"{name} は空です。/edit {name} add 文章 で追加できます。";
        var sb = new StringBuilder($"{name}（{body.Count} 行）\n");
        // 書式の説明として先頭のコメントを1行だけ見せる（quiz / yougo 用）
        string hint = raw.FirstOrDefault(l => l.TrimStart().StartsWith('#'));
        if (hint != null) sb.Append("<size=80%>").Append(hint.Trim()).Append("</size>\n");
        int start = Math.Max(0, body.Count - MaxListLines);
        if (start > 0) sb.Append($"（最初の {start} 行は省略）\n");
        for (int i = start; i < body.Count; i++) sb.Append(i + 1).Append(". ").Append(raw[body[i]]).Append('\n');
        return sb.ToString().TrimEnd();
    }

    // 元のファイルの改行コードを保って UTF-8(BOMなし) で書く
    private static void Save(string path, List<string> lines)
    {
        string newline = "\r\n";
        if (File.Exists(path))
        {
            string old = File.ReadAllText(path, Encoding.UTF8);
            if (old.Contains('\n') && !old.Contains("\r\n")) newline = "\n";
        }
        File.WriteAllText(path, string.Join(newline, lines) + (lines.Count > 0 ? newline : ""), new UTF8Encoding(false));
    }
}
