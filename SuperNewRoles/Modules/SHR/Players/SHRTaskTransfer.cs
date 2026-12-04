using System.Linq;
using AmongUs.InnerNet.GameDataMessages;
using InnerNet;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SuperNewRoles.Modules;

namespace SuperNewRoles.Mode;

internal static class SHRTaskTransfer
{
    private sealed record Snapshot(byte[] Types, bool[] Complete);
    private static Snapshot Capture(ExPlayerControl player)
    {
        var tasks = player.Data.Tasks?.ToArray() ?? System.Array.Empty<NetworkedPlayerInfo.TaskInfo>();
        return new(tasks.Select(task => task.TypeId).ToArray(), tasks.Select(task => task.Complete).ToArray());
    }

    internal static void Swap(ExPlayerControl first, ExPlayerControl second)
    {
        if (AmongUsClient.Instance?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles) || first?.Data == null || second?.Data == null) return;
        var firstTasks = Capture(first);
        var secondTasks = Capture(second);
        Apply(first, secondTasks);
        Apply(second, firstTasks);
    }

    private static void Apply(ExPlayerControl player, Snapshot tasks)
    {
        player.Data.RpcSetTasks(new Il2CppStructArray<byte>(tasks.Types));
        for (int i = 0; i < tasks.Complete.Length; i++)
            if (tasks.Complete[i]) player.Player.RpcCompleteTask((uint)i);
    }

    internal static void SendInitialTasks(PlayerControl player)
    {
        var client = AmongUsClient.Instance;
        if (client?.AmHost != true || !ModeManager.IsMode(ModeId.SuperHostRoles)
            || !SHRPlayerOptions.IsVanillaGuest(player)) return;
        ExPlayerControl ex = player;
        if (!ex.IsTaskTriggerRole() && !ex.IsCountTask()) return;
        SendExistingTasks(player, "initial intro synchronization");
    }

    private static void SendExistingTasks(PlayerControl player, string reason)
    {
        var client = AmongUsClient.Instance;
        var tasks = Capture(player);
        if (tasks.Types.Length == 0) return;
        int id = client.GetClientIdFromCharacter(player);
        if (id < 0) return;
        using var batch = new SHRGameDataBatch(client, id);
        batch.Add(writer =>
        {
            writer.StartMessage((byte)GameDataTypes.RpcFlag);
            writer.WritePacked(player.Data.NetId);
            writer.Write((byte)RpcCalls.SetTasks);
            new RpcSetTasksMessage(player.Data.NetId, new Il2CppStructArray<byte>(tasks.Types)).SerializeRpcValues(writer);
            writer.EndMessage();
        });
        for (int i = 0; i < tasks.Complete.Length; i++)
        {
            if (!tasks.Complete[i]) continue;
            uint taskId = (uint)i;
            batch.Add(writer =>
            {
                writer.StartMessage((byte)GameDataTypes.RpcFlag);
                writer.WritePacked(player.NetId);
                writer.Write((byte)RpcCalls.CompleteTask);
                new RpcCompleteTaskMessage(player.NetId, taskId).SerializeRpcValues(writer);
                writer.EndMessage();
            });
        }
        Logger.Info($"Sent existing tasks player={player.PlayerId} tasks={tasks.Types.Length} complete={tasks.Complete.Count(complete => complete)} reason={reason}", "SHR.Tasks");
    }
}
