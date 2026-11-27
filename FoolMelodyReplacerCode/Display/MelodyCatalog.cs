using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

public sealed record MelodyImage(string Id, string Label, string Category, string Source, string[]? Tags = null, string InlineFit = "ink", int? LogicalSize = null)
{
    public IEnumerable<string> FilterTags => Tags is { Length: > 0 } ? Tags
        : Id.StartsWith("original-", StringComparison.Ordinal) ? ["original"]
        : Id.StartsWith("letter-", StringComparison.Ordinal) ? ["letters", "latin"] : [Category];
}
public sealed record MelodyColor(string Id, string Label, string Hex);

public static class MelodyCatalog
{
    public const string Root = "res://FoolMelodyReplacer/images/";
    public static readonly string[] Tags = ["WAH", "CHO", "KI"];
    public static readonly string[] Tokens = ["MelodyWa", "MelodyCho", "MelodyKi"];
    public static readonly string[] NativeIds = ["original-wah", "original-cho", "original-ki"];
    public static readonly string[] NativeColors = ["native-wah", "native-cho", "native-ki"];
    public static IReadOnlyList<MelodyImage> Images { get; private set; } = [];
    public static IReadOnlyList<MelodyColor> Colors { get; private set; } = [];
    public static HashSet<string> Targets { get; } = [];
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static void Load()
    {
        MelodyLocalization.Load(Godot.FileAccess.GetFileAsString(Root + "localization-rules.json"));
        Images = Read<MelodyImage[]>("catalog.json");
        Colors = Read<MelodyColor[]>("palette.json");
        foreach (var entry in Read<string[]>("targets.json")) Targets.Add(entry);
        if (Images.Select(x => x.Id).Distinct().Count() != Images.Count ||
            Colors.Select(x => x.Id).Distinct().Count() != Colors.Count)
            throw new InvalidDataException("Duplicate image/color ID in melody catalog.");
        foreach (var id in NativeIds)
            if (!Images.Any(x => x.Id == id)) throw new InvalidDataException("Missing original image: " + id);
        foreach (var id in NativeColors)
            if (!Colors.Any(x => x.Id == id)) throw new InvalidDataException("Missing original color: " + id);
        RuntimeTextures.Initialize();
    }

    private static T Read<T>(string name) => JsonSerializer.Deserialize<T>(
        Godot.FileAccess.GetFileAsString(Root + name), JsonOptions)
        ?? throw new InvalidDataException("Invalid melody catalog: " + name);

    // DisplayMode controls inline text; existing HUD/VFX icons always use the saved image.
    public static string ImageId(int melody) => Images.Any(x => x.Id == Config.MelodyDisplayConfig.GetImage(melody))
        ? Config.MelodyDisplayConfig.GetImage(melody) : NativeIds[melody];

    public static string ColorId(int melody)
    {
        var id = Config.MelodyDisplayConfig.GetColor(melody);
        return Colors.Any(x => x.Id == id) ? id : NativeColors[melody];
    }

    public static string ColorHex(int melody) => Colors.First(x => x.Id == ColorId(melody)).Hex;
    public static Color Color(int melody) => Godot.Color.FromHtml(ColorHex(melody));
    public static string Path(int melody, bool inline) => RuntimeTextures.Path(melody, inline ? MelodyTextureKind.Inline : MelodyTextureKind.Symbol);

    public static Texture2D Texture(int melody, bool inline = false)
        => RuntimeTextures.Texture(melody, inline ? MelodyTextureKind.Inline : MelodyTextureKind.Symbol);

    public static string NativeName(int melody) => Text("NAME_" + Tags[melody], Tags[melody]);
    public static string Text(string key, string fallback)
    {
        if (MegaCrit.Sts2.Core.Localization.LocManager.Instance == null) return fallback;
        var loc = MegaCrit.Sts2.Core.Localization.LocString.GetIfExists("settings_ui", "FOOLMELODYREPLACER-" + key + ".title");
        return loc?.GetFormattedText() ?? fallback;
    }
    public static string Name(int melody)
    {
        var value = Config.MelodyDisplayConfig.GetText(melody);
        return string.IsNullOrWhiteSpace(value) ? NativeName(melody) : value;
    }
    public static string Escape(string text) => text.Replace("[", "[lb]");
    public static string RichName(int melody, string? name = null)
    {
        var text = Escape(name ?? Name(melody));
        return Config.MelodyDisplayConfig.ColorText ? "[color=" + ColorHex(melody) + "]" + text + "[/color]" : text;
    }
    public static string Fragment(int melody, bool rich, string? imagePath = null)
    {
        var text = rich ? RichName(melody) : Name(melody);
        if (!rich || !Config.MelodyDisplayConfig.ImagesMode) return text;
        var image = "[img]" + (imagePath ?? Path(melody, true)) + "[/img]";
        return Config.MelodyDisplayConfig.DisplayMode == Config.MelodyDisplayMode.Alongside ? image + text : image;
    }

    public static int MelodyFromId(string? id)
    {
        // Anonymous hover tips are valid in the base game and used by other mods.
        if (string.IsNullOrEmpty(id)) return -1;
        for (var i = 0; i < Tags.Length; i++)
            if (id.Contains("static_hover_tips." + Tags[i] + "_MELODY.", StringComparison.Ordinal)) return i;
        return -1;
    }
}
