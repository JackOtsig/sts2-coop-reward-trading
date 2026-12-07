using Godot;
using Sts2Loc;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.addons.mega_text;

namespace Sts2Trade.Ui;

/// <summary>
/// Native widgets, harvested from the game's generic popup. Deliberately a copy of the technique
/// proven in Sts2MapStamps rather than a shared library: the two mods stay independently
/// installable, which matters because this one is affects_gameplay and that one is not.
///
/// `NGenericPopup.Create()` is public and instantiates the popup scene WITHOUT adding it to the
/// tree, so we stand one up purely to copy widgets out of, then free it:
///
///     NVerticalPopup "VerticalPopup"
///        Header      : MegaLabel           -> Heading
///        Description : MegaRichTextLabel   -> Body
///        YesButton   : NPopupYesNoButton   -> Button
///
/// Two hard-won rules baked in here:
///   * The copies are OUR orphan nodes. Caching live screen nodes throws ObjectDisposedException
///     the second time a screen is opened.
///   * NPopupYesNoButton is used at its NATURAL size and never resized. Shrinking a cloned button
///     leaves its hit box and its artwork disagreeing, so it has to be clicked above where it
///     appears. It also has no _locKeyPrefix and a SetText(string) that takes a plain string --
///     no LocString, so no LocException from a missing key.
/// </summary>
internal static class Chrome
{
    private static NPopupYesNoButton? _button;
    private static MegaLabel? _heading;
    private static MegaRichTextLabel? _body;
    private static NinePatchRect? _panel;

    private static bool Valid(Node? n) => n is not null && GodotObject.IsInstanceValid(n);

    private static void Ensure()
    {
        if (Valid(_button) && Valid(_heading) && Valid(_body)) return;

        NGenericPopup? donor = null;
        try
        {
            donor = NGenericPopup.Create();
            var vertical = donor?.GetNodeOrNull<Control>("VerticalPopup");
            if (vertical is null)
            {
                Main.Logger.Warn("No popup chrome available; dialogs will use plain controls.");
                return;
            }

            _button = Copy<NPopupYesNoButton>(vertical, "YesButton");
            _heading = Copy<MegaLabel>(vertical, "Header");
            _body = Copy<MegaRichTextLabel>(vertical, "Description");

            if (Styling.FindFirst<NinePatchRect>(vertical) is { } frame)
            {
                _panel = (NinePatchRect)frame.Duplicate();
                _panel.UniqueNameInOwner = false;
            }
        }
        catch (Exception ex)
        {
            Main.Logger.Warn($"Could not harvest popup chrome: {ex.Message}");
        }
        finally
        {
            if (donor is not null && GodotObject.IsInstanceValid(donor)) donor.Free();
        }
    }

    private static T? Copy<T>(Node parent, string child) where T : Node
    {
        var original = parent.GetNodeOrNull<T>(child);
        if (original is null) return null;
        var copy = (T)original.Duplicate();
        if (copy is Control c) c.UniqueNameInOwner = false;
        return copy;
    }

    internal static Control Button(string text, Action onPressed, bool primary = false)
    {
        Ensure();

        if (!Valid(_button))
        {
            var fallback = L.Font(new Button { Text = text, CustomMinimumSize = new Vector2(160f, 44f) });
            fallback.Pressed += onPressed;
            return fallback;
        }

        var copy = (NPopupYesNoButton)_button!.Duplicate();
        copy.UniqueNameInOwner = false;
        copy.Visible = true;
        copy.IsYes = primary;
        copy.TooltipText = text;
        copy.Connect(NClickableControl.SignalName.Released, Callable.From<NButton>(_ => onPressed()));

        // SetText goes through _label, resolved in _Ready, so wait for the tree.
        copy.Ready += () =>
        {
            try { copy.SetText(text); }
            catch (Exception ex) { Main.Logger.Warn($"Could not label '{text}': {ex.Message}"); }
        };
        return copy;
    }

    internal static Control Heading(string text)
    {
        Ensure();
        if (!Valid(_heading)) return Plain(text, 26);

        var copy = (MegaLabel)_heading!.Duplicate();
        copy.UniqueNameInOwner = false;
        copy.Visible = true;
        copy.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        copy.Ready += () => { try { copy.SetTextAutoSize(text); } catch { copy.Text = text; } };
        return copy;
    }

    internal static Control Body(string text)
    {
        Ensure();
        if (!Valid(_body)) return Plain(text, 16);

        var copy = (MegaRichTextLabel)_body!.Duplicate();
        copy.UniqueNameInOwner = false;
        copy.Visible = true;
        copy.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        // A RichTextLabel collapses to zero height in a container without this.
        copy.FitContent = true;
        copy.Ready += () => { try { copy.SetTextAutoSize(text); } catch { copy.Text = text; } };
        return copy;
    }

    internal static Control Panel()
    {
        Ensure();
        if (Valid(_panel))
        {
            var copy = (NinePatchRect)_panel!.Duplicate();
            copy.UniqueNameInOwner = false;
            copy.Visible = true;
            copy.AnchorRight = 1f;
            copy.AnchorBottom = 1f;
            copy.MouseFilter = Control.MouseFilterEnum.Ignore;
            return copy;
        }

        return new ColorRect
        {
            Color = new Color(1f, 1f, 1f, 0.07f),
            AnchorRight = 1f, AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    private static Control Plain(string text, int size) => L.Font(new Label
    {
        Text = text,
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        LabelSettings = new LabelSettings
        {
            FontSize = size,
            OutlineSize = 5,
            OutlineColor = new Color(0f, 0f, 0f, 0.9f),
        },
    });
}

internal static class Styling
{
    internal static T? FindFirst<T>(Node root) where T : Node
    {
        foreach (var child in root.GetChildren())
        {
            if (child is T hit) return hit;
            if (FindFirst<T>(child) is { } deeper) return deeper;
        }
        return null;
    }
}
