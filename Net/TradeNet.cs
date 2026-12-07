using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Runs;

namespace Sts2Trade.Net;

/// <summary>
/// THE KEY FINDING THAT MAKES THIS MOD POSSIBLE: a mod can add its own network types, with no
/// Harmony patching at all. `MessageTypes.Initialize()` builds the wire map as
///
///     INetMessageSubtypes.All  +  ReflectionHelper.GetSubtypesInMods&lt;INetMessage&gt;()
///
/// and `ActionTypes.Initialize()` does the same for INetAction. Both run in
/// OneTimeInitialization.ExecuteEssential(), i.e. after mod assemblies are loaded. So simply
/// declaring these types is enough -- they are discovered by reflection.
///
/// THE HAZARD THAT COMES WITH IT: NetTypeCache assigns IDs by sorting the COMBINED list with
/// `string.CompareOrdinal(t1.Name, t2.Name)` -- by short type NAME. Adding a type therefore
/// renumbers the base game's message IDs. That is only safe if every peer computes the identical
/// sorted list, which means:
///   * the manifest MUST stay `affects_gameplay: true`, so the join gate enforces an exact mod
///     match (non-gameplay mods only produce a warning, and a client missing this mod would
///     misread every single message ID);
///   * type names must be unique enough not to collide with another mod's -- List.Sort is
///     unstable, so two types with the same short name could order differently per peer. Hence the
///     Sts2Trade prefix on everything here.
/// Also note the wire ID is a single byte: 51 of 256 are used by the base game.
///
/// WHY THERE ARE TWO MECHANISMS HERE, and this is the heart of the design:
///   * The offer/response handshake is PURE UI. Nothing in the game state changes, so it can be an
///     ordinary message sent peer-to-peer.
///   * The swap itself MUST NOT be a message. Player relics, potions and gold are all hashed into
///     the co-op checksum, and a peer whose hash disagrees is hard-kicked with
///     NetError.StateDivergence and its run abandoned. So the mutation goes through
///     ActionQueueSynchronizer.RequestEnqueue as a GameAction: the host is the single
///     serialisation point, every peer enqueues in the same order, and the state only ever changes
///     inside ExecuteAction -- never in response to local input.
/// </summary>
public struct Sts2TradeOfferMessage : INetMessage, IPacketSerializable
{
    /// <summary>Who the offer is for. Receivers ignore offers aimed at someone else.</summary>
    public ulong targetNetId;

    public ulong offererNetId;
    public byte kind;
    public int index;
    public string itemName;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Info;
    public bool ShouldBuffer => false;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteULong(targetNetId);
        writer.WriteULong(offererNetId);
        writer.WriteByte(kind);
        writer.WriteInt(index);
        writer.WriteString(itemName ?? "");
    }

    public void Deserialize(PacketReader reader)
    {
        targetNetId = reader.ReadULong();
        offererNetId = reader.ReadULong();
        kind = reader.ReadByte();
        index = reader.ReadInt();
        itemName = reader.ReadString();
    }

    public override string ToString() =>
        $"Sts2TradeOfferMessage {offererNetId} -> {targetNetId}: {(TradeKind)kind} '{itemName}' @{index}";
}

/// <summary>A declined or cancelled offer. Cosmetic: it only dismisses the other side's prompt.</summary>
public struct Sts2TradeDeclineMessage : INetMessage, IPacketSerializable
{
    public ulong targetNetId;
    public ulong declinerNetId;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Info;
    public bool ShouldBuffer => false;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteULong(targetNetId);
        writer.WriteULong(declinerNetId);
    }

    public void Deserialize(PacketReader reader)
    {
        targetNetId = reader.ReadULong();
        declinerNetId = reader.ReadULong();
    }

    public override string ToString() =>
        $"Sts2TradeDeclineMessage {declinerNetId} -> {targetNetId}";
}

/// <summary>
/// The replicated swap. Modelled on PickRelicAction / NetPickRelicAction, which is the game's own
/// closest analogue (a local pick that must resolve identically everywhere).
///
/// OwnerId is the ACCEPTING player: that is the only identity the wire carries for free, because
/// NetActionToGameAction resolves the sender and passes just that Player to ToGameAction. Both
/// sides of the trade are therefore serialised explicitly in the payload.
/// </summary>
public class Sts2TradeSwapAction : GameAction
{
    private readonly Player _accepter;
    private readonly TradeItem _offered;
    private readonly TradeItem _returned;

    public override ulong OwnerId => _accepter.NetId;

    /// <summary>
    /// NonCombat: trading is only offered between rooms. A Combat action would be cancelled at the
    /// end of combat, and card piles are a different animal mid-fight.
    /// </summary>
    public override GameActionType ActionType => GameActionType.NonCombat;

    public Sts2TradeSwapAction(Player accepter, TradeItem offered, TradeItem returned)
    {
        _accepter = accepter;
        _offered = offered;
        _returned = returned;
    }

    protected override async Task ExecuteAction()
    {
        try
        {
            var runState = RunAccess.State;
            if (runState is null) { Main.Logger.Error("No run state; trade dropped."); return; }

            var offerer = Find(runState, _offered.OwnerNetId);
            var accepter = Find(runState, _returned.OwnerNetId);

            if (offerer is null || accepter is null)
            {
                Main.Logger.Error($"Trade dropped: could not resolve players " +
                                  $"{_offered.OwnerNetId} / {_returned.OwnerNetId}.");
                return;
            }

            await TradeItem.Swap(runState, offerer, _offered, accepter, _returned);

            // UI only, so it is safe to do from inside the action: this is what clears the
            // offerer's "waiting for them to put something up" notice.
            Ui.TradeDialogs.CloseAll();
        }
        catch (Exception ex)
        {
            // A throw in here would stall the action queue for everyone.
            Main.Logger.Error($"Trade action failed: {ex}");
        }
    }

    private static Player? Find(IRunState runState, ulong netId) =>
        runState.Players.FirstOrDefault(p => p.NetId == netId);

    public override INetAction ToNetAction() => new NetSts2TradeSwapAction
    {
        offeredOwner = _offered.OwnerNetId,
        offeredKind = (byte)_offered.Kind,
        offeredIndex = _offered.Index,
        offeredName = _offered.ExpectedName,
        returnedOwner = _returned.OwnerNetId,
        returnedKind = (byte)_returned.Kind,
        returnedIndex = _returned.Index,
        returnedName = _returned.ExpectedName,
    };

    public override string ToString() => $"Sts2TradeSwapAction {_offered} <-> {_returned}";
}

public struct NetSts2TradeSwapAction : INetAction, IPacketSerializable
{
    public ulong offeredOwner;
    public byte offeredKind;
    public int offeredIndex;
    public string offeredName;

    public ulong returnedOwner;
    public byte returnedKind;
    public int returnedIndex;
    public string returnedName;

    public GameAction ToGameAction(Player player) => new Sts2TradeSwapAction(
        player,
        new TradeItem(offeredOwner, (TradeKind)offeredKind, offeredIndex, offeredName),
        new TradeItem(returnedOwner, (TradeKind)returnedKind, returnedIndex, returnedName));

    public void Serialize(PacketWriter writer)
    {
        writer.WriteULong(offeredOwner);
        writer.WriteByte(offeredKind);
        writer.WriteInt(offeredIndex);
        writer.WriteString(offeredName ?? "");
        writer.WriteULong(returnedOwner);
        writer.WriteByte(returnedKind);
        writer.WriteInt(returnedIndex);
        writer.WriteString(returnedName ?? "");
    }

    public void Deserialize(PacketReader reader)
    {
        offeredOwner = reader.ReadULong();
        offeredKind = reader.ReadByte();
        offeredIndex = reader.ReadInt();
        offeredName = reader.ReadString();
        returnedOwner = reader.ReadULong();
        returnedKind = reader.ReadByte();
        returnedIndex = reader.ReadInt();
        returnedName = reader.ReadString();
    }

    public override string ToString() =>
        $"NetSts2TradeSwapAction {(TradeKind)offeredKind} '{offeredName}'@{offeredIndex}" +
        $"({offeredOwner}) <-> '{returnedName}'@{returnedIndex}({returnedOwner})";
}
