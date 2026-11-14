using Godot;
using HarmonyLib;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

public static class DisplayRefresh
{
    internal static readonly Dictionary<ulong, WeakReference<Node>> Symbols = [];
    internal static readonly Dictionary<ulong, (WeakReference<Control> Node, int Melody)> Hovers = [];
    internal static readonly Dictionary<ulong, (WeakReference<Node> Node, object[] Args)> Cards = [];
    private static bool _pending;
    public static void Request()
    {
        if (_pending || !Patch.MelodyPatches.Enabled) return;
        _pending = true;
        Callable.From(Refresh).CallDeferred();
    }

    private static void Refresh()
    {
        _pending = false;
        RuntimeTextures.RefreshCreated();
        foreach (var (id, reference) in Symbols.ToArray())
            if (Alive(reference, out var node)) Try(() => Patch.MelodyPatches.UpdateSymbol(node!));
            else Symbols.Remove(id);
        foreach (var (id, entry) in Hovers.ToArray())
            if (Alive(entry.Node, out var node)) Try(() => Patch.MelodyPatches.UpdateHover(node!, entry.Melody));
            else Hovers.Remove(id);
        foreach (var (id, entry) in Cards.ToArray())
            if (Alive(entry.Node, out var node)) Try(() => AccessTools.Method(node!.GetType(), "UpdateVisuals")?.Invoke(node, entry.Args));
            else Cards.Remove(id);
    }

    private static bool Alive<T>(WeakReference<T> reference, out T? node) where T : Node =>
        reference.TryGetTarget(out node) && GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion() && node.IsInsideTree();
    private static void Try(Action update)
    {
        try { update(); }
        catch (Exception ex) { Patch.MelodyPatches.Warn("Unable to refresh display: " + ex.GetBaseException().Message); }
    }
}
