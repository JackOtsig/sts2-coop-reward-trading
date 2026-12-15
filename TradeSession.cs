using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;
using Sts2Trade.Net;
using Sts2Loc;
using Sts2Trade.Ui;

namespace Sts2Trade;

/// <summary>
/// Drives a trade from the button press to the replicated swap.
///
/// THE SPLIT THAT KEEPS CO-OP SAFE:
///   * the offer and the decline are ordinary messages -- they move no items, so they cannot
///     desync anything;
///   * the accept does NOT apply anything locally. It enqueues a Sts2TradeSwapAction through
///     ActionQueueSynchronizer.RequestEnqueue, so the host serialises it and every peer performs
///     the identical mutation in the identical order, inside ExecuteAction.
/// Applying the swap on the two participants directly would be the obvious implementation and it
/// would be fatal: player relics, potions and gold are hashed into the co-op checksum, and a peer
/// that disagrees is hard-kicked with NetError.StateDivergence and its run abandoned.
/// </summary>
public static class TradeSession
{
    private static INetGameService? _netService;

    /// <summary>The offer this player is currently waiting on a response to.</summary>
    private static TradeItem? _outgoing;

    public static Player? Me => RunAccess.State is { } s ? LocalContext.GetMe(s) : null;

    public static bool IsMultiplayer =>
        RunManager.Instance?.NetService?.Type.IsMultiplayer() ?? false;

    public static string NameOf(Player player)
    {
        try
        {
            var platform = RunManager.Instance?.NetService?.Platform;
            if (platform.HasValue)
                return PlatformUtil.GetPlayerNameRaw(platform.Value, player.NetId);
        }
        catch { /* fall through to the id */ }
        return L.F("Player {0}", player.NetId);
    }

    // ------------------------------------------------------------------ wiring

    public static void Attach()
    {
        var service = RunManager.Instance?.NetService;
        if (service is null || ReferenceEquals(service, _netService)) return;

        Detach();

        service.RegisterMessageHandler<Sts2TradeOfferMessage>(OnOffer);
        service.RegisterMessageHandler<Sts2TradeDeclineMessage>(OnDecline);
        _netService = service;

        Main.Logger.Info("Trade handlers attached.");
    }

    public static void Detach()
    {
        if (_netService is null) return;
        try
        {
            _netService.UnregisterMessageHandler<Sts2TradeOfferMessage>(OnOffer);
            _netService.UnregisterMessageHandler<Sts2TradeDeclineMessage>(OnDecline);
        }
        catch (Exception ex) { Main.Logger.Warn($"Could not detach trade handlers: {ex.Message}"); }

        _netService = null;
        _outgoing = null;
    }

    // ------------------------------------------------------------------ initiating

    /// <summary>Why this player can't start a trade right now, or null when they can.</summary>
    public static string? WhyNot()
    {
        if (Me is not { } me || !IsMultiplayer) return L.T("Trading needs another player in the run.");
        if (RoomAcquisitions.InCombat) return L.T("You can't trade during a fight. Finish it first.");

        // Chest rooms and Ancients land here by design.
        if (!RoomAcquisitions.CanTradeHere)
            return L.T("You can't trade here. You can trade after a fight, in a shop, and in a question " +
                       "mark room, but not in a treasure room or at an Ancient.");

        if (RoomAcquisitions.Offerable(me).Count == 0)
            return RoomAcquisitions.Offerable(me, ignoreSettings: true).Count > 0
                ? L.T("Your settings for this mod leave out what you got in this room.")
                : L.T("You have not picked anything up in this room yet. You can only trade things " +
                      "you got here.");

        return RunAccess.State!.Players.Count > 1 ? null : L.T("There is nobody else in this run.");
    }

    /// <summary>Entry point from the Trade button and SSMM's Control Panel.</summary>
    public static void Begin()
    {
        try
        {
            if (Me is not { } me) return;

            if (WhyNot() is { } why)
            {
                TradeDialogs.Notice(L.T("Trade"), why);
                return;
            }

            var mine = RoomAcquisitions.Offerable(me);
            var others = RunAccess.State!.Players
                .Where(p => p.NetId != me.NetId).ToList();

            TradeDialogs.PickPartner(others, partner =>
                TradeDialogs.PickOffer(partner, mine, item => SendOffer(partner, item)));
        }
        catch (Exception ex)
        {
            Main.Logger.Error($"Could not start a trade: {ex}");
            TradeDialogs.CloseAll();
        }
    }

    private static void SendOffer(Player partner, TradeItem item)
    {
        try
        {
            _outgoing = item;

            var message = new Sts2TradeOfferMessage
            {
                targetNetId = partner.NetId,
                offererNetId = item.OwnerNetId,
                kind = (byte)item.Kind,
                index = item.Index,
                itemName = item.ExpectedName,
            };

            RunManager.Instance.NetService.SendMessage(message);
            Main.Logger.Info($"Offered {item} to {partner.NetId}.");

            if (ModMenuPage.TellOfferSent)
                TradeDialogs.Notice(L.T("Offer Sent"),
                    L.F("Waiting for {0} to put something up in return.", NameOf(partner)));
            else
                TradeDialogs.CloseAll();
        }
        catch (Exception ex)
        {
            Main.Logger.Error($"Could not send the offer: {ex}");
        }
    }

    // ------------------------------------------------------------------ receiving

    private static void OnOffer(Sts2TradeOfferMessage message, ulong senderId)
    {
        try
        {
            if (Me is not { } me || message.targetNetId != me.NetId) return;   // not for us

            var offered = new TradeItem(message.offererNetId, (TradeKind)message.kind,
                                        message.index, message.itemName);

            // Anything of the same kind this player holds: the room rule only limits what is offered.
            var matching = RoomAcquisitions.Offerable(me, answering: true)
                .Where(i => i.Kind == offered.Kind).ToList();

            if (ModMenuPage.DeclineOffers || (ModMenuPage.DeclineUnmatched && matching.Count == 0) ||
                (RoomAcquisitions.CurrentRoom is { } room && !ModMenuPage.Wants(offered.Kind, room)))
            {
                Main.Logger.Info($"Declined {offered} for this player, as their settings say.");
                SendDecline(me, message.offererNetId);      // and leave any open trade dialog alone
                return;
            }

            string offererName = RunAccess.State!.Players
                .FirstOrDefault(p => p.NetId == message.offererNetId) is { } offerer
                    ? NameOf(offerer) : L.F("Player {0}", message.offererNetId);

            Main.Logger.Info($"Incoming offer: {offered}; {matching.Count} of mine match.");

            TradeDialogs.Respond(offererName, offered, matching,
                accepted => Accept(me, offered, accepted),
                () => Decline(me, message.offererNetId));
        }
        catch (Exception ex)
        {
            Main.Logger.Error($"Could not show the trade request: {ex}");
        }
    }

    private static void OnDecline(Sts2TradeDeclineMessage message, ulong senderId)
    {
        if (Me is not { } me || message.targetNetId != me.NetId) return;

        _outgoing = null;
        Main.Logger.Info($"Player {message.declinerNetId} declined the trade.");
        TradeDialogs.Notice(L.T("Trade Declined"), L.T("They turned the offer down."));
    }

    private static void Decline(Player me, ulong offererNetId)
    {
        SendDecline(me, offererNetId);
        TradeDialogs.CloseAll();
    }

    private static void SendDecline(Player me, ulong offererNetId)
    {
        try
        {
            RunManager.Instance.NetService.SendMessage(new Sts2TradeDeclineMessage
            {
                targetNetId = offererNetId,
                declinerNetId = me.NetId,
            });
        }
        catch (Exception ex) { Main.Logger.Warn($"Could not send the decline: {ex.Message}"); }
    }

    /// <summary>
    /// Accepting enqueues the swap and NOTHING else. No local mutation, deliberately -- see the
    /// class remarks.
    /// </summary>
    private static void Accept(Player me, TradeItem offered, TradeItem mine)
    {
        try
        {
            if (offered.Kind != mine.Kind)
            {
                Main.Logger.Error("Refusing to accept a mismatched trade.");
                return;
            }

            TradeDialogs.CloseAll();

            RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(
                new Sts2TradeSwapAction(me, offered, mine));

            Main.Logger.Info($"Accepted: enqueued swap {offered} <-> {mine}.");
        }
        catch (Exception ex)
        {
            Main.Logger.Error($"Could not accept the trade: {ex}");
        }
    }
}
