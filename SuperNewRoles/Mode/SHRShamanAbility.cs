using System;
using AmongUs.GameOptions;
using Hazel;
using SuperNewRoles.CustomOptions.Categories;
using SuperNewRoles.Events;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using SuperNewRoles.Roles.Ability.CustomButton;
using SuperNewRoles.Roles.Neutral;
using UnityEngine;

namespace SuperNewRoles.Mode;

public sealed class SHRShamanAbility : AbilityBase
{
    private bool initialized;
    private float readyAt;
    private float suicideReadyAt;
    internal static bool Supports(RoleId role) => role is RoleId.OrientalShaman or RoleId.ShermansServant;
    internal float Remaining => Math.Max(0f, readyAt - Time.unscaledTime);
    internal float SuicideRemaining => Math.Max(0f, suicideReadyAt - Time.unscaledTime);
    private OrientalShamanAbility Shaman => Player.GetAbility<OrientalShamanAbility>();
    private ShermansServantAbility Servant => Player.GetAbility<ShermansServantAbility>();
    private float Cooldown => Shaman?.Data.servantCooldown ?? Servant?.Data.transformCooldown ?? 0f;

    internal static void AttachIfSupported(ExPlayerControl player)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || !Supports(player.Role) || !SHRPlayerOptions.IsVanillaGuest(player.Player) || player.GetAbility<SHRShamanAbility>() != null) return;
        player.AttachAbility(new SHRShamanAbility(), new AbilityParentRole(player, player.roleBase));
    }

    public override void AttachToAlls()
    {
        Player.AttachAbility(new SHRAbilityTriggerAbility(SHRAbilityTrigger.Pet, _ => Use(), CanUse), new AbilityParentAbility(this));
        SubscribeWithAbility(FixedUpdateEvent.Instance, Tick);
        SubscribeWithAbility(WrapUpEvent.Instance, _ => Reset(false));
    }

    private ExPlayerControl Target() => Shaman == null ? null : TargetCustomButtonBase.SetTarget(targetingPlayer: Player.Player, isTargetable: Shaman.CanCreateSHR);
    private bool CanUse() => initialized && Player.IsAlive() && Remaining <= 0f && (Shaman != null ? Target() != null : Servant?.CanTransformSHR == true);
    private void Use()
    {
        if (!CanUse()) return;
        if (Shaman != null)
        {
            if (!Shaman.TryCreateSHR(Target())) return;
        }
        else Servant.ToggleSHRTransform();
        readyAt = Time.unscaledTime + Cooldown;
        SHRRoleNameDisplay.Refresh();
    }

    private void Reset(bool initial)
    {
        initial = initial && Shaman != null;
        readyAt = Time.unscaledTime + (initial ? SHRKillRequests.InitialCooldown(Cooldown, GameSettingOptions.InitialCooldown) : Cooldown);
        float suicide = Servant?.Data.suicideCooldown ?? 0f;
        suicideReadyAt = Time.unscaledTime + (initial ? SHRKillRequests.InitialCooldown(suicide, GameSettingOptions.InitialCooldown) : suicide);
        if (Servant != null) SHRPlayerOptions.Send(Player.Player, abilityCooldown: SuicideRemaining, resetAbility: Player.IsAlive());
        else if (Shaman?.Data.canUseVent == true)
            SHRPlayerOptions.Send(Player.Player, abilityCooldown: initial ? SHRKillRequests.InitialCooldown(Shaman.Data.ventCooldown, GameSettingOptions.InitialCooldown) : Shaman.Data.ventCooldown,
                resetAbility: Player.IsAlive());
    }

    private void Tick()
    {
        if (initialized || AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || AmongUsClient.Instance.GameState != InnerNet.InnerNetClient.GameStates.Started || AmongUsClient.Instance.IsGameOver
            || Player?.Data == null || Player.Data.Disconnected || HudManager.Instance?.IsIntroDisplayed != false) return;
        initialized = true;
        Reset(true);
    }

    internal void TrySuicideFromVent()
    {
        if (Servant == null || !initialized || SuicideRemaining > 0f || !SHRAbilityTriggerPatches.CanActivate(Player.Player, allowVentInput: true)) return;
        Servant.Suicide();
    }

    internal string Status
    {
        get
        {
            if (!Player.IsAlive()) return "";
            ExPlayerControl target = Shaman?._servant?.Player ?? Servant?.Master;
            string text = Shaman != null && Shaman._servant == null && Shaman.Data.canCreateServant
                ? " [" + ModTranslation.GetString("OrientalShamanServantButton") + ": " + Mathf.CeilToInt(Remaining) + "]"
                : Servant != null ? " [" + ModTranslation.GetString("ShermansServantTransformButton") + ": " + Mathf.CeilToInt(Remaining) + "]" : "";
            if (target?.IsAlive() == true && MeetingHud.Instance == null)
                text += " " + ModHelpers.Cs(OrientalShaman.Instance.RoleColor, SHRBatchRoleAbility.DirectionArrow(
                    target.transform.position.x - Player.transform.position.x, target.transform.position.y - Player.transform.position.y));
            return text;
        }
    }

    internal static void SendNativeVent(ExPlayerControl player, int vent, bool enter)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles) || player?.MyPhysics == null) return;
        foreach (var viewer in PlayerControl.AllPlayerControls)
        {
            if (!SHRPlayerOptions.IsVanillaGuest(viewer)) continue;
            int id = AmongUsClient.Instance.GetClientIdFromCharacter(viewer);
            if (id < 0) continue;
            var writer = AmongUsClient.Instance.StartRpcImmediately(player.MyPhysics.NetId, (byte)(enter ? RpcCalls.EnterVent : RpcCalls.ExitVent), SendOption.Reliable, id);
            writer.WritePacked(vent);
            AmongUsClient.Instance.FinishRpcImmediately(writer);
        }
    }
}
