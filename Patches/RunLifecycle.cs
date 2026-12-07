using HarmonyLib;
using MegaCrit.Sts2.Core.Runs;

namespace Sts2Trade.Patches;

/// <summary>
/// Attaches and detaches the trade message handlers around a run, and keeps the per-room pickup
/// list from growing forever.
///
/// RunManager.Launch() is the point at which NetService is live and the run is about to start --
/// it is where the game itself raises RunStarted.
/// </summary>
[HarmonyPatch]
internal static class RunLifecycle
{
    internal static bool Resolve(out string? error)
    {
        foreach (var (method, name) in new (System.Reflection.MethodBase?, string)[]
                 {
                     (AccessTools.Method(typeof(RunManager), nameof(RunManager.Launch)),
                      "RunManager.Launch"),
                     (AccessTools.Method(typeof(RunManager), nameof(RunManager.EnterRoom)),
                      "RunManager.EnterRoom"),
                 })
        {
            if (method is null) { error = $"{name} not found"; return false; }
        }

        error = null;
        return true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(RunManager), nameof(RunManager.Launch))]
    private static void AfterLaunch()
    {
        try
        {
            RoomAcquisitions.Reset();
            TradeSession.Attach();
            Ui.TradeButton.Start();
        }
        catch (Exception ex) { Main.Logger.Error($"Could not attach to the run: {ex}"); }
    }

    /// <summary>Changing rooms ends any trade in progress and drops the old pickup list.</summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(RunManager), nameof(RunManager.EnterRoom))]
    private static void AfterEnterRoom()
    {
        try
        {
            Ui.TradeDialogs.CloseAll();
            RoomAcquisitions.Prune();
        }
        catch (Exception ex) { Main.Logger.Warn($"Room change cleanup failed: {ex.Message}"); }
    }
}
