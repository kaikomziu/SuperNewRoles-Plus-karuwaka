using System;

namespace SuperNewRoles.Modules.Compatibility;

internal static class SNRVersionCompatibility
{
    internal static bool AreCompatible(string local, string remote)
        => TryGetVersion(local, out var localVersion) && TryGetVersion(remote, out var remoteVersion)
            && localVersion == remoteVersion;

    private static bool TryGetVersion(string text, out Version version)
    {
        version = null;
        if (string.IsNullOrEmpty(text)) return false;
        if (text.EndsWith("α", StringComparison.Ordinal)) text = text[..^1];
        foreach (char character in text)
            if (character != '.' && (character < '0' || character > '9')) return false;
        return Version.TryParse(text, out version) && version.Build >= 0 && version.Revision >= 0;
    }
}
