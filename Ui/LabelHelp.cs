using System.Reflection;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using Sts2Loc;

namespace Sts2Trade.Ui;

/// <summary>
/// Relabelling a cloned game button.
///
/// THE TRAP: several button classes keep a `_locKeyPrefix` field and re-apply their caption from it
/// in RefreshLabels(), including from _Notification(2010) (Godot's
/// NOTIFICATION_TRANSLATION_CHANGED). A clone therefore keeps relabelling itself with the ORIGINAL
/// button's text until that field is cleared -- which is why an early Map Stamps build had a
/// compendium button that insisted it was the Card Library.
///
/// Also: MegaLabel and MegaRichTextLabel are what the game actually uses. MegaRichTextLabel derives
/// from RichTextLabel, NOT Label, so searching for a Label finds the wrong node (or nothing).
/// </summary>
internal static class LabelHelp
{
    internal static void ClearLocPrefix(Node node)
    {
        var field = node.GetType().GetField("_locKeyPrefix",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy);
        try { field?.SetValue(node, null); }
        catch (Exception ex) { Main.Logger.Warn($"Could not clear _locKeyPrefix: {ex.Message}"); }
    }

    internal static void SetText(Node root, string text)
    {
        if (Find<MegaLabel>(root) is { } mega)
        {
            try { mega.SetTextAutoSize(text); } catch { mega.Text = text; }
            return;
        }
        if (Find<MegaRichTextLabel>(root) is { } rich)
        {
            try { rich.SetTextAutoSize(text); } catch { rich.Text = text; }
            return;
        }
        if (Find<RichTextLabel>(root) is { } plainRich) { plainRich.Text = text; L.Font(plainRich); return; }
        if (Find<Label>(root) is { } plain) { plain.Text = text; L.Font(plain); return; }

        root.Set("tooltip_text", text);
        Main.Logger.Warn($"No label found to set '{text}'; used a tooltip instead.");
    }

    private static T? Find<T>(Node root) where T : Node
    {
        foreach (var child in root.GetChildren())
        {
            if (child is T hit) return hit;
            if (Find<T>(child) is { } deeper) return deeper;
        }
        return null;
    }
}
