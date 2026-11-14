using System;
using AmongUs.GameOptions;
using InnerNet;
using SuperNewRoles.CustomOptions.Categories;
using SuperNewRoles.Events;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using SuperNewRoles.Roles.Ability.CustomButton;
using SuperNewRoles.Roles.Impostor;
using UnityEngine;

namespace SuperNewRoles.Mode;

internal sealed class SHRBansheeCooldowns
{
    private float releaseReadyAt;
    private float whisperReadyAt;
    internal void Reset(float now, float release, float whisper) { releaseReadyAt = now + release; whisperReadyAt = now + whisper; }
    internal void Released(float now, float cooldown) => releaseReadyAt = now + cooldown;
    internal void Whispered(float now, float cooldown) => whisperReadyAt = now + cooldown;
    internal float Remaining(float now, bool hasFairy) => Math.Max(0f, (hasFairy ? whisperReadyAt : releaseReadyAt) - now);
}

public sealed class SHRBansheeAbility : AbilityBase
{
    private readonly SHRBansheeCooldowns cooldowns = new();
    private readonly SHRDoubleKillTrigger<PlayerControl> killTrigger = new();
    private bool initialized;
    private bool hadFairy;
    private bool wasWhispering;
    private BansheeAbility BansheeAbility => Player.GetAbility<BansheeAbility>();
    internal float Remaining => cooldowns.Remaining(Time.unscaledTime, true);
    internal float ReleaseRemaining => cooldowns.Remaining(Time.unscaledTime, false);
    internal static float InputCooldown(bool normalKill, bool canRelease, float release, bool canKill, float kill)
        => canRelease && normalKill && canKill ? Math.Min(release, kill)
            : canRelease ? release : normalKill && canKill ? kill : 0f;
    internal float KillInputRemaining => !initialized
        ? SHRKillRequests.InitialCooldown(Banshee.BansheeReleaseCooldown, GameSettingOptions.InitialCooldown)
        : InputCooldown(Banshee.BansheeCanNormalKill,
            BansheeAbility is { SHRFairy: null, SHRWhispering: false }, ReleaseRemaining,
            Player.GetAbility<CustomKillButtonAbility>()?.CanKill() == true,
            SHRKillRequests.RemainingCooldown(Player.Player));

    internal static void AttachIfSupported(ExPlayerControl player)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || player.Role != RoleId.Banshee || !SHRPlayerOptions.IsVanillaGuest(player.Player)
            || player.GetAbility<SHRBansheeAbility>() != null) return;
        player.AttachAbility(new SHRBansheeAbility(), new AbilityParentRole(player, player.roleBase));
    }

    public override void AttachToAlls()
    {
        Player.AttachAbility(new SHRAbilityTriggerAbility(SHRAbilityTrigger.Phantom,
            _ => Whisper(), CanWhisper), new AbilityParentAbility(this));
        SubscribeWithAbility(FixedUpdateEvent.Instance, Tick);
        SubscribeWithAbility(PreCalledMeetingEvent.Instance, _ => killTrigger.Cancel());
        SubscribeWithAbility(WrapUpEvent.Instance, _ => ResetCooldowns());
    }

    internal void ResetCooldowns()
    {
        killTrigger.Cancel();
        cooldowns.Reset(Time.unscaledTime, Banshee.BansheeReleaseCooldown, Banshee.BansheeWhisperCooldown);
        SendInputs();
    }

    private void SendInputs()
    {
        if (Player?.Data == null || Player.Data.Disconnected) return;
        hadFairy = BansheeAbility?.SHRFairy != null;
        wasWhispering = BansheeAbility?.SHRWhispering == true;
        SHRPlayerOptions.Send(Player.Player, abilityCooldown: Remaining, resetAbility: Player.IsAlive(), resetKill: Player.IsAlive());
    }

    private bool CanRelease() => initialized && Player.IsAlive() && ReleaseRemaining <= 0f
        && BansheeAbility is { SHRFairy: null, SHRWhispering: false };
    private bool CanWhisper() => initialized && Player.IsAlive() && Remaining <= 0f
        && BansheeAbility is { SHRFairy: not null, SHRWhispering: false }
        && BansheeAbility.SHRFairy.IsAlive() && !BansheeAbility.SHRFairy.Data.Disconnected;

    internal void HandleKill(PlayerControl target)
    {
        if (!initialized || !SHRAbilityTriggerPatches.CanActivate(Player.Player) || target?.Data == null
            || target.Data.IsDead || target.Data.Disconnected)
        {
            killTrigger.Cancel();
            return;
        }
        if (!Banshee.BansheeCanNormalKill)
        {
            killTrigger.Cancel();
            Release(target);
            return;
        }
        var decision = killTrigger.Press(target, Time.unscaledTime);
        if (decision.Action == SHRDoubleKillAction.Single) Release(decision.Target);
        else if (decision.Action == SHRDoubleKillAction.Double)
        {
            if (SHRKillRequests.RemainingCooldown(Player.Player) <= 0f
                && Player.GetAbility<CustomKillButtonAbility>()?.CanKill() == true)
                SHRKillRequests.ReplaySingle(Player.Player, decision.Target);
            SendInputs();
        }
    }

    private void Release(PlayerControl target)
    {
        if (!SHRAbilityTriggerPatches.CanActivate(Player.Player)) return;
        if (CanRelease())
        {
            var selected = TargetCustomButtonBase.SetTarget(onlyCrewmates: false, targetingPlayer: Player.Player,
                isTargetable: candidate => candidate.Player == target);
            if (selected != null)
            {
                BansheeAbility.RpcSHRFairy(selected, false);
                cooldowns.Released(Time.unscaledTime, Banshee.BansheeReleaseCooldown);
                SHRRoleNameDisplay.Refresh();
            }
        }
        SendInputs();
    }

    private void Whisper()
    {
        if (!CanWhisper()) return;
        killTrigger.Cancel();
        BansheeAbility.RpcSHRFairy(BansheeAbility.SHRFairy, true);
        cooldowns.Whispered(Time.unscaledTime, Banshee.BansheeWhisperCooldown);
        hadFairy = true;
        wasWhispering = true;
        SHRRoleNameDisplay.Refresh();
    }

    private void Tick()
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || AmongUsClient.Instance.GameState != InnerNetClient.GameStates.Started || AmongUsClient.Instance.IsGameOver
            || Player?.Data == null || Player.Data.Disconnected || HudManager.Instance == null || HudManager.Instance.IsIntroDisplayed)
        {
            killTrigger.Cancel();
            return;
        }
        if (!initialized)
        {
            initialized = true;
            cooldowns.Reset(Time.unscaledTime,
                SHRKillRequests.InitialCooldown(Banshee.BansheeReleaseCooldown, GameSettingOptions.InitialCooldown),
                SHRKillRequests.InitialCooldown(Banshee.BansheeWhisperCooldown, GameSettingOptions.InitialCooldown));
            SendInputs();
        }
        if (!SHRAbilityTriggerPatches.CanActivate(Player.Player)) { killTrigger.Cancel(); return; }
        if (hadFairy != (BansheeAbility?.SHRFairy != null) || wasWhispering != (BansheeAbility?.SHRWhispering == true)) SendInputs();
        if (killTrigger.Expire(Time.unscaledTime) is { } target) Release(target);
    }

    public override void DetachToAlls() => killTrigger.Cancel();

    internal string Status => BansheeAbility?.SHRFairy is { } fairy
        ? " [" + ModTranslation.GetString(BansheeAbility.SHRWhispering ? "BansheeWhisperButtonText" : "BansheeReleaseButtonText")
            + ": " + SHRCamouflagerController.OriginalName(fairy.Player) + "]" : "";
}
