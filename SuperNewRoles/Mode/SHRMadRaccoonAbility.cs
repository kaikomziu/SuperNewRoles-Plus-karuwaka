using SuperNewRoles.Events;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using SuperNewRoles.Roles.Madmates;
using UnityEngine;

namespace SuperNewRoles.Mode;

public sealed class SHRMadRaccoonAbility : AbilityBase
{
    private readonly SHRCrewEffectTimer timer = new();
    private bool initialized;
    internal float Remaining => timer.Remaining(Time.unscaledTime);
    internal bool Active => timer.Active;

    internal static void AttachIfSupported(ExPlayerControl player)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || player?.Role != RoleId.MadRaccoon || !SHRPlayerOptions.IsVanillaGuest(player.Player)
            || player.GetAbility<SHRMadRaccoonAbility>() != null) return;
        player.AttachAbility(new SHRMadRaccoonAbility(), new AbilityParentRole(player, player.roleBase));
    }

    public override void AttachToAlls()
    {
        SubscribeWithAbility(FixedUpdateEvent.Instance, Tick);
        SubscribeWithAbility(PreCalledMeetingEvent.Instance, _ => Revert(false));
        SubscribeWithAbility(WrapUpEvent.Instance, _ => Reset(false));
    }

    private void Reset(bool initial)
    {
        float cooldown = initial ? SHRKillRequests.InitialCooldown(MadRaccoon.MadRaccoonShapeshiftCooldown,
            CustomOptions.Categories.GameSettingOptions.InitialCooldown) : MadRaccoon.MadRaccoonShapeshiftCooldown;
        timer.Reset(Time.unscaledTime, cooldown);
        SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: Player.IsAlive());
    }

    internal bool HandleShape(PlayerControl target)
    {
        if (target == null || !initialized || !SHRAbilityTriggerPatches.CanActivate(Player.Player)
            || target.Data == null || target.Data.Disconnected || target.Data.IsDead)
        {
            Player.Player.RpcRejectShapeshift();
            return true;
        }
        if (target == Player.Player)
        {
            if (timer.Active) Revert(true);
            else Player.Player.RpcRejectShapeshift();
            return true;
        }
        if (!timer.Activate(Time.unscaledTime, MadRaccoon.MadRaccoonShapeshiftDuration))
        {
            Player.Player.RpcRejectShapeshift();
            return true;
        }
        Player.Player.RpcShapeshift(target, true);
        return true;
    }

    private void Tick()
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || AmongUsClient.Instance.GameState != InnerNet.InnerNetClient.GameStates.Started
            || AmongUsClient.Instance.IsGameOver || Player?.Data == null || Player.Data.Disconnected
            || HudManager.Instance?.IsIntroDisplayed != false || SHRAntiBlackout.Active) return;
        if (!initialized) { initialized = true; Reset(true); }
        if (Player.IsDead()) { timer.Reset(Time.unscaledTime, MadRaccoon.MadRaccoonShapeshiftCooldown); return; }
        if (timer.Expire(Time.unscaledTime, MadRaccoon.MadRaccoonShapeshiftCooldown))
        {
            Player.Player.RpcShapeshift(Player.Player, true);
            SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: true);
        }
    }

    private void Revert(bool animate)
    {
        if (!timer.Active) return;
        timer.Reset(Time.unscaledTime, MadRaccoon.MadRaccoonShapeshiftCooldown);
        if (Player.IsAlive() && !Player.Data.Disconnected) Player.Player.RpcShapeshift(Player.Player, animate);
        SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: Player.IsAlive());
    }

    public override void DetachToAlls() => Revert(false);
}
