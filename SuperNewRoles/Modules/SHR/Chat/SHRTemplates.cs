using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AmongUs.GameOptions;
using SuperNewRoles.Modules;

namespace SuperNewRoles.Mode;

internal static class SHRTemplates
{
    internal static string FilePath => Path.Combine(SuperNewRolesPlugin.BaseDirectory, "template.txt");

    internal static void EnsureFile()
    {
        Directory.CreateDirectory(SuperNewRolesPlugin.BaseDirectory);
        if (!File.Exists(FilePath))
            File.WriteAllText(FilePath, "test:これは定型文です。\\n改行も可能です。\n", new UTF8Encoding(false));
    }

    internal static List<(string Tag, string Text)> Parse(IEnumerable<string> lines)
    {
        var entries = new List<(string Tag, string Text)>();
        foreach (string line in lines)
        {
            int colon = line.IndexOf(':');
            if (colon <= 0 || colon == line.Length - 1) continue;
            entries.Add((line[..colon], line[(colon + 1)..].Replace("\\n", "\n")));
        }
        return entries;
    }

    internal static string Expand(string text, Func<string, string> resolve)
        => Regex.Replace(text, @"\{\{([^{}]+)\}\}", match => resolve(match.Groups[1].Value) ?? match.Value);

    internal static string[] Read(string tag, out string[] tags)
    {
        EnsureFile();
        var entries = Parse(File.ReadLines(FilePath, Encoding.UTF8));
        tags = entries.Select(entry => entry.Tag).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return entries.Where(entry => entry.Tag.Equals(tag, StringComparison.OrdinalIgnoreCase))
            .Select(entry => Expand(entry.Text, Resolve)).ToArray();
    }

    private static string Resolve(string key)
    {
        var options = GameOptionsManager.Instance.CurrentGameOptions;
        switch (key.ToLowerInvariant())
        {
            case "roomcode": return InnerNet.GameCode.IntToGameName(AmongUsClient.Instance.GameId);
            case "playername": return SHRCamouflagerController.OriginalName(PlayerControl.LocalPlayer);
            case "amongusversion": return UnityEngine.Application.version;
            case "modversion": return VersionInfo.VersionString;
            case "map": return Constants.MapNames[options.MapId];
            case "date": return DateTime.Now.ToShortDateString();
            case "roles": return SHRChatCommands.EnabledRoles();
            case "modcolor": return "#ffa500";
        }
        if (Enum.TryParse<Int32OptionNames>(key, true, out var integer) && Enum.IsDefined(typeof(Int32OptionNames), integer))
            return options.GetInt(integer).ToString(CultureInfo.CurrentCulture);
        if (Enum.TryParse<FloatOptionNames>(key, true, out var number) && Enum.IsDefined(typeof(FloatOptionNames), number))
            return options.GetFloat(number).ToString(CultureInfo.CurrentCulture);
        return null;
    }
}
