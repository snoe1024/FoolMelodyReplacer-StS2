using System.Text.Json;
using Godot;
using FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Config;

public sealed class ThumbnailAtlas : IDisposable
{
    public sealed record Entry(string Id, int Page, int X, int Y);
    public sealed record Layout(int Size, string[] Pages, Entry[] Entries);
    private readonly Layout _layout;
    private readonly Dictionary<string, Entry> _entries;
    private readonly Dictionary<int, Texture2D> _pages = [];
    public int LoadedPageCount => _pages.Count;

    public ThumbnailAtlas()
    {
        _layout=JsonSerializer.Deserialize<Layout>(Godot.FileAccess.GetFileAsString(MelodyCatalog.Root+"previews/atlas.json"),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})
            ?? throw new InvalidDataException("Missing preview atlas. Run an asset build.");
        _entries=_layout.Entries.ToDictionary(e=>e.Id);
    }

    public AtlasTexture Texture(string id)
    {
        var entry=_entries[id];
        if(!_pages.TryGetValue(entry.Page,out var page))
            _pages[entry.Page]=page=ResourceLoader.Load<Texture2D>(MelodyCatalog.Root+"previews/"+_layout.Pages[entry.Page],cacheMode:ResourceLoader.CacheMode.Ignore);
        return new AtlasTexture{Atlas=page,Region=new Rect2(entry.X,entry.Y,_layout.Size,_layout.Size),FilterClip=true};
    }

    public void Dispose()
    {
        foreach(var page in _pages.Values)if(GodotObject.IsInstanceValid(page))page.Dispose();
        _pages.Clear();
    }
}
