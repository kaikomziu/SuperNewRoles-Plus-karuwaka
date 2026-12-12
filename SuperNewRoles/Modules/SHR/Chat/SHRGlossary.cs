using System.Collections.Generic;
using System;
using System.Linq;
using System.Text;

namespace SuperNewRoles.Mode;

/// <summary>
/// /yougo コマンドで出す用語解説。MOD 未導入の人でも分かるように短く書く。
/// </summary>
internal static class SHRGlossary
{
    internal sealed record Term(string Name, string[] Aliases, string Text);

    internal static readonly Term[] DefaultTerms =
    {
        new("はじめて", new[] { "初めて", "初心者", "はじめに", "start" },
            "SHR部屋へようこそ！開始時の画面には「インポスター」「クルーメイト」と出ますが、本当の役職は試合が始まってから名前欄に表示されます。"
            + "能力はペットを撫でる・消える・変身などのボタンで使います（名前欄に操作方法が出ます）。分からない言葉は /yougo 用語 で調べられます。"),
        new("開始時の役職表示", new[] { "イントロ", "最初の役職", "intro" },
            "SHRでは開始時に出る役職はバニラの仮のもの。インポスターと出ても本当の役職とは限らないので、始まってから名前欄を確認してね。"),
        new("SHR", new[] { "superhostroles", "スーパーホストロールズ" },
            "SuperHostRoles の略。ホストだけがMODを入れていれば、MODなしの人も役職つきで遊べるモード。"),
        new("SNR", new[] { "supernewroles", "スーパーニューロールズ" },
            "SuperNewRoles の略。この部屋で使っている役職MOD。SHRはその中のモードの1つ。"),
        new("ホスト", new[] { "host", "部屋主" },
            "部屋を立てた人。SHRではホストのMODが役職の判定や能力の処理をすべて行う。"),
        new("未導入", new[] { "バニラ", "vanilla", "MODなし" },
            "MODを入れていない人。SHRでは役職名や能力の状態が名前欄に表示される。"),
        new("導入者", new[] { "MODあり" },
            "MODを入れている人。MODの画面やボタンでそのまま能力を使える。"),
        new("ペット操作", new[] { "ペット", "pet" },
            "ペットを撫でる操作。SHRでは多くの役職の能力ボタンの代わりになる。"),
        new("ファントム操作", new[] { "ファントム", "phantom", "消える" },
            "ファントムの「消える」ボタン。SHRでは能力の発動に使う役職がある。実際には消えない。"),
        new("シェイプシフト操作", new[] { "シェイプシフト", "変身", "shapeshift" },
            "変身ボタン。相手を選ぶ能力に使う。能力として使ったときは実際には変身しない。"),
        new("クールダウン", new[] { "クール", "CT", "cooldown" },
            "能力をもう一度使えるまでの待ち時間。SHRでは名前欄に [能力 12s] のように出る。"),
        new("役職ナビ", new[] { "ナビ" },
            "試合開始時と会議明けに、名前欄へ能力の操作方法を数秒だけ出す表示。"),
        new("インポスター", new[] { "インポ", "impostor" },
            "クルーを倒すのが目的の陣営。キルやサボタージュができる。"),
        new("クルー", new[] { "クルーメイト", "crew", "crewmate" },
            "タスクを終わらせるか、インポスターを全員追放すれば勝ちの陣営。"),
        new("狂人", new[] { "マッド", "マッドメイト", "madmate" },
            "インポスターの味方をするクルー。インポスターが勝つと一緒に勝つ。キルはできないことが多い。"),
        new("第三陣営", new[] { "ニュートラル", "neutral" },
            "クルーでもインポスターでもない陣営。それぞれ独自の勝利条件を持つ。"),
        new("幽霊役職", new[] { "ゴースト", "ghost" },
            "死んだあとに付く役職。幽霊になってから使える能力を持つ。"),
        new("モディファイア", new[] { "属性", "modifier" },
            "役職とは別に付く追加の性質。恋人やゲッサーなど。"),
        new("ゲッサー", new[] { "guesser", "/bt" },
            "会議中に相手の役職を当てて撃てる。/bt 色 役職名 で撃つ。外すと自分が死ぬ。"),
        new("キルフラッシュ", new[] { "kf", "/kf" },
            "誰かがキルされたときに画面が光る演出。/kf で確認できる。"),
        new("サボタージュ", new[] { "サボ", "sabotage" },
            "インポスターが起こす妨害。停電・通信妨害・リアクターなど。"),
        new("ベント", new[] { "vent", "通気口" },
            "床の穴。インポスターや一部の役職が出入りして移動できる。"),
        new("猿凸", new[] { "さるとつ", "お猿さん", "猿" },
            "シェリフなどのキルできるクルーが、推理せずに適当にキルして自爆してしまうこと。やった人は「お猿さん」と呼ばれる。"),
        new("なしなし10", new[] { "なしなし", "なしなし１０" },
            "部屋ルールの略。「ペアなし」「タスク白出しなし」「機械類は1ターン10秒まで」の3つ。"),
        new("ペアなし", new[] { "ペア" },
            "2人で一緒に行動して、お互いの潔白を証明し合うのを禁止するルール。"),
        new("タスク白出し", new[] { "白出し", "タスク白" },
            "「○○さんがタスクしてるのを見た」と言ってクルーだと証明すること。なしなしの部屋では禁止。"),
        new("機械類", new[] { "カメラ", "アドミン", "バイタル", "機械" },
            "カメラ・アドミン（部屋ごとの人数）・バイタルなど情報が分かる設備。部屋によって使える時間に制限がある。"),
        new("白", new[] { "黒", "白黒", "グレー" },
            "白はクルー確定っぽい人、黒はインポスター確定っぽい人、グレーはどちらとも言えない人。"),
    };

    private static string Normalize(string value)
        => value.Normalize(NormalizationForm.FormKC).Trim().ToLowerInvariant();

    /// <summary>引数なしなら一覧、ありなら一致した用語の説明を返す。</summary>
    // yougo.txt から読む（読めなければ初期の用語）
    private static Term[] Terms
    {
        get
        {
            var list = new List<Term>();
            foreach (string line in SHRUserFiles.Lines(SHRUserFiles.GlossaryFile))
            {
                var p = line.Split('|');
                if (p.Length < 3) continue;
                list.Add(new Term(p[0].Trim(), p[1].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(a => a.Trim()).ToArray(),
                    string.Join("|", p.Skip(2)).Replace("\\n", "\n")));
            }
            return list.Count > 0 ? list.ToArray() : DefaultTerms;
        }
    }

    internal static string Lookup(string argument)
    {
        if (string.IsNullOrWhiteSpace(argument))
        {
            return "用語解説\n/yougo 用語 で説明を表示します。\n\n"
                + string.Join("　", Terms.Select(term => term.Name));
        }
        string key = Normalize(argument);
        var term = Terms.FirstOrDefault(t => Normalize(t.Name) == key || t.Aliases.Any(a => Normalize(a) == key))
            ?? Terms.FirstOrDefault(t => Normalize(t.Name).Contains(key) || t.Aliases.Any(a => Normalize(a).Contains(key)));
        if (term == null)
            return "「" + argument + "」は見つかりませんでした。/yougo で一覧を表示できます。";
        string aliases = term.Aliases.Length == 0 ? "" : "\n<size=70%>（" + string.Join("・", term.Aliases) + "）</size>";
        return "<b>" + term.Name + "</b>" + aliases + "\n" + term.Text;
    }
}
