using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SuperNewRoles.CustomCosmetics;
using SuperNewRoles.Modules;

namespace SuperNewRoles.Mode;

internal static class SHRMeetingNameBrightness
{
    private sealed record Entry(PlayerControl Subject, PlayerControl Viewer, string Raw, string Display);
    private static readonly Dictionary<(byte Subject, byte Viewer), Entry> Names = new();
    private static bool restoring;

    internal static string Format(string name, string original, bool meeting, bool light, string lightLabel, string darkLabel)
    {
        if (!meeting || string.IsNullOrEmpty(name) || string.IsNullOrEmpty(original)) return name;
        int offset = 0;
        foreach (string line in name.Split('\n'))
        {
            if (Regex.Replace(line, "<[^>]*>", "") == original)
            {
                int match = FindText(line, original);
                if (match >= 0) return name.Insert(offset + match + original.Length, "(" + (light ? lightLabel : darkLabel) + ")");
            }
            offset += line.Length + 1;
        }
        int index = FindText(name, original);
        return index < 0 ? name : name.Insert(index + original.Length, "(" + (light ? lightLabel : darkLabel) + ")");
    }

    private static int FindText(string text, string value)
    {
        for (int index = text.IndexOf(value, StringComparison.Ordinal); index >= 0;
            index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
            if (text.LastIndexOf('<', index) <= text.LastIndexOf('>', index)) return index;
        return -1;
    }

    private static bool Eligible(PlayerControl subject, PlayerControl viewer)
        => !restoring && AmongUsClient.Instance?.AmHost == true && ModeManager.IsMode(ModeId.SuperHostRoles)
            && AmongUsClient.Instance.GameState == InnerNet.InnerNetClient.GameStates.Started
            && SHRPlayerOptions.IsVanillaGuest(viewer) && subject?.Data != null
            && !subject.Data.Disconnected && !subject.notRealPlayer;

    internal static string Apply(PlayerControl subject, PlayerControl viewer, string name)
    {
        if (!Eligible(subject, viewer)) return name;
        return Format(name, SHRCamouflagerController.OriginalName(subject), SHRRoleNameDisplay.IsInMeeting,
            CustomColors.IsLighter(subject.Data), ModTranslation.GetString("SHR.Meeting.Light"), ModTranslation.GetString("SHR.Meeting.Dark"));
    }

    internal static string Record(PlayerControl subject, PlayerControl viewer, string name)
    {
        if (!Eligible(subject, viewer)) return name;
        var key = (subject.PlayerId, viewer.PlayerId);
        if (Names.TryGetValue(key, out var previous) && previous.Subject == subject && previous.Viewer == viewer && name == previous.Display)
            name = previous.Raw;
        string display = Apply(subject, viewer, name);
        Names[key] = new Entry(subject, viewer, name, display);
        return display;
    }

    internal static string GetName(PlayerControl subject, PlayerControl viewer)
    {
        var key = (subject.PlayerId, viewer.PlayerId);
        string raw = Names.TryGetValue(key, out var entry) && entry.Subject == subject && entry.Viewer == viewer
            ? entry.Raw : subject == viewer ? SHRRoleNameDisplay.GetSelfDisplayName(subject) : SHRCamouflagerController.OriginalName(subject);
        return Apply(subject, viewer, raw);
    }

    internal static void Update()
    {
        foreach (var pair in Names.ToArray())
            if (pair.Value.Subject?.Data == null || pair.Value.Subject.Data.Disconnected
                || !SHRPlayerOptions.IsVanillaGuest(pair.Value.Viewer)) Names.Remove(pair.Key);
        foreach (var viewer in PlayerControl.AllPlayerControls)
        {
            if (!SHRPlayerOptions.IsVanillaGuest(viewer)) continue;
            int id = AmongUsClient.Instance.GetClientIdFromCharacter(viewer);
            if (id < 0) continue;
            using var batch = new SHRGameDataBatch(AmongUsClient.Instance, id, Hazel.SendOption.None);
            foreach (var subject in PlayerControl.AllPlayerControls)
            {
                if (!Eligible(subject, viewer)) continue;
                var key = (subject.PlayerId, viewer.PlayerId);
                if (!Names.TryGetValue(key, out var previous) && !SHRRoleNameDisplay.IsInMeeting) continue;
                string display = GetName(subject, viewer);
                if (previous != null && previous.Subject == subject && previous.Viewer == viewer && previous.Display == display) continue;
                string raw = previous != null && previous.Subject == subject && previous.Viewer == viewer
                    ? previous.Raw : subject == viewer ? SHRRoleNameDisplay.GetSelfDisplayName(subject) : SHRCamouflagerController.OriginalName(subject);
                batch.Add(writer => SHRMeetingChat.WritePrivateName(writer, subject, viewer, raw));
            }
        }
    }

    internal static void Restore()
    {
        restoring = true;
        try
        {
            if (AmongUsClient.Instance?.AmHost == true)
                foreach (var viewer in PlayerControl.AllPlayerControls)
                {
                    if (!SHRPlayerOptions.IsVanillaGuest(viewer)) continue;
                    int id = AmongUsClient.Instance.GetClientIdFromCharacter(viewer);
                    if (id < 0) continue;
                    using var batch = new SHRGameDataBatch(AmongUsClient.Instance, id, Hazel.SendOption.None);
                    foreach (var entry in Names.Values.ToArray())
                        if (entry.Viewer == viewer && entry.Raw != entry.Display && entry.Subject?.Data != null && !entry.Subject.Data.Disconnected)
                            batch.Add(writer => SHRMeetingChat.WritePrivateName(writer, entry.Subject, viewer, entry.Raw));
                }
        }
        finally { Names.Clear(); restoring = false; }
    }

    internal static void Clear() => Names.Clear();
}
