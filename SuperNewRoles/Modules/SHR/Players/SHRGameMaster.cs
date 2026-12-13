using System.Collections.Generic;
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

    // 観戦する人（GM のホスト＋ /spec の人）
    private static List<PlayerControl> Watchers()
    {
        var list = SHRSpectators.Targets();
        if (Active && PlayerControl.LocalPlayer?.Data != null) list.Insert(0, PlayerControl.LocalPlayer);
        return list;
    }

    private static readonly List<byte> pending = new();

    // 配役の前に観戦する人を死亡扱いにして、バニラの配役（インポスター抽選など）から外す
    [HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles))]
    [HarmonyPriority(Priority.First)]
    public static class ExcludeHostPatch
    {
        public static void Prefix()
        {
            pending.Clear();
            foreach (var p in Watchers())
            {
                p.Data.IsDead = true;
                pending.Add(p.PlayerId);
            }
            if (pending.Count > 0) Logger.Info($"GM/観戦: {pending.Count}人を配役から外します", "SHR.GM");
        }
    }

    // 配役が終わったら、生きたクルーメイトに戻す。
    // 開始時から幽霊にすると開始演出や SHR の処理が壊れて暗転するので、EHR と同じく
    // 「普通のクルーとして開始演出を通し、そのあと死体なしで退場させる」方式にする。
    [HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles))]
    [HarmonyPriority(Priority.Last)]
    public static class RestoreHostPatch
    {
        public static void Postfix()
        {
            foreach (byte id in pending)
            {
                var p = GameData.Instance.GetPlayerById(id)?.Object;
                if (p?.Data == null) continue;
                p.Data.IsDead = false;
                ExPlayerControl ex = p;
                if (ex != null && (ex.roleBase == null || ex.Role == SuperNewRoles.Roles.RoleId.None))
                    ex.SetRole(SuperNewRoles.Roles.RoleId.Crewmate);
                if (p.Data.Role == null || p.Data.Role.Role != RoleTypes.Crewmate)
                    p.RpcSetRole(RoleTypes.Crewmate, true);
                p.Data.MarkDirty();
            }
            pendingExit = pending.Count > 0;
            // 他の人の開始演出（約8秒）が終わるまで待つ。演出中に退場させると、相手の画面が暗転したまま戻らない
            notBefore = UnityEngine.Time.unscaledTime + 12f;
        }
    }

    private static bool pendingExit;

    // 開始演出が終わったら、死体なしで退場（追放扱い）させる。
    // 開始演出の終わりが取れないことがあるので、毎フレーム「演出が消えたか」を見て判断する
    private static float exitAt = -1f;
    private static float notBefore;

    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    public static class ExitAfterIntroPatch
    {
        public static void Postfix()
        {
            if (!pendingExit) return;
            var client = AmongUsClient.Instance;
            if (client == null || !client.AmHost || client.GameState != InnerNet.InnerNetClient.GameStates.Started) { pendingExit = false; exitAt = -1f; return; }
            if (IntroCutscene.Instance != null || ShipStatus.Instance == null) { exitAt = -1f; return; }
            if (exitAt < 0f) { exitAt = UnityEngine.Time.unscaledTime + 1.5f; return; }
            if (UnityEngine.Time.unscaledTime < exitAt || UnityEngine.Time.unscaledTime < notBefore) return;
            pendingExit = false;
            exitAt = -1f;
            foreach (byte id in pending)
            {
                var p = GameData.Instance.GetPlayerById(id)?.Object;
                if (p?.Data == null || p.Data.IsDead || p.Data.Disconnected) continue;
                var writer = client.StartRpcImmediately(p.NetId, (byte)RpcCalls.Exiled, Hazel.SendOption.Reliable, -1);
                client.FinishRpcImmediately(writer);
                p.Exiled();
                FinalStatusManager.SetFinalStatus(p, FinalStatus.Exiled);
            }
            Logger.Info($"GM/観戦: {pending.Count}人を退場させました", "SHR.GM");
            pending.Clear();
        }
    }
}
