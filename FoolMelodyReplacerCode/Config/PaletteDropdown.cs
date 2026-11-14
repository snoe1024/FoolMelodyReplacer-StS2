using System.Reflection;
using BaseLib.Config;
using BaseLib.Config.UI;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Config;

internal static class PaletteDropdown
{
    // BaseLib 3.4.8's Initialize accepts enums only. Its item/value binding itself
    // supports arbitrary values. Adapt just that binding, keeping its native UI,
    // item creation, focus handling, positioning and cleanup unchanged.
    public static Control Create(ModConfig config, PropertyInfo property)
    {
        var dropdown = new NConfigDropdown();
        var items = new List<NConfigDropdownItem.ItemData>();
        void Add(string id, string label) => items.Add(new NConfigDropdownItem.ItemData(label, id, () =>
        {
            property.SetValue(null, id);
            config.Changed();
        }));
        foreach (var color in MelodyCatalog.Colors)
            Add(color.Id, MelodyCatalog.Text("COLOR_" + color.Id.ToUpperInvariant().Replace('-', '_'), color.Label));
        Set("_config", config); Set("_property", property); Set("_items", items);
        config.OnConfigReloaded += dropdown.SetFromProperty;
        dropdown.SetFromProperty();
        void Tint()
        {
            if (!dropdown.IsNodeReady()) return;
            var id = property.GetValue(null) as string;
            var selected = MelodyCatalog.Colors.FirstOrDefault(c => c.Id == id) ?? MelodyCatalog.Colors[0];
            if (AccessTools.Field(typeof(NConfigDropdown), "_currentOptionLabel").GetValue(dropdown) is Label label)
                TintLabel(label, Color.FromHtml(selected.Hex));
            foreach (var item in Descendants(dropdown).OfType<NConfigDropdownItem>())
            {
                var color = MelodyCatalog.Colors.First(c => c.Id == (string)item.Data.Value!);
                TintLabel(item.GetNode<Label>("Label"), Color.FromHtml(color.Hex));
            }
        }
        EventHandler changed = (_, _) => Tint();
        dropdown.Ready += Tint;
        config.ConfigChanged += changed;
        config.OnConfigReloaded += Tint;
        dropdown.TreeExiting += () => { config.ConfigChanged -= changed; config.OnConfigReloaded -= Tint; };
        var positioner = new NDropdownPositioner
        {
            CustomMinimumSize = new Vector2(324, 64), FocusMode = Control.FocusModeEnum.None,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd, SizeFlagsVertical = Control.SizeFlags.Fill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var nodeField = AccessTools.Field(typeof(NDropdownPositioner), "_dropdownNode")
            ?? throw new MissingFieldException("BaseLib dropdown positioner API changed.");
        nodeField.SetValue(positioner, dropdown);
        positioner.AddChild(dropdown);
        return positioner;

        void Set(string name, object value)
        {
            var field = AccessTools.Field(typeof(NConfigDropdown), name)
                ?? throw new MissingFieldException("BaseLib NConfigDropdown API changed: " + name);
            if (!field.FieldType.IsInstanceOfType(value)) throw new InvalidOperationException("Unsupported BaseLib dropdown binding: " + name);
            field.SetValue(dropdown, value);
        }
    }

    private static void TintLabel(Label label, Color color)
    {
        // The stock selected-option label has a gold Modulate, which otherwise
        // multiplies the palette RGB (notably turning pink towards red).
        label.Modulate = Colors.White;
        label.SelfModulate = Colors.White;
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", color.V < 0.35f ? Colors.White : Colors.Black);
        label.AddThemeConstantOverride("outline_size", 2);
    }

    private static IEnumerable<Node> Descendants(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
}
