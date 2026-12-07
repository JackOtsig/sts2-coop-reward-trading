using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;
using Sts2Loc;

namespace Sts2Trade.Ui;

/// <summary>
/// The three dialogs: pick a partner, pick what to offer, and respond to an incoming offer.
///
/// All of them are plain composed Controls parented to NRun, not game modals. NModalContainer.Add
/// hard-casts to IScreenContext, which a mod cannot implement safely (no Godot source generators
/// under Microsoft.NET.Sdk), so the modal stack is avoided entirely -- the same decision the stamp
/// screens made.
///
/// Nothing in here touches game state. Selecting an item only produces a TradeItem descriptor; the
/// actual swap happens inside the replicated action. That separation is what keeps co-op safe.
/// </summary>
internal static class TradeDialogs
{
    private const string PanelName = "Sts2TradePanel";

    private static Control? Host => NRun.Instance;

    /// <summary>A trade dialog is on screen (the Trade button hides meanwhile).</summary>
    public static bool IsOpen =>
        Host?.GetNodeOrNull<Control>(PanelName) is { } open && GodotObject.IsInstanceValid(open);

    public static void CloseAll()
    {
        if (Host is null) return;
        if (Host.GetNodeOrNull<Control>(PanelName) is { } open && GodotObject.IsInstanceValid(open))
        {
            open.GetParent()?.RemoveChild(open);
            open.QueueFree();
        }
    }

    private static Control Open(string heading, string body)
    {
        CloseAll();

        var panel = new Control
        {
            Name = PanelName,
            AnchorRight = 1f, AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };

        panel.AddChild(new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.8f),
            AnchorRight = 1f, AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });

        var frame = new Control
        {
            AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f,
            OffsetLeft = -380f, OffsetRight = 380f, OffsetTop = -300f, OffsetBottom = 300f,
        };
        panel.AddChild(frame);
        frame.AddChild(Chrome.Panel());

        var column = new VBoxContainer
        {
            AnchorRight = 1f, AnchorBottom = 1f,
            OffsetLeft = 24f, OffsetTop = 20f, OffsetRight = -24f, OffsetBottom = -20f,
        };
        frame.AddChild(column);

        column.AddChild(Chrome.Heading(heading));
        column.AddChild(Chrome.Body(body));

        var list = new VBoxContainer
        {
            Name = "List",
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        column.AddChild(scroll);
        scroll.AddChild(list);

        Host?.AddChild(panel);
        return list;
    }

    /// <summary>A bare message with just a dismiss button.</summary>
    public static void Notice(string heading, string body)
    {
        var list = Open(heading, body);
        list.AddChild(Chrome.Button(L.T("OK"), CloseAll, primary: true));
    }

    /// <summary>Step 1: who do you want to trade with?</summary>
    public static void PickPartner(List<Player> others, Action<Player> onPicked)
    {
        var list = Open(L.T("TRADE WITH"), L.T("Choose a player. They will be asked to put up something of " +
                                              "the same kind in return."));

        foreach (var player in others)
        {
            var captured = player;
            list.AddChild(Chrome.Button(TradeSession.NameOf(captured),
                () => onPicked(captured), primary: true));
        }

        list.AddChild(Chrome.Button(L.T("CANCEL"), CloseAll));
    }

    /// <summary>Step 2: what do you want to offer?</summary>
    public static void PickOffer(Player partner, List<TradeItem> items, Action<TradeItem> onPicked)
    {
        var list = Open(L.F("OFFER TO {0}", TradeSession.NameOf(partner)),
            L.T("Pick one of the things you picked up in this room. " +
                "Cards trade for cards, relics for relics, potions for potions."));

        foreach (var item in items)
        {
            var captured = item;
            list.AddChild(Chrome.Button(KindAndName(captured),
                () => onPicked(captured), primary: true));
        }

        list.AddChild(Chrome.Button(L.T("CANCEL"), CloseAll));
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
            : offered.Kind switch
            {
                TradeKind.Card => L.T("You have no card from this room to trade back, so this one cannot go ahead."),
                TradeKind.Relic => L.T("You have no relic from this room to trade back, so this one cannot go ahead."),
                _ => L.T("You have no potion from this room to trade back, so this one cannot go ahead."),
            };

        var list = Open(L.T("TRADE REQUEST"), offer + "\n\n" + next);

        foreach (var item in myMatching)
        {
            var captured = item;
            list.AddChild(Chrome.Button(L.F("GIVE {0}", captured.DisplayName()),
                () => onAccept(captured), primary: true));
        }

        list.AddChild(Chrome.Button(L.T("DECLINE"), onDecline));
    }

    private static string KindAndName(TradeItem item) => item.Kind switch
    {
        TradeKind.Card => L.F("Card: {0}", item.DisplayName()),
        TradeKind.Relic => L.F("Relic: {0}", item.DisplayName()),
        _ => L.F("Potion: {0}", item.DisplayName()),
    };
}
