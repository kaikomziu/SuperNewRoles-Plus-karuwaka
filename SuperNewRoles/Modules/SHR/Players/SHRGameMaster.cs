using AmongUs.GameOptions;
using HarmonyLib;
using SuperNewRoles.Modules;

namespace SuperNewRoles.Mode;

/// <summary>
/// GM（TOH系と同じ観戦GM）。オンにすると、ホストは配役から外れて開始時から幽霊になり、試合を観戦する。
/// settings.txt の HostIsGM=on か、ロビーで /gm で切り替える。SHR モードのホストだけ。
/// </summary>
internal static class SHRGameMaster
{
    private static bool? toggled;

    internal static bool Enabled => toggled ?? SHRUserFiles.GetBool("HostIsGM", false);

    internal static bool Active => Enabled && AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost
        && ModeManager.IsMode(ModeId.SuperHostRoles);

    internal static string Toggle(string argument)
    {
        string a = (argument ?? "").Trim().ToLowerInvariant();
        toggled = a is "on" or "オン" ? true : a is "off" or "オフ" ? false : !Enabled;
        return Enabled
            ? "GM をオンにしました。次の試合から、ホストは役職なしで始まり、開始演出のあとに退場して観戦します。"
            : "GM をオフにしました。次の試合から、ホストも普通に参加します。";
    }

    // 配役の前にホストを死亡扱いにして、バニラの配役（インポスター抽選など）から外す
    [HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles))]
    [HarmonyPriority(Priority.First)]
    public static class ExcludeHostPatch
    {
        public static void Prefix()
        {
            if (!Active || PlayerControl.LocalPlayer?.Data == null) return;
            PlayerControl.LocalPlayer.Data.IsDead = true;
            Logger.Info("GM: ホストを配役から外します", "SHR.GM");
        }
    }

    // 配役が終わったら、ホストを生きたクルーメイトに戻す。
    // 開始時から幽霊にすると開始演出や SHR の処理が壊れて暗転するので、EHR と同じく
    // 「普通のクルーとして開始演出を通し、そのあと死体なしで退場させる」方式にする。
    [HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles))]
    [HarmonyPriority(Priority.Last)]
    public static class RestoreHostPatch
    {
        public static void Postfix()
        {
            if (!Active) return;
            var host = PlayerControl.LocalPlayer;
            if (host?.Data == null) return;
            host.Data.IsDead = false;
            ExPlayerControl ex = host;
            if (ex != null && (ex.roleBase == null || ex.Role == SuperNewRoles.Roles.RoleId.None))
                ex.SetRole(SuperNewRoles.Roles.RoleId.Crewmate);
            if (host.Data.Role == null || host.Data.Role.Role != RoleTypes.Crewmate)
                host.RpcSetRole(RoleTypes.Crewmate, true);
            host.Data.MarkDirty();
            pendingExit = true;
            Logger.Info("GM: ホストをクルーとして開始します（演出のあとに退場）", "SHR.GM");
        }
    }

    private static bool pendingExit;

    // 開始演出が終わったら、ホストを死体なしで退場（追放扱い）させる。
    // ホストの開始演出の終わりが取れないことがあるので、毎フレーム「演出が消えたか」を見て判断する
    private static float exitAt = -1f;

    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    public static class ExitAfterIntroPatch
    {
        public static void Postfix()
        {
            if (!pendingExit) return;
            if (!Active || AmongUsClient.Instance.GameState != InnerNet.InnerNetClient.GameStates.Started) { pendingExit = false; exitAt = -1f; return; }
            if (IntroCutscene.Instance != null || ShipStatus.Instance == null) { exitAt = -1f; return; }
            if (exitAt < 0f) { exitAt = UnityEngine.Time.unscaledTime + 1.5f; return; }
            if (UnityEngine.Time.unscaledTime < exitAt) return;
            pendingExit = false;
            exitAt = -1f;
            var host = PlayerControl.LocalPlayer;
            if (host?.Data == null || host.Data.IsDead) return;
            var client = AmongUsClient.Instance;
            var writer = client.StartRpcImmediately(host.NetId, (byte)RpcCalls.Exiled, Hazel.SendOption.Reliable, -1);
            client.FinishRpcImmediately(writer);
            host.Exiled();
            FinalStatusManager.SetFinalStatus(host, FinalStatus.Exiled);
            Logger.Info("GM: ホストを退場させました", "SHR.GM");
        }
    }
}
