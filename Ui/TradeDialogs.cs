using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;
using Sts2Loc;

namespace Sts2Trade.Ui;

using Ui = Sts2Ui.Ui;
using Kind = Sts2Ui.Kind;

/// <summary>
/// The three dialogs: pick a partner, pick what to offer, and respond to an incoming offer.
///
/// All of them are the shared dialog (src/Shared/Ui.cs) on its own CanvasLayer under NRun, not game modals.
/// NModalContainer.Add hard-casts to IScreenContext, which a mod cannot implement safely (no Godot source generators
/// under Microsoft.NET.Sdk), so the modal stack is avoided entirely -- the same decision the stamp screens made.
/// Choices (players, items, things to give) are full-width buttons in the dialog's content; Cancel and Decline sit in
/// the button row.
///
/// Nothing in here touches game state. Selecting an item only produces a TradeItem descriptor; the
/// actual swap happens inside the replicated action. That separation is what keeps co-op safe.
/// </summary>
internal static class TradeDialogs
{
    private static Ui.Dialog? _open;
    private static VBoxContainer? _choices;
    private const float MostChoices = 520;      // taller lists scroll: a whole deck doesn't fit on screen

    /// <summary>A trade dialog is on screen (the Trade button hides meanwhile).</summary>
    public static bool IsOpen => _open is { IsOpen: true };

    public static void CloseAll()
    {
        _open?.Close();
        _open = null;
    }

    private static Ui.Dialog? Open(string heading, string body)
    {
        CloseAll();
        if (NRun.Instance is not { } host) return null;
        _open = new Ui.Dialog(host, heading, body, width: 760);
        _open.Content.AddThemeConstantOverride("separation", 12);
        var list = _choices = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 12);
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        scroll.AddChild(list);
        _open.Content.AddChild(scroll);
        list.MinimumSizeChanged += () =>
            scroll.CustomMinimumSize = new Vector2(0, Math.Min(list.GetCombinedMinimumSize().Y, MostChoices));
        return _open;
    }

    // One choice in the scrolling list: a full-width button (a VBox child fills the width by default).
    private static void Choice(Ui.Dialog dialog, string text, Action onPressed) =>
        _choices?.AddChild(Ui.Button(text, onPressed));

    /// <summary>A bare message with just a dismiss button.</summary>
    public static void Notice(string heading, string body)
    {
        Open(heading, body)?.Add(L.T("Ok"), CloseAll, Kind.Primary);
    }

    /// <summary>Step 1: who do you want to trade with?</summary>
    public static void PickPartner(List<Player> others, Action<Player> onPicked)
    {
        var dialog = Open(L.T("Trade With"), L.T("Choose a player. They will be asked to put up something of " +
                                              "the same kind in return."));
        if (dialog is null) return;

        foreach (var player in others)
        {
            var captured = player;
            Choice(dialog, TradeSession.NameOf(captured), () => onPicked(captured));
        }

        dialog.Add(L.T("Cancel"), CloseAll, Kind.Cancel);
    }

    /// <summary>Step 2: what do you want to offer?</summary>
    public static void PickOffer(Player partner, List<TradeItem> items, Action<TradeItem> onPicked)
    {
        var dialog = Open(L.F("Offer to {0}", TradeSession.NameOf(partner)),
            ModMenuPage.TradeAnything
                ? L.T("Pick one of the things you have. Cards trade for cards, relics for relics, potions for potions.")
                : L.T("Pick one of the things you picked up in this room. " +
                      "Cards trade for cards, relics for relics, potions for potions."));
        if (dialog is null) return;

        foreach (var item in items)
        {
            var captured = item;
            Choice(dialog, KindAndName(captured), () => onPicked(captured));
        }

        dialog.Add(L.T("Cancel"), CloseAll, Kind.Cancel);
    }

    /// <summary>
    /// Step 3, on the other player's screen: accept by choosing something of the same kind, or
    /// decline. There is no accept-without-giving: like for like is mandatory.
    /// </summary>
    public static void Respond(string offererName, TradeItem offered, List<TradeItem> myMatching,
                               Action<TradeItem> onAccept, Action onDecline)
    {
        // The item's name is looked up here, in this player's language (TradeItem.DisplayName),
        // rather than shown as the sender sent it.
        string name = offered.DisplayName();
        string offer = offered.Kind switch
        {
            TradeKind.Card => L.F("{0} offers you a card: {1}.", offererName, name),
            TradeKind.Relic => L.F("{0} offers you a relic: {1}.", offererName, name),
            _ => L.F("{0} offers you a potion: {1}.", offererName, name),
        };
        string next = myMatching.Count > 0
            ? L.T("Choose one of yours to give back.")
            : ModMenuPage.TradeAnything
                ? L.T("You have nothing of the same kind to trade back, so this one cannot go ahead.")
                : offered.Kind switch
            {
                TradeKind.Card => L.T("You have no card from this room to trade back, so this one cannot go ahead."),
                TradeKind.Relic => L.T("You have no relic from this room to trade back, so this one cannot go ahead."),
                _ => L.T("You have no potion from this room to trade back, so this one cannot go ahead."),
            };

        var dialog = Open(L.T("Trade Request"), offer + "\n\n" + next);
        if (dialog is null) return;

        foreach (var item in myMatching)
        {
            var captured = item;
            Choice(dialog, L.F("Give {0}", captured.DisplayName()), () => onAccept(captured));
        }

        dialog.Add(L.T("Decline"), onDecline, Kind.Cancel);
    }

    private static string KindAndName(TradeItem item) => item.Kind switch
    {
        TradeKind.Card => L.F("Card: {0}", item.DisplayName()),
        TradeKind.Relic => L.F("Relic: {0}", item.DisplayName()),
        _ => L.F("Potion: {0}", item.DisplayName()),
    };
}
