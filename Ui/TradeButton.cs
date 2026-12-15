using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Runs;
using Sts2Loc;

namespace Sts2Trade.Ui;

using Ui = Sts2Ui.Ui;
using Kind = Sts2Ui.Kind;

/// <summary>
/// The Trade button, shown only when you can actually trade.
///
/// HISTORY. Up to 0.2.0 Trade was a button in the top bar, always there. From 0.3.0 it sat next to whichever
/// Proceed button was visible, re-placed four times a second, so it jumped as Proceed slid in and moved under the
/// mouse when Proceed grew on hover.
///
/// WHEN IT SHOWS (re-checked ten times a second; nothing here touches game state):
///   * co-op, a room where trading is allowed and no fight in progress (RoomAcquisitions.CanTradeHere),
///   * you hold at least one thing you picked up in this room (RoomAcquisitions.Offerable), or anything at all
///     with "anything, anywhere" on, which also allows every room,
///   * and the room itself or its rewards screen is what's on screen (ActiveScreenContext), so the map, the pause
///     menu, the deck, card choices and popups hide it. No trade dialog is open.
/// Leaving the room clears that list and a fight blocks it, so the button never follows you into the next fight.
/// It only knows YOUR side: whether the partner has something matching is only found out when they answer.
///
/// WHERE: centred above where the game's Proceed button rests (NProceedButton's show position, 1583,764 on the
/// 1920x1080 canvas, 269x108), never following Proceed itself. The co-op vote portraits are below Proceed, so above
/// is free. The settings move this spot left and up (ModMenuPage). On an event's own page (no Proceed; its options
/// fill the right side) it goes under the options box, right-aligned, or beside or above it when there's no room;
/// its rewards screen uses the spot above Proceed like any other.
///
/// MOTION. It slides in from the right like Proceed (0.5 s, expo out) and slides out when there's nothing left to
/// trade, taking no clicks from that moment. If its spot changes (an event's next page) it glides there, only once
/// the new spot has held for two checks, ignoring shifts of a few pixels, and never while the mouse is over it.
///
/// A shared-style button (src/Shared/Ui.cs, the ordinary blue banner, with the game's gold rim on hover) on its own
/// CanvasLayer, parented to NRun so it goes away with the run.
/// </summary>
internal static class TradeButton
{
    private const string LayerName = "Sts2TradeButtonLayer";

    // NProceedButton's resting place on the 1920x1080 canvas, and the Trade button's size.
    private static readonly Vector2 ProceedAt = new(1583f, 764f), ProceedSize = new(269f, 108f), Size = new(250f, 76f);
    // Gap is from Proceed's rect; its arrowheads reach about 10 px above it, so the art ends up about 14 px apart.
    private const float Gap = 24f, SlideIn = 400f;
    private static readonly Color HoverRim = new("F0B400");    // the gold the game's buttons turn on hover

    private static CanvasLayer? _layer;
    private static Button? _button;
    private static string _text = "";
    private static int _generation;
    private static bool _shown;
    private static Tween? _tween;
    private static Vector2? _pending;                            // an event spot seen once, moved to when seen twice
    private static Control? _rim;

    /// <summary>Called when a run launches. Restarts the visibility loop for this run.</summary>
    internal static void Start()
    {
        int generation = ++_generation;
        _ = Loop(generation);
    }

    private static async Task Loop(int generation)
    {
        bool warned = false;
        while (generation == _generation)
        {
            try { Tick(); }
            catch (Exception ex)
            {
                if (!warned) Main.Logger.Warn($"Trade button update failed: {ex.Message}");
                warned = true;
                Hide();
            }

            var tree = NGame.Instance?.GetTree();
            if (tree is null) return;
            await tree.ToSignal(tree.CreateTimer(0.1, processAlways: true, processInPhysics: false,
                                                 ignoreTimeScale: true), SceneTreeTimer.SignalName.Timeout);

            // The run is over: stop until the next one launches.
            if (NRun.Instance is null && RunManager.Instance is not { IsInProgress: true }) { Hide(); return; }
        }
    }

    private static void Tick()
    {
        int count = 0;
        bool show = ModMenuPage.ShowTradeButton && TradeSession.IsMultiplayer && RoomAcquisitions.CanTradeHere && !TradeDialogs.IsOpen &&
                    RoomIsActive() && TradeSession.Me is { } me && (count = RoomAcquisitions.Offerable(me).Count) > 0;
        if (!show) { Hide(); return; }

        if (!Ensure()) return;
        // With "anything, anywhere" on, the count is the whole inventory, which says nothing.
        string text = count > 1 && !ModMenuPage.TradeAnything ? L.F("Trade ({0})", count) : L.T("Trade");
        string tip = ModMenuPage.TradeAnything ? L.T("Trade something you have with another player")
            : count > 1 ? L.F("Trade one of the {0} things you picked up in this room with another player", count)
            : L.T("Trade something you picked up in this room with another player");
        if (text != _text) { _button!.Text = text; _text = text; }
        if (tip != _button!.TooltipText) _button.TooltipText = tip;     // the label can stay "Trade" when the setting changes
        Show();
    }

    /// <summary>The event's own page is on screen (not its rewards screen, which goes above Proceed like any other).</summary>
    private static bool InEventScreen() =>
        NRun.Instance?.EventRoom is { } room && ActiveScreenContext.Instance.GetCurrentScreen() == room;

    /// <summary>
    /// True while the room itself (or its rewards screen) is what the player is looking at: not the map, the pause
    /// menu, the deck, a card choice or any popup. The button lives on its own layer above the game's UI, so this is
    /// what keeps it off those screens.
    /// </summary>
    private static bool RoomIsActive()
    {
        var run = NRun.Instance;
        if (run is null) return false;
        var current = ActiveScreenContext.Instance.GetCurrentScreen();
        return current is NRewardsScreen ||
               (current is not null && (current == run.EventRoom || current == run.MerchantRoom || current == run.RestSiteRoom ||
                                        current == run.TreasureRoom || current == run.CombatRoom));
    }

    private static bool Ensure()
    {
        var run = NRun.Instance;
        if (run is null) return false;
        if (_layer is not null && GodotObject.IsInstanceValid(_layer) && _layer.GetParent() == run &&
            _button is not null && GodotObject.IsInstanceValid(_button))
            return true;

        _layer = new CanvasLayer { Layer = 60, Name = LayerName, Visible = false };
        _shown = false;
        // The ordinary blue banner: green over Proceed's red read as the game's Yes / No pair, and an optional action
        // shouldn't be the loudest thing on screen.
        _button = Ui.Button(L.T("Trade"), TradeSession.Begin, Kind.Normal);
        _button.CustomMinimumSize = Size;
        _button.AddThemeFontSizeOverride("font_size", 28);      // Proceed's label size
        _rim = Rim(_button);
        _button.TooltipText = L.T("Trade something you picked up in this room with another player");
        // A CanvasLayer isn't a Control, so the theme goes on a holder that takes no clicks itself.
        var holder = new Control { Theme = Ui.Theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        holder.AddChild(_button);
        _layer.AddChild(holder);
        run.AddChild(_layer);
        _text = L.T("Trade");
        return true;
    }

    // Shows it at its spot, sliding in from the right the first time. Called four times a second while it should
    // show: once it's there it isn't touched again unless the window size or the settings change, so it holds
    // still under the mouse.
    private static void Show()
    {
        var at = Target();
        if (_shown && _tween is null)
        {
            var b = _button!;
            bool hovered = b.GetGlobalRect().HasPoint(b.GetGlobalMousePosition());
            if (b.Position.DistanceTo(at) <= 6f) { _pending = null; return; }    // small shifts aren't worth moving for
            if (_pending is not { } seen || seen.DistanceTo(at) > 6f) { _pending = at; return; }   // wait until it holds
            if (!hovered)
            {
                _pending = null;
                _tween = b.CreateTween();
                _tween.TweenProperty(b, "position", at, 0.25).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
                _tween.TweenCallback(Callable.From(() => _tween = null));
            }
            return;
        }
        if (_shown) return;                                      // still sliding in
        if (InEventScreen() && EventOptions() is null) return;   // an event between pages: wait
        _shown = true;
        _pending = null;
        _button!.MouseFilter = Control.MouseFilterEnum.Stop;
        _layer!.Visible = true;
        _tween?.Kill();
        _button!.Position = at + new Vector2(SlideIn * Scale().X, 0f);
        _button.Modulate = new Color(1f, 1f, 1f, 0f);
        _tween = _button.CreateTween().SetParallel();
        _tween.TweenProperty(_button, "position", at, 0.5).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
        _tween.TweenProperty(_button, "modulate:a", 1f, 0.2);
        _tween.Chain().TweenCallback(Callable.From(() => _tween = null));
    }

    private static void Hide()
    {
        if (_layer is null || !GodotObject.IsInstanceValid(_layer) || _button is null || !GodotObject.IsInstanceValid(_button)) return;
        if (!_shown) { if (_tween is null) _layer.Visible = false; return; }      // a slide-out finishes by itself
        _shown = false;
        _button.MouseFilter = Control.MouseFilterEnum.Ignore;   // no clicks while it slides away over another screen
        _button.ReleaseFocus();
        _tween?.Kill();
        var layer = _layer;
        _tween = _button.CreateTween().SetParallel();
        _tween.TweenProperty(_button, "position", Target() + new Vector2(SlideIn * Scale().X, 0f), 0.3).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Expo);
        _tween.TweenProperty(_button, "modulate:a", 0f, 0.25);
        _tween.Chain().TweenCallback(Callable.From(() => { _tween = null; if (!_shown && GodotObject.IsInstanceValid(layer)) layer.Visible = false; }));
    }

    // A gold rim behind the banner on hover and focus, as the game's popup buttons have (their outline art turns
    // #F0B400). Uses the banner's own outline silhouette.
    private static Control? Rim(Button button)
    {
        const string art = "res://images/atlases/compressed_atlas.sprites/popup_confirm_button_outline.tres";
        if (!ResourceLoader.Exists(art)) return null;
        var rim = new NinePatchRect
        {
            Texture = GD.Load<Texture2D>(art), PatchMarginLeft = 40, PatchMarginTop = 22, PatchMarginRight = 40, PatchMarginBottom = 22,
            ShowBehindParent = true, MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = new Color(HoverRim, 0f),
        };
        rim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        rim.OffsetLeft = rim.OffsetTop = -5; rim.OffsetRight = rim.OffsetBottom = 5;
        button.AddChild(rim);
        void To(float a, double secs) => rim.CreateTween().TweenProperty(rim, "modulate:a", a, secs);
        button.MouseEntered += () => To(1f, 0.05); button.FocusEntered += () => To(1f, 0.05);
        button.MouseExited += () => { if (!button.HasFocus()) To(0f, 0.5); };
        button.FocusExited += () => To(0f, 0.5);
        return rim;
    }

    private static Vector2 Scale() => (_button!.GetViewportRect().Size / new Vector2(1920f, 1080f));

    // Centred above Proceed's resting place, or under an event's options; minus the player's own offsets.
    private static Vector2 Target()
    {
        var s = Scale();
        var size = _button!.Size.X > 1f ? _button.Size : Size;
        if (InEventScreen())
        {
            // Events: under the options, right-aligned. Between pages there are none for a moment: stay put.
            if (EventOptions() is not { } options) return _button.Position;
            // Under them if there's room; else beside them (an Ancient's options reach the bottom, with its speech
            // above); else above them.
            var screen = _button.GetViewportRect().Size;
            var below = new Vector2(options.End.X - size.X, options.End.Y + Gap);
            if (below.Y + size.Y <= screen.Y - Gap) return below.Max(Vector2.Zero);
            var beside = new Vector2(options.End.X + Gap, options.End.Y - size.Y);
            if (beside.X + size.X <= screen.X - Gap) return beside.Max(Vector2.Zero);
            return new Vector2(options.End.X - size.X, options.Position.Y - Gap - size.Y).Max(Vector2.Zero);
        }
        var centre = (ProceedAt + new Vector2(ProceedSize.X / 2f, 0f)) * s;
        var above = new Vector2(centre.X - size.X / 2f, ProceedAt.Y * s.Y - Gap - size.Y);
        return (above - new Vector2(ModMenuPage.MoveLeft, ModMenuPage.MoveUp)).Max(Vector2.Zero);   // the settings move this spot only
    }

    /// <summary>
    /// The area of the box that holds the visible event options. The box, not the options: options grow a little on
    /// hover and slide in one by one, and following them made the button twitch.
    /// </summary>
    private static Rect2? EventOptions()
    {
        foreach (var b in NRun.Instance!.EventRoom!.FindChildren("*", "", true, false).OfType<NEventOptionButton>())
            if (b.IsVisibleInTree() && b.GetParent() is Control box && box.Size.Y > 1f)
                return box.GetGlobalRect();
        return null;
    }
}
