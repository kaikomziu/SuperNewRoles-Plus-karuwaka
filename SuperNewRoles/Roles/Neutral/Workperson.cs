using System;
using System.Collections.Generic;
using AmongUs.GameOptions;
using SuperNewRoles.CustomOptions;
using SuperNewRoles.Events.PCEvents;
using SuperNewRoles.Modules;
using SuperNewRoles.Patches;
using SuperNewRoles.Roles.Ability;
using UnityEngine;

namespace SuperNewRoles.Roles.Neutral;

class Workperson : RoleBase<Workperson>
{
    public override RoleId Role { get; } = RoleId.Workperson;
    public override Color32 RoleColor { get; } = new(210, 180, 140, byte.MaxValue);
    public override List<Func<AbilityBase>> Abilities { get; } = [() => new CustomTaskAbility(
        isTaskTrigger: () => true,
        countsForCrewWin: () => false,
        requiredTaskCount: () => WorkpersonUseCustomTaskSetting ? WorkpersonTaskData.Total : null,
        taskOptions: () => WorkpersonUseCustomTaskSetting ? WorkpersonTaskData : null
    ),
    () => new WorkpersonAbility(WorkpersonNeedAliveToWin),
    () => new CustomVentAbility(
        canUseVent: () => WorkpersonCanUseVent
    )];

    public override QuoteMod QuoteMod { get; } = QuoteMod.SuperNewRoles;
    public override RoleTypes IntroSoundType { get; } = RoleTypes.Crewmate;
    public override short IntroNum { get; } = 1;

    public override AssignedTeamType AssignedTeam { get; } = AssignedTeamType.Neutral;
    public override WinnerTeamType WinnerTeam { get; } = WinnerTeamType.Neutral;
    public override TeamTag TeamTag { get; } = TeamTag.Neutral;
    public override RoleTag[] RoleTags { get; } = [];
    public override RoleOptionMenuType OptionTeam { get; } = RoleOptionMenuType.Neutral;
    public override RoleId[] RelatedRoleIds { get; } = [];

    [CustomOptionBool("WorkpersonNeedAliveToWin", false)]
    public static bool WorkpersonNeedAliveToWin;
    [CustomOptionBool("WorkpersonUseCustomTaskSetting", true)]
    public static bool WorkpersonUseCustomTaskSetting;
    [CustomOptionTask("WorkpersonTask", 8, 8, 8, parentFieldName: nameof(WorkpersonUseCustomTaskSetting))]
    public static TaskOptionData WorkpersonTaskData;
    [CustomOptionBool("WorkpersonCanUseVent", false, translationName: "CanUseVent")]
    public static bool WorkpersonCanUseVent;
}
public class WorkpersonAbility : AbilityBase
{
    private bool _needAliveToWin { get; }
    public WorkpersonAbility(bool needAliveToWin)
    {
        _needAliveToWin = needAliveToWin;
    }
    public override void AttachToLocalPlayer()
    {
        if (Mode.ModeManager.IsMode(ModeId.SuperHostRoles)) return;
        SubscribeWithAbility(TaskCompleteEvent.Instance, OnTaskComplete);
    }
    public override void AttachToAlls()
    {
        if (Mode.ModeManager.IsMode(ModeId.SuperHostRoles) && AmongUsClient.Instance?.AmHost == true)
            SubscribeWithAbility(TaskCompleteEvent.Instance, OnTaskComplete);
    }
    private void OnTaskComplete(TaskCompleteEventData data)
    {
        if (data.player != Player.Player) return;
        if (Player.IsTaskComplete())
        {
            if (_needAliveToWin && !Player.IsAlive()) return;
            EndGamer.RpcEndGameWithWinner(CustomGameOverReason.WorkpersonWin, WinType.SingleNeutral, [Player], Workperson.Instance.RoleColor, "Workperson", string.Empty);
        }
    }
}
