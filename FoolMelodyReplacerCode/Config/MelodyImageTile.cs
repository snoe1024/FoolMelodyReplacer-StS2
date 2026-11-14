using Godot;
using FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Config;

public partial class MelodyImageTile : PanelContainer
{
    private const string PayloadKind = "FoolMelodyReplacer.image.v1";
    public string ImageId { get; private set; } = "";
    public int MelodySlot { get; private set; } = -1;
    private Action<int, string, int>? _assign;
    private TextureRect? _image;
    private Color _tint=Colors.White;
    public bool PreviewLoaded => _image?.Texture != null;
    private Texture2D? _thumbnail;
    private ThumbnailAtlas? _atlas;
    private Color _border = new("66727D");

    public MelodyImageTile()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.All;
        FocusEntered += () => { EnsurePreview();RefreshFrame(); };
        FocusExited += RefreshFrame;
    }

    public void Initialize(string imageId, int melodySlot, Action<int, string, int>? assign, ThumbnailAtlas? atlas = null)
    {
        MelodySlot = melodySlot; _assign = assign; _atlas = atlas;
        CustomMinimumSize = melodySlot >= 0 ? new Vector2(128, 128) : new Vector2(60, 60);
        ShowImage(imageId, Colors.White);
    }

    public void ShowImage(string imageId, Color tint)
    {
        var image = MelodyCatalog.Images.First(entry => entry.Id == imageId);
        _tint=tint;
        if(_atlas != null&&!PreviewLoaded)
        {
            ImageId=imageId;SetTooltip(image);return;
        }
        _image ??= CreateImageControl();
        if (_thumbnail == null || !GodotObject.IsInstanceValid(_thumbnail) || ImageId != imageId)
        {
            var previous = _thumbnail;
            if(_atlas != null) _thumbnail = _atlas.Texture(imageId);
            else
            {
                using var source = ResourceLoader.Load<Texture2D>(MelodyCatalog.Root + "source/" + image.Source, cacheMode: ResourceLoader.CacheMode.Ignore);
                using var pixels = source.GetImage();
                if (pixels.IsCompressed()) pixels.Decompress();
                var size = MelodySlot >= 0 ? 256 : 128;
                pixels.Resize(size, size, Image.Interpolation.Lanczos);
                _thumbnail = ImageTexture.CreateFromImage(pixels);
            }
            _image.Texture = _thumbnail;
            if (previous != null && GodotObject.IsInstanceValid(previous)) previous.Dispose();
        }
        ImageId = imageId;
        _image.SelfModulate = tint;
        SetTooltip(image);
        _border = MelodySlot >= 0 ? tint : new Color("66727D");
        RefreshFrame();
    }

    private void SetTooltip(MelodyImage image)
    {
        TooltipText = image.Category + " / " + image.Label;
        if (image.Tags is { Length: > 0 }) TooltipText += "\n" + string.Join(", ", image.Tags);
    }

    private TextureRect CreateImageControl()
    {
        var image=new TextureRect{ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=MouseFilterEnum.Ignore};
        AddChild(image);return image;
    }

    public void EnsurePreview()
    {
        if(PreviewLoaded||string.IsNullOrEmpty(ImageId))return;
        _image ??= CreateImageControl();
        // A non-null image control alone does not mark a preview as loaded.
        if(_atlas!=null)
        {
            _thumbnail=_atlas.Texture(ImageId);_image.Texture=_thumbnail;_image.SelfModulate=_tint;RefreshFrame();
        }
        else ShowImage(ImageId,_tint);
    }

    public override void _ExitTree()
    {
        if(_image!=null)_image.Texture = null;
        if (_thumbnail != null && GodotObject.IsInstanceValid(_thumbnail)) _thumbnail.Dispose();
        _thumbnail = null;
    }

    private void RefreshFrame()
    {
        var frame = new StyleBoxFlat
        {
            // A mid-tone target background keeps both white and black palette choices visible.
            BgColor = MelodySlot >= 0 ? new Color("63717C") : new Color("17222B"),
            BorderColor = IsInsideTree() && HasFocus() ? new Color("E8D29F") : _border
        };
        frame.SetBorderWidthAll(2); frame.SetCornerRadiusAll(6);
        frame.ContentMarginLeft = frame.ContentMarginRight = frame.ContentMarginTop = frame.ContentMarginBottom = MelodySlot >= 0 ? 12 : 6;
        AddThemeStyleboxOverride("panel", frame);
    }

    public static Variant Payload(string imageId, int sourceSlot = -1) => new Godot.Collections.Dictionary
    {
        ["kind"] = PayloadKind, ["image"] = imageId, ["slot"] = sourceSlot
    };

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (string.IsNullOrEmpty(ImageId)) return default;
        EnsurePreview();
        var preview = new Control { MouseFilter = MouseFilterEnum.Ignore };
        var image = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Texture = _image!.Texture, SelfModulate = _image.SelfModulate, CustomMinimumSize = new Vector2(88, 88),
            Size = new Vector2(88, 88), Position = new Vector2(-44, -44),
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
        };
        // Godot places the preview root at the cursor; offset its child by half its size.
        preview.AddChild(image);
        SetDragPreview(preview);
        return Payload(ImageId, MelodySlot);
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) =>
        MelodySlot >= 0 && _assign != null && TryRead(data, out _, out _);

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (MelodySlot >= 0 && _assign != null && TryRead(data, out var image, out var slot)) _assign(MelodySlot, image, slot);
    }

    private static bool TryRead(Variant data, out string imageId, out int sourceSlot)
    {
        imageId = ""; sourceSlot = -1;
        if (data.VariantType != Variant.Type.Dictionary) return false;
        var payload = data.AsGodotDictionary();
        if (!payload.TryGetValue("kind", out var kind) || kind.VariantType != Variant.Type.String || kind.AsString() != PayloadKind ||
            !payload.TryGetValue("image", out var image) || image.VariantType != Variant.Type.String) return false;
        imageId = image.AsString();
        if (payload.TryGetValue("slot", out var slot) && slot.VariantType == Variant.Type.Int) sourceSlot = slot.AsInt32();
        var id = imageId;
        return MelodyCatalog.Images.Any(entry => entry.Id == id);
    }
}
