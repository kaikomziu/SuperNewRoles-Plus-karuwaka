using System.Collections.Generic;
using System.Linq;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using SuperNewRoles.Roles.CrewMate;
using SuperNewRoles.Roles.Impostor;
using SuperNewRoles.Roles.Modifiers;
using SuperNewRoles.Roles.Neutral;

namespace SuperNewRoles.Mode;

public static class SHRDatahackerInformation
{
    private static readonly Dictionary<(byte Viewer, byte Subject), string> Sent = new();

    internal static string GetName(PlayerControl viewer, PlayerControl subject)
    {
        if (viewer == subject || !SHRPlayerOptions.IsVanillaGuest(viewer) || viewer.Data.IsDead
            || subject?.Data == null || subject.Data.Disconnected || SHRAntiBlackout.Active
            || SHRCamouflagerController.IsActive && MeetingHud.Instance == null) return null;
        ExPlayerControl observer = viewer;
        ExPlayerControl target = subject;
        string name = SHRCamouflagerController.OriginalName(subject);
        if (SHRCatSupport.KnownName(observer, target) is { } catName) return catName;
        if (observer.GetAbility<SafecrackerAbility>()?.CanCheckImpostor() == true && target.IsImpostor())
            return ModHelpers.Cs(Palette.ImpostorRed, name);
        string relationship = observer.GetAbility<LoversAbility>()?.IsCoupleWith(target) == true ? ModHelpers.Cs(Lovers.Instance.RoleColor, "♥") : "";
        if (observer.GetAbility<BulletAbility>()?.SHRParent == target)
            relationship += ModHelpers.Cs(Bullet.Instance.RoleColor, "☆")
                + (WaveCannonJackal.WaveCannonJackalBulletCanSeeParent ? ModHelpers.Cs(UnityEngine.Color.yellow, "★") : "");
        if (target.GetAbility<BulletAbility>()?.SHRParent == observer)
            relationship += ModHelpers.Cs(Bullet.Instance.RoleColor, "☆")
                + (WaveCannonJackal.WaveCannonJackalCanSeeBullet ? ModHelpers.Cs(UnityEngine.Color.cyan, "●") : "");
        if (observer.GetAbility<ArsonistAbility>()?.IsDousedSHR(target) == true) relationship += ModHelpers.Cs(Arsonist.Instance.RoleColor, " §");
        var creator = observer.GetAbility<CreateLoversAbility>();
        bool createdTarget = creator?.CreatedCouple?.lovers?.Any(lover => lover.Player == target) == true;
        if (createdTarget) relationship = ModHelpers.Cs(Lovers.Instance.RoleColor, "♥");
        else if (creator?.CurrentTarget == target && creator?.Created != true) relationship = ModHelpers.Cs(Lovers.Instance.RoleColor, "♡");
        bool cupidRole = observer.GetAbility<CupidAbility>()?.CanSeeCreatedLoversRole == true && createdTarget
            || target.GetAbility<CupidAbility>()?.LoversCanSeeCupidRole == true
                && target.GetAbility<CreateLoversAbility>()?.CreatedCouple?.lovers?.Any(lover => lover.Player == observer) == true;
        if (cupidRole)
            return SHRRoleNameDisplay.FormatName(NameText.GetRoleInfoText(target), name + relationship, MeetingHud.Instance != null);
        if (observer.GetAbility<PartTimerAbility>() is { } part && part.Employer == target && part._data.canSeeTargetRole)
            return SHRRoleNameDisplay.FormatName(NameText.GetRoleInfoText(target), ModHelpers.Cs(target.roleBase.RoleColor, name), MeetingHud.Instance != null);
        if (observer.GetAbilities<KnowOtherAbility>().FirstOrDefault(ability => ability.CanKnowOther(target)) is { } knowledge)
        {
            name = ModHelpers.Cs(knowledge.Color?.Invoke(target) ?? target.roleBase.RoleColor, name);
            if (knowledge.IsShowRole())
            {
                string role = NameText.GetRoleInfoText(target);
                foreach (var hide in target.GetAbilities<HideMyRoleWhenAliveAbility>()) hide.DisplayFalseRoleNameWhileAlive(target, ref role);
                name = SHRRoleNameDisplay.FormatName(role, name, MeetingHud.Instance != null);
            }
            return name + relationship;
        }
        if (observer.GetAbility<FinderAbility>()?.CanIdentifySHR(target) == true)
            return ModHelpers.Cs(target.roleBase.RoleColor, name);
        if (observer.GetAbility<DatahackerAbility>() is { } hacker && hacker.CanSeeSHRRole(target, out var color, out bool showRole))
        {
            name = ModHelpers.Cs(color, name);
            if (showRole && target.IsAlive())
            {
                string role = NameText.GetRoleInfoText(target);
                foreach (var hide in target.GetAbilities<HideMyRoleWhenAliveAbility>()) hide.DisplayFalseRoleNameWhileAlive(target, ref role);
                name = SHRRoleNameDisplay.FormatName(role, name, MeetingHud.Instance != null);
            }
            return name;
        }
        if (target.GetAbility<DatahackerAbility>()?.CanSeeOtherPlayer().exposedToImpostors == true && observer.IsNonCrewKiller())
            return ModHelpers.Cs(Datahacker.Instance.RoleColor, name);
        return relationship.Length > 0 ? name + relationship : null;
    }

    internal static string SelfArrows(ExPlayerControl viewer)
    {
        if (viewer == null || viewer.IsDead() || MeetingHud.Instance != null
            || SHRCamouflagerController.IsActive || SHRAntiBlackout.Active) return "";
        string partnerArrows = viewer.GetAbility<LoversAbility>() is { } lover && Lovers.LoversKnowPartnerPosition
            ? string.Concat(lover.couple?.lovers?.Where(partner => partner.Player != viewer && partner.Player.IsAlive())
                .Select(partner => ModHelpers.Cs(Lovers.Instance.RoleColor, SHRBatchRoleAbility.DirectionArrow(
                    partner.Player.transform.position.x - viewer.transform.position.x, partner.Player.transform.position.y - viewer.transform.position.y))) ?? Enumerable.Empty<string>()) : "";
        if (!viewer.IsNonCrewKiller()) return partnerArrows.Length > 0 ? " " + partnerArrows : "";
        string arrows = string.Concat(ExPlayerControl.ExPlayerControls
            .Where(target => target != viewer && target.Data != null && !target.Data.Disconnected && target.IsAlive()
                && target.GetAbility<DatahackerAbility>() is { ShowSHRExposureArrow: true } hacker
                && hacker.CanSeeOtherPlayer().exposedToImpostors)
            .Select(target => SHRBatchRoleAbility.DirectionArrow(target.transform.position.x - viewer.transform.position.x,
                target.transform.position.y - viewer.transform.position.y)));
        return partnerArrows.Length + arrows.Length == 0 ? "" : " " + partnerArrows + ModHelpers.Cs(Datahacker.Instance.RoleColor, arrows);
    }

    internal static void Update()
    {
        var current = new Dictionary<(byte Viewer, byte Subject), string>();
        foreach (var viewer in PlayerControl.AllPlayerControls)
        {
            if (!SHRPlayerOptions.IsVanillaGuest(viewer)) continue;
            foreach (var subject in PlayerControl.AllPlayerControls)
            {
                string name = GetName(viewer, subject);
                if (name == null) continue;
                var key = (viewer.PlayerId, subject.PlayerId);
                current[key] = name;
                if (!Sent.TryGetValue(key, out string previous) || previous != name) subject.RpcSetNamePrivate(name, viewer);
            }
        }
        foreach (var key in Sent.Keys.Where(key => !current.ContainsKey(key)).ToArray()) Restore(key);
        Sent.Clear();
        foreach (var pair in current) Sent[pair.Key] = pair.Value;
    }

    private static void Restore((byte Viewer, byte Subject) key)
    {
        var viewer = ExPlayerControl.ById(key.Viewer)?.Player;
        var subject = ExPlayerControl.ById(key.Subject)?.Player;
        if (!SHRPlayerOptions.IsVanillaGuest(viewer) || subject?.Data == null || subject.Data.Disconnected) return;
        string name = SHRCamouflagerController.IsMasked(subject) && MeetingHud.Instance == null
            ? SHRCamouflagerController.AnonymousName : SHRCamouflagerController.OriginalName(subject);
        subject.RpcSetNamePrivate(name, viewer);
    }

    internal static void Clear()
    {
        if (AmongUsClient.Instance?.AmHost == true)
            foreach (var key in Sent.Keys) Restore(key);
        Sent.Clear();
    }
}
