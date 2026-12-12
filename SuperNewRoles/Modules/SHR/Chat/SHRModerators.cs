using System;
using System.IO;
using System.Linq;
using System.Text;
using SuperNewRoles.Modules;

namespace SuperNewRoles.Mode;

/// <summary>
/// モデレーター。SHRSettings\moderators.txt にフレンドコードを1行に1つ書く。
/// モデレーターは /start /cancel /kick /say /vote や、他人の /rename をホストの代わりに使える。
/// </summary>
internal static class SHRModerators
{
    internal const string FileName = "moderators.txt";

    // 行の最初の語がフレンドコード（フレンドコード自体に # が入るので、# ではなく空白で区切る）
    private static string CodeOf(string line)
    {
        string t = line.Trim();
        if (t.StartsWith('#')) return "";
        int space = t.IndexOfAny(new[] { ' ', '\t', '\u3000' });
        return space < 0 ? t : t[..space];
    }

    internal static bool IsModerator(PlayerControl player)
    {
        if (player == null || player.Data == null) return false;
        if (player.AmOwner) return true;
        string code = player.Data.FriendCode;
        if (string.IsNullOrEmpty(code)) return false;
        return SHRUserFiles.Lines(FileName).Any(line => CodeOf(line).Equals(code, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>番号つきの参加者一覧（/players・/mod で同じ番号を使う）</summary>
    internal static PlayerControl[] Numbered() => PlayerControl.AllPlayerControls.ToArray()
        .Where(p => p?.Data != null && !p.Data.Disconnected && !p.notRealPlayer)
        .OrderBy(p => p.PlayerId).ToArray();

    /// <summary>番号・色名・名前（一部でも可）で人を探す</summary>
    internal static PlayerControl FindByColorOrName(string key)
    {
        key = key.Trim();
        if (key.Length == 0) return null;
        var players = Numbered();
        if (int.TryParse(key, out int number) && number >= 1 && number <= players.Length) return players[number - 1];
        return players.FirstOrDefault(p => Palette.GetColorName(p.Data.DefaultOutfit.ColorId).Equals(key, StringComparison.OrdinalIgnoreCase))
            ?? players.FirstOrDefault(p => p.Data.PlayerName.Equals(key, StringComparison.OrdinalIgnoreCase))
            ?? players.FirstOrDefault(p => p.Data.PlayerName.Contains(key, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>番号つきの一覧（★=モデレーター）</summary>
    internal static string NumberedList(bool showMod)
    {
        var players = Numbered();
        var text = new StringBuilder($"<size=80%>参加者 {players.Length}人\n");
        for (int i = 0; i < players.Length; i++)
        {
            var p = players[i];
            string mark = p.AmOwner ? "<color=#b8860b>ホスト</color>" : showMod && IsModerator(p) ? "<color=#2e8b57>★モデレーター</color>"
                : SHRPlayerOptions.IsVanillaGuest(p) ? "MODなし" : "MODあり";
            text.Append($"<b>{i + 1}.</b> {p.Data.PlayerName} <size=70%>[{Palette.GetColorName(p.Data.DefaultOutfit.ColorId)}・{mark}]</size>\n");
        }
        return text.ToString().TrimEnd() + "</size>";
    }

    /// <summary>
    /// /mod … 番号つき一覧と使い方 ／ /mod 番号 … その人を追加・解除（切り替え）
    /// /mod add 1 3 5 ・ /mod remove 2 ・ /mod clear（追加・削除はホストだけ）
    /// </summary>
    internal static string Handle(PlayerControl source, string argument)
    {
        var args = argument.Split(new[] { ' ', '\u3000', ',', '、' }, StringSplitOptions.RemoveEmptyEntries);
        const string usage = "<size=70%>/mod 番号 で追加・解除の切り替え（例: /mod 3）\n/mod add 1 3 5 でまとめて追加 ・ /mod remove 番号 ・ /mod clear で全員解除\n番号の代わりに色名や名前の一部でもOK</size>";
        if (args.Length == 0 || args[0].ToLowerInvariant() is "list" or "ls")
            return NumberedList(true) + "\n" + (source.AmOwner ? usage : "");
        if (!source.AmOwner) return "モデレーターの追加・削除はホストだけができます。";

        string sub = args[0].ToLowerInvariant();
        string mode = sub switch { "add" or "追加" => "add", "remove" or "rm" or "del" or "削除" or "解除" => "remove", "clear" => "clear", _ => "toggle" };
        string path = SHRUserFiles.PathOf(FileName);
        SHRUserFiles.EnsureDefaults();
        var lines = File.Exists(path) ? File.ReadAllLines(path, Encoding.UTF8).ToList() : new();
        if (mode == "clear")
        {
            lines.RemoveAll(line => CodeOf(line).Length > 0);
            File.WriteAllLines(path, lines, new UTF8Encoding(false));
            return "モデレーターを全員解除しました。";
        }
        var keys = mode == "toggle" ? args : args.Skip(1).ToArray();
        if (keys.Length == 0) return usage;
        var result = new StringBuilder();
        foreach (string key in keys)
        {
            var target = FindByColorOrName(key);
            if (target == null) { result.Append($"「{key}」が見つかりません\n"); continue; }
            if (target.AmOwner) { result.Append("ホストは最初から全部使えます\n"); continue; }
            string code = target.Data.FriendCode;
            if (string.IsNullOrEmpty(code)) { result.Append($"{target.Data.PlayerName} のフレンドコードが分かりません\n"); continue; }
            bool was = lines.Any(line => CodeOf(line).Equals(code, StringComparison.OrdinalIgnoreCase));
            bool add = mode == "add" || (mode == "toggle" && !was);
            lines.RemoveAll(line => CodeOf(line).Equals(code, StringComparison.OrdinalIgnoreCase));
            if (add) lines.Add($"{code} # {target.Data.PlayerName}");
            result.Append(add ? $"★ {target.Data.PlayerName} をモデレーターにしました\n" : $"{target.Data.PlayerName} をモデレーターから外しました\n");
        }
        File.WriteAllLines(path, lines, new UTF8Encoding(false));
        return result.ToString().TrimEnd();
    }
}
