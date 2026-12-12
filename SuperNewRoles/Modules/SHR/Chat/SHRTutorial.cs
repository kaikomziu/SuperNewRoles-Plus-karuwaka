using System.Text;

namespace SuperNewRoles.Mode;

/// <summary>/tutorial のチュートリアル。/kinamo（/近アモ）は近アモのチュートリアルを直接出す。</summary>
internal static class SHRTutorial
{
    private const string Kinamo =
        "<b>近アモ（近距離ボイスチャット）チュートリアル</b>\n"
        + "<size=80%>"
        + "<b><color=#1e64c8>1. 近アモってなに？</color></b>\n"
        + "近くにいる人の声だけが聞こえるボイスチャットで遊ぶ Among Us です。離れると声が小さくなり、聞こえなくなります。\n\n"
        + "<b><color=#1e64c8>2. 用意するもの</color></b>\n"
        + "・近距離ボイスチャットのツール（PCなら BetterCrewLink など。部屋で指定されたものを使う）\n"
        + "・マイク。部屋の Discord などに入るよう言われたら従う\n"
        + "・ツールの設定で、部屋（ロビー）につながっているか確認\n\n"
        + "<b><color=#1e64c8>3. 聞こえ方</color></b>\n"
        + "・タスク中：近くの人とだけ話せる\n"
        + "・会議中：全員と話せる\n"
        + "・死んだら：幽霊どうしだけで話せる（生きている人には聞こえない）\n"
        + "・壁の向こうやカメラ越しは、ツールの設定で聞こえ方が変わる\n\n"
        + "<b><color=#2e8b57>4. マナー</color></b>\n"
        + "・死んだら生きている人に情報を伝えない（幽霊の声は聞こえない設定でも、別の通話で話さない）\n"
        + "・キルされたときに叫んで知らせない\n"
        + "・タスク中の会話は短く。大事なことは会議で\n"
        + "・マイクの雑音や大声に気をつける。話さないときはミュートでもOK\n\n"
        + "<b><color=#d2691e>5. 近アモならではの遊び方</color></b>\n"
        + "・近くの人と「一緒に行こう」と声をかけてペアを作れる\n"
        + "・インポスターは声で味方のふりをしたり、相手を誘い出したりできる\n"
        + "・聞こえた声や会話も推理の材料になる\n\n"
        + "わからない言葉は /yougo で調べられます。"
        + "</size>";

    private const string Menu =
        "<b>チュートリアル</b>\n<size=80%>"
        + "/tutorial 近アモ (/kinamo): 近アモ（近距離ボイスチャット）の遊び方\n"
        + "/tutorial はじめて: はじめての人向け（/yougo はじめて と同じ）\n"
        + "</size>";

    internal static string Get(string text, string argument)
    {
        string command = text.TrimStart().Split(' ', '\u3000')[0].ToLowerInvariant();
        string topic = (argument ?? "").Trim().Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        if (command is "/kinamo" or "/近アモ" || topic is "近アモ" or "きんあも" or "kinamo" or "近距離" or "vc")
            return Kinamo;
        if (topic is "はじめて" or "初めて" or "beginner")
            return SHRGlossary.Lookup("はじめて");
        return Menu;
    }
}
