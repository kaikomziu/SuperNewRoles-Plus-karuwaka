using System;
using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using AmongUs.InnerNet.GameDataMessages;
using HarmonyLib;
using Hazel;
using InnerNet;
using SuperNewRoles.Modules;
using SuperNewRoles.Patches;
using SuperNewRoles.Roles;

namespace SuperNewRoles.Mode;

public static class SHRRoleAssignment
{
    private static readonly Dictionary<byte, RoleTypes> VanillaRoles = new();
    private static int assignmentGeneration;
    public static bool Capturing { get; private set; }

    public static void Begin()
    {
        assignmentGeneration++;
        VanillaRoles.Clear();
        Capturing = AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost;
    }

    public static void Abort()
    {
        assignmentGeneration++;
        Capturing = false;
        VanillaRoles.Clear();
    }

    private static bool IsUnmodded(PlayerControl player)
        => !SyncVersion.VersionData.VersionMap.TryGetValue(player.PlayerId, out string version)
            || string.IsNullOrEmpty(version);

    internal static RoleTypes GetViewRole(RoleId customRole, RoleTypes vanillaRole, bool isSelf,
        bool unmoddedSubject, RoleId viewerRole, bool unmoddedViewer, bool subjectIsImpostor)
    {
        if (!unmoddedViewer) return vanillaRole;
        if (isSelf && unmoddedSubject)
            return SHRRoleTypes.GetInitialRole(customRole) ?? vanillaRole;
        if ((viewerRole == RoleId.Jackal || SHRCrewRoleAbility.HasCrewImpostorControls(viewerRole) || SHRNeutralRoleAbility.UsesImpostorControls(viewerRole)
            || SHRHackerMadmateAbility.HasImpostorControls(viewerRole)) && subjectIsImpostor)
            return RoleTypes.Scientist;
        if (unmoddedSubject && (customRole == RoleId.Jackal || SHRCrewRoleAbility.HasCrewImpostorControls(customRole) || SHRNeutralRoleAbility.UsesImpostorControls(customRole)))
            return RoleTypes.Scientist;
        return vanillaRole;
    }

    public static void PrepareModdedClients()
    {
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player?.Data?.Role != null) VanillaRoles[player.PlayerId] = player.Data.Role.Role;
        SendTables(unmodded: false);
    }

    internal static void RefreshChangedRole(ExPlayerControl subject)
    {
        if (Capturing || AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || subject?.Data == null || subject.IsDead() || subject.Data.Disconnected) return;
        bool impostor = subject.roleBase.AssignedTeam == AssignedTeamType.Impostor || SHRCatSupport.IsImpostorTeam(subject);
        RoleTypes canonical = impostor ? RoleTypes.Impostor : RoleTypes.Crewmate;
        VanillaRoles[subject.PlayerId] = canonical;
        foreach (var viewer in PlayerControl.AllPlayerControls.ToArray())
        {
            if (!SHRPlayerOptions.IsVanillaGuest(viewer)) continue;
            var role = GetViewRole(subject.Role, canonical, viewer == subject.Player, IsUnmodded(subject.Player),
                ((ExPlayerControl)viewer).Role, true, impostor);
            if (viewer == subject.Player || subject.Role == RoleId.SchrodingersCat || ((ExPlayerControl)viewer).Role == RoleId.SchrodingersCat)
                role = SHRMeetingChat.GetCurrentViewRole(viewer, subject.Player);
            SHRTestRoleAbility.SendRoleView(subject.Player, viewer, role);
        }
        if (SHRPlayerOptions.IsVanillaGuest(subject.Player))
            foreach (var other in PlayerControl.AllPlayerControls.ToArray())
            {
                if (other == subject.Player || other?.Data == null || other.Data.Disconnected) continue;
                ExPlayerControl ex = other;
                RoleTypes otherCanonical = VanillaRoles.TryGetValue(other.PlayerId, out var saved) ? saved
                    : ex.roleBase.AssignedTeam == AssignedTeamType.Impostor ? RoleTypes.Impostor : RoleTypes.Crewmate;
                var role = subject.Role is RoleId.SchrodingersCat or RoleId.Safecracker ? SHRMeetingChat.GetCurrentViewRole(subject.Player, other)
                    : GetViewRole(ex.Role, otherCanonical, false, IsUnmodded(other), subject.Role, true, ex.roleBase.AssignedTeam == AssignedTeamType.Impostor);
                SHRTestRoleAbility.SendRoleView(other, subject.Player, role);
            }
        SHRPlayerOptions.Send(subject.Player, killCooldown: SHRKillRequests.RemainingCooldown(subject.Player), resetKill: true, resetAbility: true);
        SHRRoleNameDisplay.Refresh();
    }

    public static void Complete()
    {
        try
        {
            SendTables(unmodded: true);
        }
        finally { Capturing = false; }
    }

    private static void SendTables(bool unmodded)
    {
        var client = AmongUsClient.Instance;
        if (!Capturing || client == null || !client.AmHost) return;
        var players = PlayerControl.AllPlayerControls.ToArray()
            .Where(p => p != null && p.Data != null && !p.Data.Disconnected).ToArray();
        foreach (var viewer in players)
        {
            if (viewer.AmOwner || IsUnmodded(viewer) != unmodded) continue;
            int viewerId = client.GetClientIdFromCharacter(viewer);
            if (viewerId < 0) continue;
            RoleId viewerRole = ((ExPlayerControl)viewer)?.Role ?? RoleId.None;
            Logger.Info($"Initial assignment viewer={viewer.PlayerId} name={viewer.Data.PlayerName} color={viewer.Data.DefaultOutfit.ColorId} platform={client.GetClientFromCharacter(viewer)?.PlatformData?.Platform} unmodded={unmodded}", "SHR.Assign");
            MessageWriter writer = null;
            int count = 0;
            try
            {
                foreach (var subject in players)
                {
                    if (!VanillaRoles.TryGetValue(subject.PlayerId, out var vanilla))
                    {
                        if (subject.Data.Role == null) continue;
                        vanilla = subject.Data.Role.Role;
                    }
                    bool impostor = RoleManager.Instance.GetRole(vanilla)?.TeamType == RoleTeamTypes.Impostor;
                    var role = GetViewRole(((ExPlayerControl)subject)?.Role ?? RoleId.None, vanilla,
                        subject.PlayerId == viewer.PlayerId, IsUnmodded(subject), viewerRole, unmodded, impostor);
                    if (writer != null && writer.Length + 32 > 1200)
                        Flush();
                    if (writer == null)
                    {
                        writer = MessageWriter.Get(SendOption.Reliable);
                        writer.StartMessage(Tags.GameDataTo);
                        writer.Write(client.GameId);
                        writer.WritePacked(viewerId);
                    }
                    writer.StartMessage((byte)GameDataTypes.RpcFlag);
                    writer.WritePacked(subject.NetId);
                    writer.Write((byte)RpcCalls.SetRole);
                    new RpcSetRoleMessage(subject.NetId, role, false).SerializeRpcValues(writer);
                    writer.EndMessage();
                    count++;
                    Logger.Debug($"Initial role subject={subject.PlayerId} viewer={viewer.PlayerId} role={role}", "SHR.Assign");
                }
                Flush();
            }
            finally { writer?.Recycle(); }

            void Flush()
            {
                if (writer == null) return;
                writer.EndMessage();
                if (writer.Length > 1200) throw new InvalidOperationException("SHR role packet exceeds 1200 bytes.");
                client.SendOrDisconnect(writer);
                writer.Recycle();
                writer = null;
                Logger.Debug($"Initial roles sent viewer={viewer.PlayerId} count={count}", "SHR.Assign");
                count = 0;
            }
        }
    }

    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcSetRole))]
    public static class CaptureRolePatch
    {
        public static bool Prefix(PlayerControl __instance, RoleTypes roleType, bool canOverrideRole)
        {
            if (SHRAntiBlackout.RouteRoleUpdate(__instance, roleType, canOverrideRole)) return false;
            if (!Capturing || !ModeManager.IsMode(ModeId.SuperHostRoles) || !AmongUsClient.Instance.AmHost) return true;
            VanillaRoles[__instance.PlayerId] = roleType;
            __instance.StartCoroutine(__instance.CoSetRole(roleType, canOverrideRole));
            return false;
        }
    }
}
