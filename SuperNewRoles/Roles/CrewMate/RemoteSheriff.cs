using System;
using System.Collections.Generic;
using AmongUs.GameOptions;
using SuperNewRoles.CustomOptions;
using SuperNewRoles.CustomOptions.Categories;
using SuperNewRoles.Events;
using SuperNewRoles.Mode;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles.Ability;
using UnityEngine;

namespace SuperNewRoles.Roles.Crewmate;

internal sealed class RemoteSheriff : RoleBase<RemoteSheriff>
{
    public override RoleId Role => RoleId.RemoteSheriff;
    public override Color32 RoleColor => new(255, 255, 0, 255);
    public override Sprite RoleIcon => AssetManager.GetAsset<Sprite>("SheriffRoleIcon.png");
    public override bool HiddenOption => !ModeManager.IsMode(ModeId.SuperHostRoles) || base.HiddenOption;
    public override List<Func<AbilityBase>> Abilities => [() => new RemoteSheriffAbility()];
    public override QuoteMod QuoteMod => QuoteMod.SuperNewRoles;
    public override AssignedTeamType AssignedTeam => AssignedTeamType.Crewmate;
    public override WinnerTeamType WinnerTeam => WinnerTeamType.Crewmate;
    public override TeamTag TeamTag => TeamTag.Crewmate;
    public override RoleTag[] RoleTags => [RoleTag.SpecialKiller];
    public override short IntroNum => 1;
    public override RoleOptionMenuType OptionTeam => RoleOptionMenuType.Crewmate;

    [CustomOptionFloat("RemoteSheriffCooldown", 2.5f, 60f, 2.5f, 30f, translationName: "SheriffKillCooldown")]
    public static float RemoteSheriffCooldown = 30f;
    [CustomOptionInt("RemoteSheriffMaxKills", 1, 20, 1, 1, translationName: "SheriffMaxKillCount")]
    public static int RemoteSheriffMaxKills = 1;
    [CustomOptionBool("RemoteSheriffIsKillTeleportSetting", false)]
    public static bool RemoteSheriffKillTeleport;
    [CustomOptionSelect("RemoteSheriffSuicideMode", typeof(SheriffSuicideMode), "Sheriff.SuicideMode.", translationName: "Sheriff.SuicideMode")]
    public static SheriffSuicideMode RemoteSheriffSuicideMode;
    [CustomOptionBool("RemoteSheriffCanKillNeutral", false, translationName: "SheriffCanKillNeutral")]
    public static bool RemoteSheriffCanKillNeutral;
    [CustomOptionBool("RemoteSheriffCanKillMadRoles", false, translationName: "SheriffCanKillMadRoles")]
    public static bool RemoteSheriffCanKillMadRoles;
    [CustomOptionBool("RemoteSheriffCanKillFriendRoles", false, translationName: "SheriffCanKillFriendRoles")]
    public static bool RemoteSheriffCanKillFriendRoles;
    [CustomOptionBool("RemoteSheriffCanKillLovers", false, translationName: "SheriffCanKillLovers")]
    public static bool RemoteSheriffCanKillLovers;
}

public sealed class RemoteSheriffAbility : ShapeshiftButtonAbility, IAbilityCount
{
    private float readyAt;
    internal float Remaining => Mathf.Max(0f, readyAt - Time.unscaledTime);

    public RemoteSheriffAbility() : base(RemoteSheriff.RemoteSheriffCooldown, 0f, RemoteSheriff.RemoteSheriffMaxKills, "SheriffKillButton.png") { }

    public override void AttachToAlls()
    {
        base.AttachToAlls();
        if (AmongUsClient.Instance?.AmHost != true) return;
        SubscribeWithAbility(IntroCutsceneInitializeEvent.Instance, () =>
            StartCooldown(SHRKillRequests.InitialCooldown(RemoteSheriff.RemoteSheriffCooldown, GameSettingOptions.InitialCooldown)));
        SubscribeWithAbility(WrapUpEvent.Instance, _ => StartCooldown(RemoteSheriff.RemoteSheriffCooldown));
    }

    private void StartCooldown(float duration)
    {
        readyAt = Time.unscaledTime + duration;
        if (Player.IsAlive()) SHRPlayerOptions.Send(Player.Player, abilityCooldown: duration, resetAbility: true);
    }

    internal static (bool Murder, bool Suicide) Outcomes(bool validTarget, SheriffSuicideMode mode)
        => (validTarget || mode == SheriffSuicideMode.AlwaysKill, !validTarget || mode == SheriffSuicideMode.AlwaysSuicide);

    internal bool TryShoot(ExPlayerControl target)
    {
        if (!ModeManager.IsMode(ModeId.SuperHostRoles) || !SHRAbilityTriggerPatches.CanActivate(Player.Player)
            || !HasCount || Remaining > 0f || target?.Data == null || target == Player || !target.IsAlive()) return false;
        var judgment = new SheriffAbilityData(RemoteSheriff.RemoteSheriffCooldown, RemoteSheriff.RemoteSheriffMaxKills, RemoteSheriff.RemoteSheriffSuicideMode,
            RemoteSheriff.RemoteSheriffCanKillNeutral, true, RemoteSheriff.RemoteSheriffCanKillMadRoles, RemoteSheriff.RemoteSheriffCanKillFriendRoles, RemoteSheriff.RemoteSheriffCanKillLovers);
        bool correct = judgment.CanKill(Player.Player, target);
        var outcome = Outcomes(correct, RemoteSheriff.RemoteSheriffSuicideMode);
        this.UseAbilityCount();
        readyAt = Time.unscaledTime + RemoteSheriff.RemoteSheriffCooldown;
        RpcShotCooldown(Player.Player);
        if (outcome.Murder)
        {
            var status = correct ? FinalStatus.SheriffKill : FinalStatus.SheriffWrongfulMurder;
            if (RemoteSheriff.RemoteSheriffKillTeleport) SHRMurderSync.Murder(Player, target, finalStatus: status);
            else
            {
                SHRMurderSync.Murder(target, target, finalStatus: status);
                if (target.IsDead()) MurderDataManager.AddMurderData(Player, target);
            }
        }
        if (outcome.Suicide && Player.IsAlive())
            SHRMurderSync.Murder(Player, Player, finalStatus: RemoteSheriff.RemoteSheriffSuicideMode == SheriffSuicideMode.AlwaysSuicide
                ? FinalStatus.SheriffSuicide : FinalStatus.SheriffMisFire);
        SHRRoleNameDisplay.Refresh();
        if (outcome.Murder && target.IsDead())
            SHRChatCommands.Reply(Player.Player, ModTranslation.GetString(nameof(RoleId.RemoteSheriff)),
                ModTranslation.GetString("SHR.RemoteSheriff.RemainingKills", Count));
        if (Player.IsAlive()) SHRPlayerOptions.Send(Player.Player, abilityCooldown: RemoteSheriff.RemoteSheriffCooldown, resetAbility: true);
        return true;
    }

    [CustomRPC]
    public static void RpcRequestShot(PlayerControl shooter, ExPlayerControl target)
    {
        if (AmongUsClient.Instance?.AmHost == true && ((ExPlayerControl)shooter)?.Role == RoleId.RemoteSheriff)
            ((ExPlayerControl)shooter).GetAbility<RemoteSheriffAbility>()?.TryShoot(target);
    }

    [CustomRPC]
    public static void RpcShotCooldown(PlayerControl shooter)
        => ((ExPlayerControl)shooter)?.GetAbility<RemoteSheriffAbility>()?.ResetTimer();
}
