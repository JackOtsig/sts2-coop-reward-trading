using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Sts2Trade;

/// <summary>
/// Records what the LOCAL player picked up in the room they are standing in.
///
/// WHY HOOK THE Cmds AND NOT THE REWARD SCREENS. Rewards, shop purchases and event prizes all take
/// different routes: post-combat uses RewardsSet, the shop uses MerchantInventory and never touches
/// RewardsSet at all, and events call RewardsCmd.OfferCustom. But every one of them funnels through
/// RelicCmd.Obtain / PotionCmd.TryToProcure / CardPileCmd.Add in the end. Hooking those three gives
/// one uniform definition of "what I got here" that covers all three cases at once -- and needs no
/// reward-screen surgery, which is what makes the two-alternative cap irrelevant to this mod.
///
/// WHY MODEL IDS AND NOT INDICES. Inventory indices shift as things are gained and lost, so a
/// remembered index goes stale. An entry records only "I gained a relic with this model id in this
/// room"; the live index is looked up at the moment a trade is offered.
///
/// WHICH ROOM (fixed in 0.2.0). 0.1.0 keyed entries by AbstractRoom.Id, which is NOT unique:
/// RunState.NextRoomId resets to 0 at every new map node (AddVisitedMapCoord), so it is the
/// room's index within its node and nearly always 0. Entries therefore never went stale, and
/// a relic from Neow still counted as "picked up this room" in the next fight. Rooms are now told apart by the room OBJECT: each entered room is a
/// fresh AbstractRoom, and a ConditionalWeakTable gives each one a stable serial.
///
/// This is LOCAL bookkeeping only. It is never networked and never affects game state, so it
/// cannot desync anything -- each player only ever offers from their own list.
/// </summary>
public static class RoomAcquisitions
{
    private readonly record struct Entry(int RoomSerial, TradeKind Kind, string ModelId);

    private static readonly List<Entry> _entries = new();

    private sealed class Serial { public int Value; }
    private static readonly ConditionalWeakTable<AbstractRoom, Serial> _serials = new();
    private static int _nextSerial;

    /// <summary>A number unique to this room instance for the rest of the session.</summary>
    private static int SerialOf(AbstractRoom room) =>
        _serials.GetValue(room, _ => new Serial { Value = ++_nextSerial }).Value;

    /// <summary>Rooms where trading is allowed at all.</summary>
    public static bool IsTradeableRoom(AbstractRoom? room) => room switch
    {
        null => false,
        // Ancients (Neow and the act openers) are not "a question mark room that gives a reward";
        // boons can't be traded (0.2.0).
        EventRoom { CanonicalEvent: AncientEventModel } => false,
        _ => room.RoomType switch
        {
            RoomType.Monster or RoomType.Elite or RoomType.Boss => true,
            RoomType.Shop => true,
            RoomType.Event => true,
            // Chest rooms are excluded: players are meant to plan those together.
            _ => false,
        },
    };

    public static AbstractRoom? CurrentRoom => RunAccess.State?.CurrentRoom;

    /// <summary>Mid-fight trades were never meant to happen, and 0.1.0 didn't stop them.</summary>
    public static bool InCombat => CombatManager.Instance is { IsInProgress: true };

    /// <summary>With "anything, anywhere" on, every room counts: only a fight stops a trade.</summary>
    public static bool CanTradeHere =>
        !InCombat && (ModMenuPage.TradeAnything ? CurrentRoom is not null : IsTradeableRoom(CurrentRoom));

    internal static bool Resolve(out string? error)
    {
        foreach (var (method, name) in new (System.Reflection.MethodBase?, string)[]
                 {
                     (AccessTools.Method(typeof(RelicCmd), nameof(RelicCmd.Obtain),
                          new[] { typeof(RelicModel), typeof(Player), typeof(int) }),
                      "RelicCmd.Obtain(RelicModel, Player, int)"),
                     (AccessTools.Method(typeof(PotionCmd), nameof(PotionCmd.TryToProcure),
                          new[] { typeof(PotionModel), typeof(Player), typeof(int) }),
                      "PotionCmd.TryToProcure(PotionModel, Player, int)"),
                     (AccessTools.Method(typeof(CardPileCmd), nameof(CardPileCmd.Add),
                          new[] { typeof(CardModel), typeof(PileType), typeof(CardPilePosition),
                                  typeof(AbstractModel), typeof(bool) }),
                      "CardPileCmd.Add(CardModel, PileType, CardPilePosition, AbstractModel, bool)"),
                 })
        {
            if (method is null) { error = $"{name} not found"; return false; }
        }

        error = null;
        return true;
    }

    private static void Record(TradeKind kind, AbstractModel? model, Player? player)
    {
        try
        {
            if (model is null || player is null) return;

            var state = RunAccess.State;
            if (state is null) return;

            // Only the local player's own pickups: this list is what *you* can offer.
            if (!LocalContext.IsMe(player)) return;

            var room = state.CurrentRoom;
            if (room is null || !IsTradeableRoom(room)) return;

            int serial = SerialOf(room);
            _entries.Add(new Entry(serial, kind, model.Id.ToString()));
            Main.Logger.Info($"Tradeable this room: {kind} {model.Id} (room #{serial}, {room.RoomType}).");
        }
        catch (Exception ex)
        {
            Main.Logger.Warn($"Could not record a {kind} pickup: {ex.Message}");
        }
    }

    /// <summary>
    /// Everything you gained in this room that you still actually hold, as live inventory slots, minus
    /// what your settings leave out. Resolving late means a traded-away or used item simply stops being
    /// offerable, and a changed setting counts straight away. With "anything, anywhere" on, it's everything you
    /// hold instead, outside a fight. <paramref name="answering"/> is the same for an answer to an offer: whoever
    /// is offered something may give back anything of theirs, so long as it's the same kind.
    /// </summary>
    public static List<TradeItem> Offerable(Player me, bool ignoreSettings = false, bool answering = false)
    {
        var result = new List<TradeItem>();

        if (ModMenuPage.TradeAnything || answering)
        {
            if (InCombat || CurrentRoom is null) return result;
            foreach (var kind in new[] { TradeKind.Relic, TradeKind.Potion, TradeKind.Card })
            {
                if (!ignoreSettings && !ModMenuPage.Trades(kind)) continue;
                for (int i = 0; i < SlotCount(me, kind); i++)
                    if (TradeItem.NameAt(me, kind, i) is { Length: > 0 } id)      // "" is an empty potion slot
                        result.Add(new TradeItem(me.NetId, kind, i, id));
            }
            return result;
        }

        var room = CurrentRoom;
        if (room is null || !IsTradeableRoom(room)) return result;
        int serial = SerialOf(room);

        var used = new HashSet<(TradeKind, int)>();

        foreach (var entry in _entries.Where(e => e.RoomSerial == serial &&
                                                  (ignoreSettings || ModMenuPage.Wants(e.Kind, room))))
        {
            int count = SlotCount(me, entry.Kind);
            for (int i = 0; i < count; i++)
            {
                if (used.Contains((entry.Kind, i))) continue;
                if (TradeItem.NameAt(me, entry.Kind, i) != entry.ModelId) continue;

                used.Add((entry.Kind, i));
                result.Add(new TradeItem(me.NetId, entry.Kind, i, entry.ModelId));
                break;
            }
        }

        return result;
    }

    private static int SlotCount(Player player, TradeKind kind) => kind switch
    {
        TradeKind.Relic => player.Relics.Count,
        TradeKind.Potion => player.PotionSlots.Count,
        TradeKind.Card => player.Deck.Cards.Count,
        _ => 0,
    };

    /// <summary>Drop bookkeeping for rooms that are no longer current, so it cannot grow forever.</summary>
    public static void Prune()
    {
        if (CurrentRoom is not { } room) { _entries.Clear(); return; }
        int serial = SerialOf(room);
        _entries.RemoveAll(e => e.RoomSerial != serial);
    }

    public static void Reset() => _entries.Clear();

    // ------------------------------------------------------------------ the three recorders

    [HarmonyPatch]
    internal static class Recorders
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(RelicCmd), nameof(RelicCmd.Obtain),
            new[] { typeof(RelicModel), typeof(Player), typeof(int) })]
        private static void AfterRelicObtained(RelicModel relic, Player player) =>
            Record(TradeKind.Relic, relic, player);

        [HarmonyPostfix]
        [HarmonyPatch(typeof(PotionCmd), nameof(PotionCmd.TryToProcure),
            new[] { typeof(PotionModel), typeof(Player), typeof(int) })]
        private static void AfterPotionProcured(PotionModel potion, Player player) =>
            Record(TradeKind.Potion, potion, player);

        /// <summary>
        /// Only deck additions count. CardPileCmd.Add also moves cards between combat piles, which
        /// has nothing to do with acquiring one.
        /// </summary>
        [HarmonyPostfix]
        [HarmonyPatch(typeof(CardPileCmd), nameof(CardPileCmd.Add),
            new[] { typeof(CardModel), typeof(PileType), typeof(CardPilePosition),
                    typeof(AbstractModel), typeof(bool) })]
        private static void AfterCardAdded(CardModel card, PileType newPileType)
        {
            if (newPileType != PileType.Deck) return;
            Record(TradeKind.Card, card, card.Owner);
        }
    }
}
