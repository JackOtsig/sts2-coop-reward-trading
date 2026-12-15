using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using MegaCrit.Sts2.Core.Rooms;
using ModMenu;
using Sts2Loc;

namespace Sts2Trade;

/// <summary>
/// Co-op Reward Trading in SSMM. Every setting is about what this player sees, offers or answers, so players can have
/// different ones. The swap itself runs on every player's machine and must never read them: that would desync the run.
/// SSMM (Slay the Spire Mod Menu) finds this class by its name, so nothing here needs it: public
/// properties are settings, and methods with a DisplayName are buttons in its Control Panel.
/// Without SSMM, the settings keep the values below.
/// </summary>
internal static class ModMenuPage
{
    // ------------------------------------------------------------------ the button

    [Category("Trade button")]
    [DisplayName("Show the Trade button")]
    [Description("When it's hidden, you can still answer offers, and start a trade from the Control Panel.")]
    public static bool ShowTradeButton { get; set; } = true;

    [Category("Trade button")]
    [DisplayName("Move the button left")]
    [Description("For when it covers something. 0 is just above Proceed.")]
    [Range(0, 1000), Setting(Step = 20)]
    public static int MoveLeft { get; set; } = 0;

    [Category("Trade button")]
    [DisplayName("Move the button up")]
    [Range(0, 800), Setting(Step = 20)]
    public static int MoveUp { get; set; } = 0;

    // ------------------------------------------------------------------ what and where

    [Category("What you trade (offers of the rest are turned down)")]
    [DisplayName("Anything you have, anywhere")]
    [Description("Not only what you got in this room: everything you hold, at any time outside a fight. " +
                 "The other player needs this on too to give you something older back.")]
    public static bool TradeAnything { get; set; } = false;

    [Category("What you trade (offers of the rest are turned down)")]
    [DisplayName("Cards")]
    public static bool TradeCards { get; set; } = true;

    [Category("What you trade (offers of the rest are turned down)")]
    [DisplayName("Relics")]
    public static bool TradeRelics { get; set; } = true;

    [Category("What you trade (offers of the rest are turned down)")]
    [DisplayName("Potions")]
    public static bool TradePotions { get; set; } = true;

    [Category("Where you trade (elsewhere, offers are turned down)")]
    [DisplayName("After fights"), Setting(BlockedBy = nameof(Anywhere))]
    public static bool TradeAfterFights { get; set; } = true;

    [Category("Where you trade (elsewhere, offers are turned down)")]
    [DisplayName("In shops"), Setting(BlockedBy = nameof(Anywhere))]
    public static bool TradeInShops { get; set; } = true;

    [Category("Where you trade (elsewhere, offers are turned down)")]
    [DisplayName("In question mark rooms"), Setting(BlockedBy = nameof(Anywhere))]
    public static bool TradeInEvents { get; set; } = true;

    // ------------------------------------------------------------------ offers

    [Category("Offers")]
    [DisplayName("Turn down every offer")]
    [Description("Offers are declined for you, without asking.")]
    public static bool DeclineOffers { get; set; } = false;

    [Category("Offers")]
    [DisplayName("Turn down offers you can't match")]
    [Description("Only asks you when you have something of the same kind from this room to give back.")]
    public static bool DeclineUnmatched { get; set; } = false;

    [Category("Offers")]
    [DisplayName("Say when your offer is sent")]
    [Description("You're always told when an offer is turned down.")]
    public static bool TellOfferSent { get; set; } = true;

    // ------------------------------------------------------------------ Control Panel

    [DisplayName("Start a trade")]
    [Description("The same as the Trade button.")]
    [Action(BlockedBy = nameof(WhyNotTrade))]
    public static string StartTrade()
    {
        if (WhyNotTrade() is { } why) return why;       // SSMM 0.1 doesn't ask BlockedBy
        TradeSession.Begin();
        return L.T("Close this menu to choose a player.");
    }

    private static string? WhyNotTrade() => TradeSession.WhyNot();

    private static string? Anywhere() => TradeAnything ? L.T("Not used while you trade anything, anywhere.") : null;

    // ------------------------------------------------------------------ for the rest of the mod

    /// <summary>Whether this player trades this kind of thing at all.</summary>
    internal static bool Trades(TradeKind kind) => kind switch
    {
        TradeKind.Card => TradeCards,
        TradeKind.Relic => TradeRelics,
        _ => TradePotions,
    };

    /// <summary>Whether this player wants to trade this kind of thing in this room.</summary>
    internal static bool Wants(TradeKind kind, AbstractRoom room) =>
        Trades(kind) && (TradeAnything || room.RoomType switch
        {
            RoomType.Shop => TradeInShops,
            RoomType.Event => TradeInEvents,
            _ => TradeAfterFights,
        });

    internal static string Translate(string english) => L.T(english);
}
