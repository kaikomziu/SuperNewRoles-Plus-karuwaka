using System;
using System.Linq;
using AmongUs.GameOptions;
using HarmonyLib;
using Hazel;
using InnerNet;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using UnityEngine;

namespace SuperNewRoles.Mode;

public static class SHRAbilityTriggerPatches
{
    private static bool IsHostMode => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost
        && ModeManager.IsMode(ModeId.SuperHostRoles);

    private static SHRAbilityTriggerAbility Find(PlayerControl player, SHRAbilityTrigger source)
    {
        ExPlayerControl exPlayer = player;
        return exPlayer?.GetAbilities<SHRAbilityTriggerAbility>().FirstOrDefault(a => a.Triggers.HasFlag(source));
    }

    internal static bool CanActivate(PlayerControl player, bool allowVentInput = false)
        => IsHostMode && !SHRAntiBlackout.Active && !SHRBalancerMeeting.Active && AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started
            && !AmongUsClient.Instance.IsGameOver && MeetingHud.Instance == null && ExileController.Instance == null
            && HudManager.Instance != null && !HudManager.Instance.IsIntroDisplayed
            && player != null && player.Data != null && !player.Data.IsDead && !player.Data.Disconnected
            && !SHRVentTrapEffects.IsStunned(player) && !SHRJumpDancerAbility.IsJumping(player)
            && ((ExPlayerControl)player).GetAbility<SHRVentTrapperAbility>()?.Planting != true
            && !PenguinAbility.IsDragged(player) && !SHRRocketFlight.IsFlying(player) && !SHRNunPlatform.IsPassenger(player) && !SHRFlightSync.IsFlying(player)
            && (allowVentInput || !player.inVent && !player.walkingToVent) && !player.onLadder && !player.inMovingPlat
            && !(ShipStatus.Instance?.TryCast<FungleShipStatus>()?.Zipline?.playerIdHands.ContainsKey(player.PlayerId) == true);

    private static bool Activate(PlayerControl player, SHRAbilityTriggerAbility ability, SHRAbilityTrigger source,
        PlayerControl target = null)
    {
        if (!CanActivate(player)) return false;
        try
        {
            bool accepted = ability.TryActivate(source, Time.unscaledTime, target);
            Logger.Debug($"Trigger player={player.PlayerId} source={source} accepted={accepted} remaining={ability.RemainingCooldown(Time.unscaledTime)}", "SHR.Controls");
            return accepted;
        }
        catch (Exception ex) { Logger.Error($"SHR {source} trigger failed for {player.PlayerId}: {ex}"); return false; }
    }

    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.TryPet))]
    public static class LocalPetPatch
    {
        public static void Postfix(PlayerControl __instance)
        {
            if (!IsHostMode || !__instance.AmOwner || !__instance.petting) return;
            HandlePet(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.HandleRpc))]
    public static class RemotePetPatch
    {
        public static void Postfix(PlayerPhysics __instance, [HarmonyArgument(0)] byte callId)
        {
            if (IsHostMode && callId == (byte)RpcCalls.Pet && __instance.myPlayer != null)
                HandlePet(__instance.myPlayer);
        }
    }

    private static void HandlePet(PlayerControl player)
    {
        var ability = Find(player, SHRAbilityTrigger.Pet);
        Logger.Debug($"Pet received player={player.PlayerId} handler={ability != null} allowed={CanActivate(player)}", "SHR.Controls");
        if (ability == null || !CanActivate(player)) return;
        if (!ability.TryConsumeInput(Time.unscaledTime)) return;
        player.MyPhysics.RpcCancelPet();
        player.MyPhysics.CancelPet();
        Activate(player, ability, SHRAbilityTrigger.Pet);
    }

    internal static SHRAbilityTrigger GetShapeshiftTrigger(bool isSelf)
        => isSelf ? SHRAbilityTrigger.ShapeshiftSelf : SHRAbilityTrigger.Shapeshift;

    public static bool HandleShapeshift(PlayerControl player, PlayerControl target)
    {
        if (!IsHostMode) return false;
        if (SHRCamouflagerController.BlocksShape(player, target))
        {
            player.RpcRejectShapeshift();
            return true;
        }
        if (((ExPlayerControl)player).Role == Roles.RoleId.SerialKiller)
        {
            player.RpcRejectShapeshift();
            return true;
        }
        if (((ExPlayerControl)player).GetAbility<SHRBatchRoleAbility>() is { } batch && batch.HandleShape(target)) return true;
        if (((ExPlayerControl)player).GetAbility<SHRMadRaccoonAbility>() is { } raccoon) return raccoon.HandleShape(target);
        var source = GetShapeshiftTrigger(player.PlayerId == target.PlayerId);
        var ability = Find(player, source);
        if (ability == null) return false;
        player.RpcRejectShapeshift();
        if (!CanActivate(player) || target.Data == null || target.Data.Disconnected
            || (target.Data.IsDead && source == SHRAbilityTrigger.Shapeshift)
            || !ability.TryConsumeInput(Time.unscaledTime)) return true;
        Activate(player, ability, source, target);
        if (CanActivate(player))
            SHRPlayerOptions.Send(player, abilityCooldown: ((ExPlayerControl)player).Role is Roles.RoleId.EvilSpeedBooster
                ? SHRPlayerOptions.AbilityCooldown(player) : ability.RemainingCooldown(Time.unscaledTime), resetAbility: true);
        return true;
    }

    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckVanish))]
    public static class PhantomPatch
    {
        public static bool Prefix(PlayerControl __instance) => HandlePhantom(__instance);
    }

    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.HandleRpc))]
    public static class RemotePhantomPatch
    {
        public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] byte callId)
            => (callId != (byte)RpcCalls.CheckVanish && callId != (byte)RpcCalls.StartVanish)
                || HandlePhantom(__instance);
    }

    private static bool HandlePhantom(PlayerControl player)
    {
        if (!IsHostMode) return true;
        var ability = Find(player, SHRAbilityTrigger.Phantom);
        Logger.Debug($"Phantom received player={player.PlayerId} handler={ability != null} allowed={CanActivate(player)}", "SHR.Controls");
        if (ability == null) return true;
        if (!CanRecoverActionInput(player)) return false;
        RunPhantomInput(() => CancelPhantomInput(player),
            () => CanActivate(player) && ability.TryConsumeInput(Time.unscaledTime)
                && Activate(player, ability, SHRAbilityTrigger.Phantom), accepted =>
        {
            if (!CanRecoverActionInput(player)) return;
            ExPlayerControl exPlayer = player;
            float remaining = exPlayer.GetAbility<WaveCannonAbility>()?.SHRController?.InputCooldown
                ?? (exPlayer.GetAbility<PenguinAbility>() is { IsHolding: true } penguin
                ? penguin.SHRAbilityCooldown : exPlayer.GetAbility<CamouflagerAbility>()?.SHRController?.RemainingCooldown
                    ?? exPlayer.GetAbility<SHRBatchRoleAbility>()?.RemainingCooldown
                    ?? exPlayer.GetAbility<SHRCrewActionAbility>()?.Remaining
                    ?? exPlayer.GetAbility<SHRBansheeAbility>()?.Remaining
                    ?? exPlayer.GetAbility<SHRConjurerAbility>()?.Remaining
                    ?? exPlayer.GetAbility<SHRNeutralActionAbility>()?.Remaining
                    ?? exPlayer.GetAbility<SHRBlackHatHackerAbility>()?.Remaining
                    ?? exPlayer.GetAbility<SHRCrewBoostAbility>()?.Remaining
                    ?? exPlayer.GetAbility<SHRRocketAbility>()?.Remaining
                    ?? exPlayer.GetAbility<SHRPusherAbility>()?.Remaining ?? ability.RemainingCooldown(Time.unscaledTime));
            ResetPhantomButton(player, remaining, rejected: !accepted);
        });
        return false;
    }

    internal static void RunPhantomInput(Action cancel, Func<bool> activate, Action<bool> reset)
    {
        bool accepted = false;
        try
        {
            cancel();
            accepted = activate();
        }
        finally { reset(accepted); }
    }

    internal static void WritePhantomCancellation(Action<RoleTypes> write)
    {
        write(RoleTypes.Impostor);
        write(RoleTypes.Phantom);
    }

    private static void CancelPhantomInput(PlayerControl player)
    {
        var client = AmongUsClient.Instance;
        if (player.AmOwner) return;
        int id = client.GetClientIdFromCharacter(player);
        if (id < 0) return;
        var writer = MessageWriter.Get(SendOption.Reliable);
        try
        {
            writer.StartMessage(Tags.GameDataTo);
            writer.Write(client.GameId);
            writer.WritePacked(id);
            WritePhantomCancellation(role =>
            {
                writer.StartMessage((byte)AmongUs.InnerNet.GameDataMessages.GameDataTypes.RpcFlag);
                writer.WritePacked(player.NetId);
                writer.Write((byte)RpcCalls.SetRole);
                new AmongUs.InnerNet.GameDataMessages.RpcSetRoleMessage(player.NetId, role, true).SerializeRpcValues(writer);
                writer.EndMessage();
            });
            writer.EndMessage();
            client.SendOrDisconnect(writer);
            Logger.Debug($"Phantom input cancelled player={player.PlayerId}", "SHR.Controls");
        }
        finally { writer.Recycle(); }
    }

    internal static float PhantomResetCooldown(float remaining, bool rejected)
        => rejected ? Math.Max(0.35f, remaining) : remaining;

    private static bool CanRecoverActionInput(PlayerControl player)
        => IsHostMode && !SHRAntiBlackout.Active && !SHRBalancerMeeting.Active
            && player?.Data != null && !player.Data.IsDead && !player.Data.Disconnected
            && AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started && !AmongUsClient.Instance.IsGameOver
            && MeetingHud.Instance == null && ExileController.Instance == null && HudManager.Instance?.IsIntroDisplayed == false;

    private static void ResetPhantomButton(PlayerControl player, float remaining, bool rejected = false)
    {
        remaining = PhantomResetCooldown(remaining, rejected);
        if (player.AmOwner)
        {
            HudManager.Instance.AbilityButton.SetCoolDown(remaining, Mathf.Max(0.001f, remaining));
            return;
        }
        int clientId = AmongUsClient.Instance.GetClientIdFromCharacter(player);
        if (clientId < 0) return;
        ExPlayerControl exPlayer = player;
        bool completed = exPlayer.GetAbility<SHRTestRoleAbility>()?.PhantomAbilityCompleted == true
            || exPlayer.GetAbility<SHRBatchRoleAbility>()?.Exhausted == true;
        RoleTypes controlRole = exPlayer.GetAbility<SHRNeutralActionAbility>()?.ControlRole
            ?? (completed ? RoleTypes.Impostor : RoleTypes.Phantom);
        SHRPlayerOptions.Send(player, abilityCooldown: remaining,
            killCooldown: SHRKillRequests.RemainingCooldown(player), resetAbility: controlRole == RoleTypes.Phantom, resetKill: true,
            controlRole: controlRole == RoleTypes.Phantom ? null : controlRole);
    }
}
