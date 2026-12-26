// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using System.Text.RegularExpressions;

namespace SpaceTangent.Godot.UI;

/// <summary>
/// Capture the keys of static controls during synchronous construction. Dynamic readouts
/// are updated by their normal presenters. Never infer a key from rendered or user text.
/// </summary>
internal sealed class ControlTranslations
{
    private readonly List<Func<bool>> _bindings = [];
    [ThreadStatic] private static bool _building;
    // A catalogue or file name may contain arbitrary text, including private-use characters.
    private static readonly string Prefix = "\uE000" + Guid.NewGuid().ToString("N");
    private static readonly Regex Key = new(Prefix + @"([\w./-]+)\uE001", RegexOptions.CultureInvariant);

    internal static string Caption(string key) => _building ? Prefix + key + "\uE001" : WorkspaceText.Pack.Text(key);

    internal void Build(Node root, Action build)
    {
        if (_building) throw new InvalidOperationException("Nested control construction.");
        _building = true;
        try { build(); }
        finally { _building = false; }
        Collect(root);
    }

    internal void Apply() => _bindings.RemoveAll(update => !update());

    private void Bind(Node owner, Func<string> read, Action<string> write, Func<bool>? available = null)
    {
        string template = read();
        if (!template.Contains(Prefix, StringComparison.Ordinal)) return;
        string previous = template;
        bool Update()
        {
            if (!GodotObject.IsInstanceValid(owner) || owner.IsQueuedForDeletion()) return false;
            if (available?.Invoke() == false || read() != previous) return true;
            previous = Key.Replace(template, match => WorkspaceText.T(match.Groups[1].Value));
            write(previous);
            return true;
        }
        if (Update()) _bindings.Add(Update);
    }

    private void Collect(Node node)
    {
        if (node is SubViewport) return;
        if (node is Control control)
        {
            Bind(control, () => control.TooltipText, value => control.TooltipText = value);
            Bind(control, () => control.AccessibilityName, value => control.AccessibilityName = value);
        }
        switch (node)
        {
            case OptionButton menu:
                // A tall translated menu can open over the cursor near the window edge.
                // Don't let the opening click also select the item underneath it.
                menu.ActionMode = BaseButton.ActionModeEnum.Release;
                for (int i = 0; i < menu.ItemCount; i++)
                {
                    int item = i;
                    Bind(menu, () => menu.GetItemText(item), value => menu.SetItemText(item, value),
                        () => item < menu.ItemCount);
                }
                break;
            case Button button:
                Bind(button, () => button.Text, value => button.Text = value);
                if (button is MenuButton commands) Collect(commands.GetPopup());
                break;
            case Label label:
                Bind(label, () => label.Text, value => label.Text = value);
                break;
            case LineEdit input:
                Bind(input, () => input.PlaceholderText, value => input.PlaceholderText = value);
                break;
            case PopupMenu popup:
                for (int i = 0; i < popup.ItemCount; i++)
                {
                    int item = i;
                    Bind(popup, () => popup.GetItemText(item), value => popup.SetItemText(item, value),
                        () => item < popup.ItemCount);
                    Bind(popup, () => popup.GetItemTooltip(item), value => popup.SetItemTooltip(item, value),
                        () => item < popup.ItemCount);
                }
                break;
            case FileDialog file:
                Bind(file, () => file.Title, value => file.Title = value);
                for (int i = 0; i < file.Filters.Length; i++)
                {
                    int item = i;
                    Bind(file, () => file.Filters[item], value =>
                    {
                        var filters = file.Filters;
                        filters[item] = value;
                        file.Filters = filters;
                    }, () => item < file.Filters.Length);
                }
                break;
        }
        foreach (Node child in node.GetChildren()) Collect(child);
    }
}
