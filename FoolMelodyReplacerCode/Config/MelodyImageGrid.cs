using BaseLib.Config;
using Godot;
using FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Config;

public partial class MelodyImageGrid : VBoxContainer
{
    private readonly List<MelodyImageTile> _slots = [];
    private readonly List<(MelodyImage Image, MelodyImageTile Tile)> _candidates = [];
    private readonly List<(string? Tag, BaseLib.Config.UI.NConfigButton Button)> _filters = [];
    private ThumbnailAtlas? _atlas;
    public int LoadedPreviewPages => _atlas?.LoadedPageCount ?? 0;
    private bool _previewDirty=true;
    private Rect2 _lastClip;
    private Vector2 _lastPosition;
    public override void _Process(double delta)
    {
        if(!IsVisibleInTree())return;
        var clip=GetViewport().GetVisibleRect();
        for(var ancestor=GetParent();ancestor!=null;ancestor=ancestor.GetParent())
            if(ancestor is Control control&&control.ClipContents)clip=clip.Intersection(control.GetGlobalRect());
        if(!_previewDirty&&clip==_lastClip&&GlobalPosition==_lastPosition)return;
        _lastClip=clip;_lastPosition=GlobalPosition;_previewDirty=false;
        var budget=8;
        foreach(var (_,tile) in _candidates)
        {
            if(!tile.Visible||tile.PreviewLoaded||!tile.GetGlobalRect().Intersects(clip))continue;
            if(budget--<=0){_previewDirty=true;break;}
            tile.EnsurePreview();
        }
    }
    public override void _ExitTree(){_atlas?.Dispose();_atlas=null;}

    public void FilterByTag(string? tag)
    {
        _previewDirty=true;
        foreach (var (image, tile) in _candidates)
            tile.Visible = tag == null || image.FilterTags.Contains(tag, StringComparer.OrdinalIgnoreCase);
        foreach (var (value, button) in _filters)
            button.SetColor(string.Equals(value, tag, StringComparison.OrdinalIgnoreCase) ? new Color("629CA6") : new Color("344D58"));
    }
    public void Initialize(Action<int, string, int> assign)
    {
        Name = "MelodyImageGrid";
        Resized += ()=>_previewDirty=true;
        _atlas = new ThumbnailAtlas();
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 12);
        AddChild(Heading(MelodyCatalog.Text("CURRENT_IMAGES", "Current melody images"), 28));
        var selected = new HBoxContainer { Name = "CurrentImages", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        selected.AddThemeConstantOverride("separation", 24);
        AddChild(selected);
        for (var i = 0; i < 3; i++)
        {
            var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var label = ModConfig.CreateRawLabelControl(MelodyCatalog.NativeName(i) + " / " + MelodyCatalog.Tags[i], 28);
            label.FitContent = true; label.CustomMinimumSize = new Vector2(0, 44);
            label.Text = "[center]" + MelodyCatalog.Escape(MelodyCatalog.NativeName(i)) + " / " + MelodyCatalog.Tags[i] + "[/center]";
            column.AddChild(label);
            var center = new CenterContainer(); column.AddChild(center);
            var slot = new MelodyImageTile { Name = "MelodySlot" + i };
            slot.Initialize(MelodyDisplayConfig.ConfiguredImage(i), i, assign);
            center.AddChild(slot); _slots.Add(slot); selected.AddChild(column);
        }
        AddChild(new Control { CustomMinimumSize = new Vector2(0, 20), MouseFilter = MouseFilterEnum.Ignore });
        AddChild(Heading(MelodyCatalog.Text("GRID_HELP", "Drag an image onto a melody above. An image already in use is swapped."), 22));
        var browser = new HBoxContainer { Name = "ImageBrowser", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        browser.AddThemeConstantOverride("separation", 16);
        var filters = new VBoxContainer { Name = "ImageFilters", CustomMinimumSize = new Vector2(154, 0) };
        filters.AddThemeConstantOverride("separation", 4);
        browser.AddChild(filters);
        void AddFilter(string? tag)
        {
            var key = tag == null ? "FILTER_ALL" : "FILTER_" + tag.ToUpperInvariant().Replace('-', '_');
            var button = new BaseLib.Config.UI.NConfigButton { Name = "ImageFilter" + _filters.Count, CustomMinimumSize = new Vector2(154, 40), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            button.Initialize(MelodyCatalog.Text(key, tag ?? "All"), () => FilterByTag(tag));
            var label = button.GetNode<Label>("Label");
            label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            button.TooltipText = tag ?? "All";
            label.AddThemeFontSizeOverride("font_size", 20);
            label.AddThemeConstantOverride("outline_size", 3);
            filters.AddChild(button);
            _filters.Add((tag, button));
        }
        AddFilter(null);
        foreach (var tag in MelodyCatalog.Images.SelectMany(image => image.FilterTags).Distinct(StringComparer.OrdinalIgnoreCase)) AddFilter(tag);
        var candidates = new GridContainer { Name = "ImageCandidates", Columns = 10, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        candidates.SortChildren += ()=>_previewDirty=true;
        candidates.AddThemeConstantOverride("h_separation", 8); candidates.AddThemeConstantOverride("v_separation", 8);
        foreach (var image in MelodyCatalog.Images)
        {
            var tile = new MelodyImageTile { Name = image.Id, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            tile.Initialize(image.Id, -1, null, _atlas);
            candidates.AddChild(tile);
            _candidates.Add((image, tile));
        }
        browser.AddChild(candidates);
        AddChild(browser);
        FilterByTag(null);
        Refresh();
    }

    public void Refresh()
    {
        for (var i = 0; i < _slots.Count; i++) _slots[i].ShowImage(MelodyDisplayConfig.ConfiguredImage(i), MelodyCatalog.Color(i));
    }

    private static Control Heading(string text, int size)
    {
        var label = ModConfig.CreateRawLabelControl(text, size);
        label.FitContent = true; label.CustomMinimumSize = new Vector2(0, 44);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return label;
    }
}
