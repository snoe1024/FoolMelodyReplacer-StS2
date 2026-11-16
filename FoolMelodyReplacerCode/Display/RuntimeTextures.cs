using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

public enum MelodyTextureKind { Inline, Symbol, Title }

// Stable resources, bounded by three melodies x (inline + HUD + seven title styles).
// Only requested styles are created. Updating them in place
// also updates existing RichText/HUD/VFX references without disposing a live RID.
public static class RuntimeTextures
{
    public const int InlineScale = 8;
    public const int SymbolScale = 4;
    private sealed class Slot
    {
        public ImageTexture? Texture;
        public string Signature = "";
    }
    private static readonly Dictionary<(int Melody, MelodyTextureKind Kind, int Style), Slot> Slots = [];
    private static readonly Dictionary<string, (int Melody, MelodyTextureKind Kind, int Style)> Paths = CreatePaths();
    private static bool _initialized;
    public static int CachedCount => Slots.Count;

    // Runtime images belong to this mod, not to the game's room-scoped cache.
    // MegaLabelHelper queries that cache while measuring [img] tags. Route those
    // queries directly so room changes cannot Dispose a live inline/title image.
    public static void InstallCacheRouting(Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(AssetCache), nameof(AssetCache.GetTexture2D), [typeof(string)]),
            prefix: new HarmonyMethod(typeof(RuntimeTextures), nameof(CacheTexturePrefix)));
    }

    private static Dictionary<string, (int, MelodyTextureKind, int)> CreatePaths()
    {
        var paths = new Dictionary<string, (int, MelodyTextureKind, int)>(StringComparer.Ordinal);
        for (var melody = 0; melody < 3; melody++)
            foreach (var kind in Enum.GetValues<MelodyTextureKind>())
                for (var style = 0; style < (kind == MelodyTextureKind.Title ? TitleTextures.StyleCount : 1); style++)
                    paths.Add(VirtualPath(melody, kind, style), (melody, kind, style));
        return paths;
    }

    public static bool CacheTexturePrefix(string __0, ref Texture2D __result)
    {
        if (!_initialized || !Paths.TryGetValue(__0, out var key)) return true;
        __result = Ensure(key.Melody, key.Kind, key.Style);
        return false;
    }

    public static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;
        if (Engine.GetMainLoop() is SceneTree tree) tree.Root.TreeExiting += Shutdown;
    }

    public static string Path(int melody, MelodyTextureKind kind,int style=0)
    {
        style=kind==MelodyTextureKind.Title?Math.Clamp(style,0,TitleTextures.StyleCount-1):0;
        var path = VirtualPath(melody, kind,style);
        // Catalog.Load is Godot-bound and initializes the renderer. Pure formatter
        // callers can still construct paths without an initialized Godot process.
        if (_initialized) Ensure(melody, kind,style);
        return path;
    }

    public static Texture2D Texture(int melody, MelodyTextureKind kind,int style=0)
    {
        if (!_initialized) throw new InvalidOperationException("Runtime melody textures are not initialized.");
        return Ensure(melody, kind,kind==MelodyTextureKind.Title?Math.Clamp(style,0,TitleTextures.StyleCount-1):0);
    }

    public static void RefreshCreated()
    {
        foreach (var key in Slots.Keys.ToArray()) Ensure(key.Melody, key.Kind,key.Style);
    }

    private static string VirtualPath(int melody, MelodyTextureKind kind,int style=0) => kind == MelodyTextureKind.Title
        ? $"res://FoolMelodyReplacer/runtime_titles/{MelodyCatalog.Tags[melody].ToLowerInvariant()}-{style}.png"
        : $"res://FoolMelodyReplacer/runtime_images/{MelodyCatalog.Tags[melody].ToLowerInvariant()}-{kind.ToString().ToLowerInvariant()}.png";

    private static ImageTexture Ensure(int melody, MelodyTextureKind kind,int style=0)
    {
        var key = (melody, kind,style);
        if (!Slots.TryGetValue(key, out var slot)) Slots[key] = slot = new Slot();
        var signature = MelodyCatalog.ImageId(melody) + "/" + MelodyCatalog.ColorId(melody);
        if (slot.Texture == null || !GodotObject.IsInstanceValid(slot.Texture) || slot.Signature != signature)
        {
            using var pixels = Render(melody, kind,style);
            if (slot.Texture != null && GodotObject.IsInstanceValid(slot.Texture))
            {
                // Update validates the physical dimensions, before restoring the
                // logical size used by RichTextLabel and the game's size estimator.
                slot.Texture.SetSizeOverride(pixels.GetSize());
                slot.Texture.Update(pixels);
            }
            else slot.Texture = ImageTexture.CreateFromImage(pixels);
            var logical = kind == MelodyTextureKind.Symbol ? 112 : kind == MelodyTextureKind.Title ? 28 : 24;
            slot.Texture.SetSizeOverride(new Vector2I(logical, logical));
            slot.Texture.TakeOverPath(VirtualPath(melody, kind,style));
            slot.Signature = signature;
        }
        return slot.Texture;
    }

    private static Image Render(int melody, MelodyTextureKind kind,int style=0)
    {
        if (kind == MelodyTextureKind.Title)
        {
            using var inline = RenderGlyph(melody,MelodyTextureKind.Inline,true);
            return TitleTextures.Outline(inline,style);
        }
        using var glyph=RenderGlyph(melody,kind,false);
        return kind==MelodyTextureKind.Inline?TextImageEffects.Shadow(glyph):(Image)glyph.Duplicate();
    }

    private static Image RenderGlyph(int melody,MelodyTextureKind kind,bool title)
    {
        var definition = MelodyCatalog.Images.First(image => image.Id == MelodyCatalog.ImageId(melody));
        // Ignore the resource cache: this temporary wrapper must not dispose the
        // source texture currently used by a settings-grid tile.
        using var texture = ResourceLoader.Load<Texture2D>(MelodyCatalog.Root + "source/" + definition.Source, cacheMode: ResourceLoader.CacheMode.Ignore);
        using var source = texture.GetImage();
        if (source.IsCompressed()) source.Decompress();
        source.Convert(Image.Format.Rgba8);
        var inkFit = definition.InlineFit != "canvas";
        var rect = kind == MelodyTextureKind.Inline && inkFit
            ? source.GetUsedRect() : new Rect2I(Vector2I.Zero, source.GetSize());
        using var artwork = source.GetRegion(rect);
        var scale = kind == MelodyTextureKind.Inline ? InlineScale : SymbolScale;
        var canvasSize = (kind == MelodyTextureKind.Inline ? 24 : 112) * scale;
        var logicalSource = definition.LogicalSize ?? source.GetWidth();
        var ratio = kind == MelodyTextureKind.Symbol ? Math.Min(112f, logicalSource) * scale / Math.Max(rect.Size.X, rect.Size.Y)
            : (inkFit ? (title?22f:21f) : (title?24f:22f)) * scale / Math.Max(rect.Size.X, rect.Size.Y);
        var width = Math.Max(1, (int)Math.Round(rect.Size.X * ratio));
        var height = Math.Max(1, (int)Math.Round(rect.Size.Y * ratio));
        artwork.Resize(width, height, Image.Interpolation.Cubic);
        var color = MelodyCatalog.Color(melody);
        var data = artwork.GetData();
        for (var i = 0; i < data.Length; i += 4)
        {
            data[i] = (byte)Math.Round(color.R * 255);
            data[i + 1] = (byte)Math.Round(color.G * 255);
            data[i + 2] = (byte)Math.Round(color.B * 255);
        }
        using var tinted = Image.CreateFromData(width, height, false, Image.Format.Rgba8, data);
        var canvas = Image.CreateEmpty(canvasSize, canvasSize, false, Image.Format.Rgba8);
        canvas.BlitRect(tinted, new Rect2I(0, 0, width, height), new Vector2I((canvasSize - width) / 2, (canvasSize - height) / 2));
        return canvas;
    }

    public static void Shutdown()
    {
        _initialized = false;
        foreach (var slot in Slots.Values)
            if (slot.Texture != null && GodotObject.IsInstanceValid(slot.Texture)) slot.Texture.Dispose();
        Slots.Clear();
    }
}
