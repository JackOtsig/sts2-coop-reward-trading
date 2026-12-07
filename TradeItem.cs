using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Sts2Trade;

public enum TradeKind : byte
{
    Card = 0,
    Relic = 1,
    Potion = 2,
}

/// <summary>
/// One side of a trade, described in a way every peer can resolve identically.
///
/// WHY AN INDEX AND NOT A REFERENCE: the swap runs inside a replicated GameAction, so every peer
/// executes it against its own object graph. Object references and even ModelIds are not enough
/// (a player can hold two of the same relic), so an item is addressed as
/// "owner NetId + which slot of that owner's inventory".
///
/// <see cref="ExpectedName"/> is carried purely as a consistency check: if the slot no longer holds
/// what the offer described, every peer sees the same mismatch and every peer aborts. That is safe
/// precisely because the check is made from replicated data, not local state.
/// </summary>
public struct TradeItem
{
    public ulong OwnerNetId;
    public TradeKind Kind;
    public int Index;
    public string ExpectedName;

    public TradeItem(ulong ownerNetId, TradeKind kind, int index, string expectedName)
    {
        OwnerNetId = ownerNetId;
        Kind = kind;
        Index = index;
        ExpectedName = expectedName ?? "";
    }

    public override string ToString() => $"{Kind} '{ExpectedName}' (slot {Index} of {OwnerNetId})";

    // ------------------------------------------------------------------ reading

    /// <summary>The display name of whatever currently occupies this slot, or null if empty.</summary>
    public static string? NameAt(Player player, TradeKind kind, int index)
    {
        try
        {
            switch (kind)
            {
                case TradeKind.Relic:
                    return index >= 0 && index < player.Relics.Count
                        ? Describe(player.Relics[index]) : null;

                case TradeKind.Potion:
                    return index >= 0 && index < player.PotionSlots.Count
                        ? Describe(player.PotionSlots[index]) : null;

                case TradeKind.Card:
                    return index >= 0 && index < player.Deck.Cards.Count
                        ? Describe(player.Deck.Cards[index]) : null;
            }
        }
        catch (Exception ex)
        {
            Main.Logger.Warn($"Could not read {kind} slot {index}: {ex.Message}");
        }
        return null;
    }

    /// <summary>
    /// The item's name in THIS player's language, for display only. Resolved locally from the
    /// owner + slot (every peer has the run state), so a Chinese player sees the Chinese name even
    /// when the offer came from an English one. <see cref="ExpectedName"/> (the model id) stays
    /// what goes over the wire and what the swap checks. Falls back to the id if the slot no
    /// longer holds the item or the lookup fails.
    /// </summary>
    public readonly string DisplayName()
    {
        try
        {
            ulong ownerId = OwnerNetId;
            var owner = RunAccess.State?.Players.FirstOrDefault(p => p.NetId == ownerId);
            if (owner is null || NameAt(owner, Kind, Index) != ExpectedName) return ExpectedName;
            string? title = Kind switch
            {
                TradeKind.Relic => owner.Relics[Index].Title.GetFormattedText(),
                TradeKind.Potion => owner.PotionSlots[Index]?.Title.GetFormattedText(),
                TradeKind.Card => owner.Deck.Cards[Index].Title,
                _ => null,
            };
            return string.IsNullOrWhiteSpace(title) ? ExpectedName : title;
        }
        catch
        {
            return ExpectedName;
        }
    }

    /// <summary>
    /// A stable identifier for an item. Deliberately the model id and not a localised name: this is
    /// compared across peers, and LocString lookups can differ by language (and throw on a missing
    /// key, which is what crashed an early Ancient Reroll build).
    /// </summary>
    public static string Describe(AbstractModel? model) => model is null ? "" : model.Id.ToString();

    // ------------------------------------------------------------------ the swap

    /// <summary>
    /// Perform the two-way swap. Called ONLY from the replicated action, never from local input.
    ///
    /// Both items are removed before either is granted. That ordering matters: in a potion-for-
    /// potion trade with full belts, granting first would hit
    /// PotionProcureFailureReason.TooFull and silently destroy a potion.
    /// </summary>
    public static async Task Swap(IRunState runState, Player a, TradeItem itemA,
                                  Player b, TradeItem itemB)
    {
        if (itemA.Kind != itemB.Kind)
        {
            Main.Logger.Error($"Refusing a mismatched trade: {itemA.Kind} for {itemB.Kind}.");
            return;
        }

        // Validate from replicated data, so every peer reaches the same verdict.
        string? liveA = NameAt(a, itemA.Kind, itemA.Index);
        string? liveB = NameAt(b, itemB.Kind, itemB.Index);

        if (liveA != itemA.ExpectedName || liveB != itemB.ExpectedName)
        {
            Main.Logger.Error($"Aborting trade: slots moved since the offer. " +
                              $"Expected [{itemA.ExpectedName} / {itemB.ExpectedName}], " +
                              $"found [{liveA ?? "empty"} / {liveB ?? "empty"}].");
            return;
        }

        Main.Logger.Info($"Trading {itemA} <-> {itemB}.");

        switch (itemA.Kind)
        {
            case TradeKind.Relic: await SwapRelics(a, itemA.Index, b, itemB.Index); break;
            case TradeKind.Potion: await SwapPotions(a, itemA.Index, b, itemB.Index); break;
            case TradeKind.Card: await SwapCards(runState, a, itemA.Index, b, itemB.Index); break;
        }

        Main.Logger.Info("Trade applied.");
    }

    /// <summary>
    /// RelicModel.Owner THROWS when reassigned ("Cannot move relic from one owner to another"), and
    /// RelicCmd.Remove does not clear it. So a relic cannot be handed over -- it has to be destroyed
    /// and rebuilt. Round-tripping through SerializableRelic preserves stack count and status, which
    /// a fresh ModelDb lookup would lose.
    /// </summary>
    private static async Task SwapRelics(Player a, int indexA, Player b, int indexB)
    {
        var relicA = a.Relics[indexA];
        var relicB = b.Relics[indexB];

        SerializableRelic saveA = relicA.ToSerializable();
        SerializableRelic saveB = relicB.ToSerializable();

        await RelicCmd.Remove(relicA);
        await RelicCmd.Remove(relicB);

        // Through RelicCmd, never AddRelicInternal: the Cmd fires AfterObtained, which other
        // relics and powers listen to. Skipping a hook on one peer diverges that peer.
        await RelicCmd.Obtain(RelicModel.FromSerializable(saveA), b);
        await RelicCmd.Obtain(RelicModel.FromSerializable(saveB), a);
    }

    /// <summary>
    /// PotionModel.Owner has the same reassignment lock as relics, so potions are likewise
    /// destroy-and-rebuild. Both are discarded first so neither belt is full when it is refilled.
    /// </summary>
    private static async Task SwapPotions(Player a, int indexA, Player b, int indexB)
    {
        var potionA = a.PotionSlots[indexA];
        var potionB = b.PotionSlots[indexB];
        if (potionA is null || potionB is null)
        {
            Main.Logger.Error("Aborting potion trade: one of the slots is empty.");
            return;
        }

        SerializablePotion saveA = potionA.ToSerializable(indexA);
        SerializablePotion saveB = potionB.ToSerializable(indexB);

        await PotionCmd.Discard(potionA);
        await PotionCmd.Discard(potionB);

        await Procure(saveA, b);
        await Procure(saveB, a);

        static async Task Procure(SerializablePotion save, Player target)
        {
            var result = await PotionCmd.TryToProcure(PotionModel.FromSerializable(save), target);
            if (result is null || result.success) return;

            // Deterministic on every peer: belt contents and MaxPotionCount are both hashed.
            Main.Logger.Warn($"Player {target.NetId} could not take the potion " +
                             $"({result.failureReason}); it is lost.");
        }
    }

    /// <summary>
    /// Cards are the one item the game lets you re-own -- CardModel.Owner permits being set to null,
    /// and RunState.RemoveCard does exactly that. Even so this goes the serialize route, which is
    /// the path the game's own SyncWithSerializedPlayer uses, because it avoids touching Owner at
    /// all and carries upgrades and modifications across.
    /// </summary>
    private static async Task SwapCards(IRunState runState, Player a, int indexA,
                                        Player b, int indexB)
    {
        var cardA = a.Deck.Cards[indexA];
        var cardB = b.Deck.Cards[indexB];

        SerializableCard saveA = cardA.ToSerializable();
        SerializableCard saveB = cardB.ToSerializable();

        // RemoveFromDeck throws unless the card really is in the deck, which is why trading is
        // offered out of combat only.
        await CardPileCmd.RemoveFromDeck(cardA, showPreview: false);
        await CardPileCmd.RemoveFromDeck(cardB, showPreview: false);

        var newForB = runState.LoadCard(saveA, b);
        var newForA = runState.LoadCard(saveB, a);

        await CardPileCmd.Add(newForB, PileType.Deck);
        await CardPileCmd.Add(newForA, PileType.Deck);
    }
}
