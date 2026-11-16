using System.Globalization;
using System.Reflection;
using System.Text;
using BaseLib.Config;
using Godot;
using FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Config;

public enum MelodyDisplayMode { Original, Alongside, Replace }

public class MelodyDisplayConfig : SimpleModConfig
{
    public static MelodyDisplayMode DisplayMode { get; set; } = MelodyDisplayMode.Alongside;
    public static bool ColorText { get; set; } = false;
    [ConfigIgnore]
    public static bool ImagesMode
    {
        get => DisplayMode != MelodyDisplayMode.Original;
        set => DisplayMode = value ? MelodyDisplayMode.Replace : MelodyDisplayMode.Original;
    }
    private static string _wah = "", _cho = "", _ki = "";
    public static string WahText { get => _wah; set => _wah = Sanitize(value); }
    public static string ChoText { get => _cho; set => _cho = Sanitize(value); }
    public static string KiText { get => _ki; set => _ki = Sanitize(value); }
    public static string WahImage { get; set; } = "original-wah";
    public static string ChoImage { get; set; } = "original-cho";
    public static string KiImage { get; set; } = "original-ki";
    private static string _wahColor = "native-wah", _choColor = "native-cho", _kiColor = "native-ki";
    public static string WahColor { get => _wahColor; set => _wahColor = value == "original" ? "native-wah" : value; }
    public static string ChoColor { get => _choColor; set => _choColor = value == "original" ? "native-cho" : value; }
    public static string KiColor { get => _kiColor; set => _kiColor = value == "original" ? "native-ki" : value; }
    public static string GetText(int i) => i == 0 ? WahText : i == 1 ? ChoText : KiText;
    public static string GetImage(int i) => i == 0 ? WahImage : i == 1 ? ChoImage : KiImage;
    public static string GetColor(int i) => i == 0 ? WahColor : i == 1 ? ChoColor : KiColor;

    public static string Sanitize(string? value)
    {
        var clean = new string((value ?? "").Where(c => !char.IsControl(c) && c != '\u2028' && c != '\u2029').ToArray());
        var elements = StringInfo.GetTextElementEnumerator(clean);
        var result = new StringBuilder();
        for (var i = 0; i < 32 && elements.MoveNext(); i++) result.Append(elements.GetTextElement());
        return result.ToString();
    }

    public static string ConfiguredImage(int melody)
    {
        var id = GetImage(melody);
        return MelodyCatalog.Images.Any(image => image.Id == id) ? id : MelodyCatalog.NativeIds[melody];
    }

    public static bool AssignImage(int target, string imageId, int sourceSlot = -1)
    {
        if (target < 0 || target >= 3 || !MelodyCatalog.Images.Any(image => image.Id == imageId)) return false;
        var previous = ConfiguredImage(target);
        if (previous == imageId) return false;
        var owner = sourceSlot >= 0 && sourceSlot < 3 && sourceSlot != target && ConfiguredImage(sourceSlot) == imageId
            ? sourceSlot : Enumerable.Range(0, 3).FirstOrDefault(i => i != target && ConfiguredImage(i) == imageId, -1);
        if (owner >= 0) SetImage(owner, previous);
        SetImage(target, imageId);
        return true;
    }

    private static void SetImage(int i, string id)
    {
        if (i == 0) WahImage = id;
        else if (i == 1) ChoImage = id;
        else KiImage = id;
    }

    public override void SetupConfigUI(Control optionContainer)
    {
        var ui = new VBoxContainer { Name = "MelodySettings", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var edits = new List<BaseLib.Config.UI.NConfigLineEdit>();
        var dropdowns = new List<BaseLib.Config.UI.NConfigDropdown>();
        ui.AddChild(CreateDropdownOption(Property(nameof(DisplayMode))));
        for (var i = 0; i < 3; i++)
        {
            var melody = i;
            var prefix = i == 0 ? "Wah" : i == 1 ? "Cho" : "Ki";
            var row = CreateLineEditOption(Property(prefix + "Text"));
            var edit = (BaseLib.Config.UI.NConfigLineEdit)row.SettingControl;
            edit.AddThemeFontSizeOverride("font_size", 32);
            edits.Add(edit);
            edit.FocusExited += () => { if (edit.Text != GetText(melody)) edit.Text = GetText(melody); };
            ui.AddChild(row);
        }
        for (var i = 0; i < 3; i++)
        {
            var prefix = i == 0 ? "Wah" : i == 1 ? "Cho" : "Ki";
            var row = CreateStandardOption(p => PaletteDropdown.Create(this, p), Property(prefix + "Color"));
            dropdowns.Add(row.SettingControl.GetChildren().OfType<BaseLib.Config.UI.NConfigDropdown>().Single());
            ui.AddChild(row);
        }
        ui.AddChild(CreateToggleOption(Property(nameof(ColorText))));
        ui.AddChild(new Control { CustomMinimumSize = new Vector2(0, 20), MouseFilter = Control.MouseFilterEnum.Ignore });
        var grid = new MelodyImageGrid();
        grid.Initialize((melody, imageId, sourceSlot) =>
        {
            if (!AssignImage(melody, imageId, sourceSlot)) return;
            Changed();
            Save();
        });
        ui.AddChild(grid);
        void Refresh()
        {
            foreach (var edit in edits) edit.Editable = DisplayMode != MelodyDisplayMode.Replace;
            foreach (var dropdown in dropdowns) dropdown.SetFromProperty();
            grid.Refresh();
        }
        EventHandler changed = (_, _) => Refresh();
        ConfigChanged += changed;
        OnConfigReloaded += Refresh;
        ui.TreeExiting += () => { ConfigChanged -= changed; OnConfigReloaded -= Refresh; };
        AddRestoreDefaultsButton(ui);
        optionContainer.AddChild(ui);
        Refresh();
        SetupFocusNeighbors(optionContainer);
    }

    private static PropertyInfo Property(string name) => typeof(MelodyDisplayConfig).GetProperty(name)!;
}
