using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using Sts2Loc;

namespace Sts2Trade.Ui;

using Ui = Sts2Ui.Ui;
using Kind = Sts2Ui.Kind;

/// <summary>
/// The Trade button, next to Proceed, shown only when you can actually trade (0.3.0).
///
/// HISTORY. Up to 0.2.0 Trade was a button in the top bar, always there. Now it
/// sits next to Proceed and only shows when there's something to trade. It may stay up over the
/// map, but never into the next fight.
///
/// WHEN IT SHOWS (re-checked four times a second; nothing here touches game state):
///   * co-op, a room where trading is allowed and no fight in progress (RoomAcquisitions.CanTradeHere),
///   * and you hold at least one thing you picked up in this room (RoomAcquisitions.Offerable).
/// Leaving the room clears that list and a fight blocks it, so the button never follows you into
/// the next fight. It only knows YOUR side: whether the partner has something matching is only
/// found out when they answer the offer. It also hides while a trade dialog is open.
///
/// WHERE: just left of whichever NProceedButton is visible (rewards screen, shop, combat room,
/// rest site...). Event rooms have no Proceed button (leaving is an event option), so then it sits
/// where Proceed usually is, bottom right. Players can move it left and up from there (ModMenuPage).
/// A shared-style primary button (src/Shared/Ui.cs) on its own CanvasLayer, parented to NRun so it goes
/// away with the run.
/// </summary>
internal static class TradeButton
{
    private const string LayerName = "Sts2TradeButtonLayer";

    private static CanvasLayer? _layer;
    private static Button? _button;
    private static string _text = "";
    private static int _generation;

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
            await tree.ToSignal(tree.CreateTimer(0.25, processAlways: true, processInPhysics: false,
                                                 ignoreTimeScale: true), SceneTreeTimer.SignalName.Timeout);

            // The run is over: stop until the next one launches.
            if (NRun.Instance is null && RunManager.Instance is not { IsInProgress: true }) { Hide(); return; }
        }
    }

    private static void Tick()
    {
        int count = 0;
        bool show = ModMenuPage.ShowTradeButton && TradeSession.IsMultiplayer && RoomAcquisitions.CanTradeHere && !TradeDialogs.IsOpen &&
                    TradeSession.Me is { } me && (count = RoomAcquisitions.Offerable(me).Count) > 0;
        if (!show) { Hide(); return; }

        if (!Ensure()) return;
        string text = count > 1 ? L.F("Trade ({0})", count) : L.T("Trade");
        if (text != _text) { _button!.Text = text; _button.ResetSize(); _text = text; }
        Place();
        _layer!.Visible = true;
    }

    private static bool Ensure()
    {
        var run = NRun.Instance;
        if (run is null) return false;
        if (_layer is not null && GodotObject.IsInstanceValid(_layer) && _layer.GetParent() == run &&
            _button is not null && GodotObject.IsInstanceValid(_button))
            return true;

        _layer = new CanvasLayer { Layer = 60, Name = LayerName, Visible = false };
        _button = Ui.Button(L.T("Trade"), TradeSession.Begin, Kind.Primary);
        _button.TooltipText = L.T("Trade something you picked up in this room with another player");
        // A CanvasLayer isn't a Control, so the theme goes on a holder that takes no clicks itself.
        var holder = new Control { Theme = Ui.Theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        holder.AddChild(_button);
        _layer.AddChild(holder);
        run.AddChild(_layer);
        _text = L.T("Trade");
        return true;
    }

    private static void Hide()
    {
        if (_layer is not null && GodotObject.IsInstanceValid(_layer)) _layer.Visible = false;
    }

    private static void Place()
    {
        var size = _button!.Size.X > 1f ? _button.Size : new Vector2(220f, 80f);
        var proceed = FindVisibleProceed(NRun.Instance!);
        Vector2 at;
        if (proceed is not null)
        {
            var rect = proceed.GetGlobalRect();
            at = new Vector2(rect.Position.X - size.X - 24f, rect.Position.Y + (rect.Size.Y - size.Y) / 2f);
        }
        else
        {
            // Where Proceed usually sits: bottom right.
            var screen = _button.GetViewportRect().Size;
            at = new Vector2(screen.X - size.X - 380f, screen.Y - size.Y - 70f);
        }
        _button.GlobalPosition = (at - new Vector2(ModMenuPage.MoveLeft, ModMenuPage.MoveUp)).Max(Vector2.Zero);
    }

    /// <summary>The first Proceed button that's actually on screen, searching the run's UI.</summary>
    private static NProceedButton? FindVisibleProceed(Node root)
    {
        foreach (var child in root.GetChildren())
        {
            if (child == _layer) continue;
            if (child is NProceedButton proceed && proceed.IsVisibleInTree()) return proceed;
            if (child is CanvasItem { Visible: false }) continue;     // nothing visible below a hidden node
            if (FindVisibleProceed(child) is { } found) return found;
        }
        return null;
    }
}
