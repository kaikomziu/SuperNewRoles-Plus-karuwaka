using AmongUs.GameOptions;
using SuperNewRoles.Events;
using SuperNewRoles.Events.PCEvents;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;

namespace SuperNewRoles.Mode;

public sealed class SHRSafecrackerAbility : AbilityBase
{
    private bool sabotageMode;
    private RoleTypes? lastRole;
    private string notice;
    private float noticeUntil;
    private SafecrackerAbility Safe => Player.GetAbility<SafecrackerAbility>();
    internal RoleTypes ControlRole => RoleFor(Safe?.CanUseVent() == true, sabotageMode && Safe?.CanUseSabo() == true);
    internal static RoleTypes RoleFor(bool vent, bool sabotage) => sabotage ? RoleTypes.Impostor : vent ? RoleTypes.Engineer : RoleTypes.Crewmate;
    internal bool UsesImpostorControls => ControlRole == RoleTypes.Impostor;
    internal string Status => (Safe?.CanUseSabo() == true ? " [" + ModTranslation.GetString(UsesImpostorControls ? "SHR.Safecracker.SabotageMode" : "SHR.Safecracker.TaskMode") + "]" : "")
        + (UnityEngine.Time.unscaledTime < noticeUntil ? "\n" + notice : "");

    internal void NotifyGuard(bool exile)
    {
        notice = ModTranslation.GetString(exile ? "SafecrackerExiledGuardActivated" : "SafecrackerKillGuardActivated");
        noticeUntil = UnityEngine.Time.unscaledTime + 3f;
        SHRRoleNameDisplay.Refresh();
    }

    internal static void AttachIfSupported(ExPlayerControl player)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || player.Role != RoleId.Safecracker || !SHRPlayerOptions.IsVanillaGuest(player.Player)
            || player.GetAbility<SHRSafecrackerAbility>() != null) return;
        player.AttachAbility(new SHRSafecrackerAbility(), new AbilityParentRole(player, player.roleBase));
    }

    public override void AttachToAlls()
    {
        Player.AttachAbility(new SHRAbilityTriggerAbility(SHRAbilityTrigger.Pet, _ => Toggle(), () => Player.IsAlive() && Safe?.CanUseSabo() == true), new AbilityParentAbility(this));
        SubscribeWithAbility(FixedUpdateEvent.Instance, Tick);
        SubscribeWithAbility(TaskCompleteEvent.Instance, data => { if (data.player == Player) lastRole = null; });
        SubscribeWithAbility(WrapUpEvent.Instance, _ => { sabotageMode = false; lastRole = null; });
    }

    private void Toggle()
    {
        if (Safe?.CanUseSabo() != true) return;
        sabotageMode = !sabotageMode;
        lastRole = null;
        Tick();
    }

    private void Tick()
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || AmongUsClient.Instance.GameState != InnerNet.InnerNetClient.GameStates.Started || AmongUsClient.Instance.IsGameOver
            || Player?.Data == null || !Player.IsAlive() || Player.Data.Disconnected || HudManager.Instance?.IsIntroDisplayed != false
            || SHRAntiBlackout.Active || Player.IsWaitingSpawn()) return;
        var role = ControlRole;
        if (role == lastRole) return;
        lastRole = role;
        SHRRoleAssignment.RefreshChangedRole(Player);
    }

    internal static RoleTypes ViewRole(ExPlayerControl viewer, ExPlayerControl subject, RoleTypes fallback)
    {
        if (viewer.GetAbility<SHRSafecrackerAbility>() is not { } ability) return fallback;
        if (viewer == subject) return ability.ControlRole;
        return ability.UsesImpostorControls && subject.IsImpostor() ? RoleTypes.Scientist : fallback;
    }
}
