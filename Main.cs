using System.Reflection;
using HarmonyLib;
using StsLogger = MegaCrit.Sts2.Core.Logging.Logger;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Runs;

namespace Sts2Trade;

/// <summary>
/// Co-op reward trading: swap something you picked up in this room with another player, like for
/// like.
///
/// ARCHITECTURE IN THREE LINES, because getting this wrong desyncs the run:
///   1. Pickups are recorded locally by hooking RelicCmd/PotionCmd/CardPileCmd -- one definition of
///      "what I got here" that covers combat rewards, shop purchases and event prizes alike.
///   2. The offer/decline handshake is an ordinary mod-defined INetMessage. It moves nothing.
///   3. The swap is a mod-defined GameAction enqueued through ActionQueueSynchronizer, so the host
///      orders it and every peer mutates identically inside ExecuteAction.
///
/// Mods really can add both message and action types: MessageTypes.Initialize() and
/// ActionTypes.Initialize() each union their built-in list with
/// ReflectionHelper.GetSubtypesInMods&lt;T&gt;(). But wire IDs come from an ordinal sort of SHORT TYPE
/// NAMES over the combined set, so every peer must load an identical mod set -- which is why the
/// manifest is affects_gameplay: true (the join gate then enforces it) and why every type here is
/// prefixed Sts2Trade.
/// </summary>
[ModInitializer(nameof(Initialize))]
public static class Main
{
    public const string ModId = "Sts2Trade";
    public const string Version = "0.5.1";
    public const string VerifiedAgainstGameVersion = "0.111.1";

    public static StsLogger Logger { get; } = new(ModId, LogType.Generic);

    public static void Initialize()
    {
        try
        {
            foreach (var (ok, error) in new[]
                     {
                         Check(RunAccess.Resolve),
                         Check(RoomAcquisitions.Resolve),
                         Check(Patches.RunLifecycle.Resolve),
                     })
            {
                if (ok) continue;
                Logger.Error($"{ModId} {Version} disabled: {error}. " +
                             $"Verified against game {VerifiedAgainstGameVersion}.");
                return;
            }

            new Harmony(ModId).PatchAll(Assembly.GetExecutingAssembly());
            Logger.Info($"{ModId} {Version} initialised. Trading is offered after fights, in " +
                        "shops and at question mark rooms; never in treasure rooms.");
        }
        catch (Exception ex)
        {
            Logger.Error($"{ModId} failed to initialise: {ex}");
        }
    }

    private delegate bool Resolver(out string? error);

    private static (bool ok, string? error) Check(Resolver resolver)
    {
        bool ok = resolver(out string? error);
        return (ok, error);
    }
}
