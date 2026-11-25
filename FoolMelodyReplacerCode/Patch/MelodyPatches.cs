using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Patch;

public static class MelodyPatches
{
    public static bool Enabled { get; private set; }
    private static readonly HashSet<string> Warnings = [];
    public static void Warn(string message)
    {
        if (Warnings.Add(message)) MainFile.Logger.Warn(message);
    }

    public static void Install(Harmony harmony, Func<string, Type?>? resolveType = null, Action<string>? info = null)
    {
        resolveType ??= AccessTools.TypeByName;
        info ??= message => MainFile.Logger.Info(message);
        var symbol = resolveType("MegaCrit.Sts2.Core.Nodes.Combat.NFoolCombatSymbol");
        if (symbol == null)
        {
            info("Fool types are absent; melody display features disabled.");
            return;
        }
        var format = AccessTools.Method(typeof(LocManager), "LoadLocFormatters", Type.EmptyTypes);
        var rawText = AccessTools.Method(typeof(LocTable), nameof(LocTable.GetRawText), [typeof(string)]);
        var visuals = AccessTools.Method(symbol, "_Ready");
        if (format == null || rawText == null || AccessTools.Field(typeof(LocTable), "_name") == null || visuals == null || AccessTools.Field(symbol, "symbolType") == null)
        {
            Warn("Unsupported melody API; display patches disabled."); return;
        }
        harmony.Patch(format, postfix: new HarmonyMethod(typeof(MelodySource).GetMethod(nameof(MelodySource.Register), Type.EmptyTypes)));
        MelodySource.Register();
        harmony.Patch(rawText, postfix: new HarmonyMethod(typeof(MelodyLocalization), nameof(MelodyLocalization.RawTextPostfix)));
        harmony.Patch(visuals, postfix: new HarmonyMethod(typeof(MelodyPatches), nameof(SymbolPostfix)));
        Enabled = true;
        RuntimeTextures.InstallCacheRouting(harmony);
        var epoch = resolveType("MegaCrit.Sts2.Core.Timeline.EpochModel");
        var timelineName = epoch == null ? null : AccessTools.DeclaredMethod(epoch, "GetColoredCardName");
        if (timelineName != null)
            harmony.Patch(timelineName, postfix: new HarmonyMethod(typeof(MelodySource), nameof(MelodySource.TimelineCardNamePostfix)));
        else Warn("Optional timeline card-name method missing; timeline melody replacement unavailable.");
        Optional(harmony, "MegaCrit.Sts2.Core.Nodes.HoverTips.NHoverTipSet", "Init", nameof(HoverPrefix), nameof(HoverPostfix));
        Optional(harmony, "MegaCrit.Sts2.Core.Nodes.Cards.NCard", "UpdateVisuals", null, nameof(CardPostfix));
        Optional(harmony, "MegaCrit.Sts2.Core.Nodes.Cards.NCard", "set_Model", nameof(CardModelPrefix), null);
        foreach (var tag in new[] { "Wah", "Cho", "Ki" })
            Optional(harmony, "MegaCrit.Sts2.Core.Nodes.Vfx.N" + tag + "Vfx", "_Ready", nameof(VfxPrefix), null);
    }

    private static void Optional(Harmony harmony, string type, string method, string? prefix, string? postfix)
    {
        var targetType = AccessTools.TypeByName(type);
        var target = targetType == null ? null : AccessTools.Method(targetType, method);
        if (target == null) { Warn("Optional display method missing: " + type + "." + method); return; }
        harmony.Patch(target, prefix: prefix == null ? null : new HarmonyMethod(typeof(MelodyPatches), prefix),
            postfix: postfix == null ? null : new HarmonyMethod(typeof(MelodyPatches), postfix));
    }

    public static void SymbolPostfix(Node __instance)
    {
        DisplayRefresh.Symbols[__instance.GetInstanceId()] = new WeakReference<Node>(__instance);
        UpdateSymbol(__instance);
    }

    public static void UpdateSymbol(Node node)
    {
        var tag = AccessTools.Field(node.GetType(), "symbolType")?.GetValue(node)?.ToString()?.ToUpperInvariant();
        var i = Array.IndexOf(MelodyCatalog.Tags, tag);
        if (i < 0) return;
        var symbol = node.GetNodeOrNull<TextureRect>("%Symbol");
        var glow = node.GetNodeOrNull<TextureRect>("%Glow");
        if (symbol == null || glow == null) return;
        symbol.Texture = MelodyCatalog.Texture(i);
        var color = MelodyCatalog.Color(i);
        var self = glow.SelfModulate;
        // The scene's pink SelfModulate otherwise multiplies the selected glow color.
        glow.SelfModulate = new Color(1, 1, 1, self.A);
        glow.Modulate = new Color(color.R, color.G, color.B, i == 1 ? 192f / 255 : 128f / 255);
    }

    public static void HoverPrefix(ref IEnumerable<IHoverTip> hoverTips, out IHoverTip[] __state)
    {
        __state = IHoverTip.RemoveDupes(hoverTips).ToArray();
        hoverTips = __state;
    }

    public static void HoverPostfix(Node __instance, IHoverTip[] __state)
    {
        var container = AccessTools.Field(__instance.GetType(), "_textHoverTipContainer")?.GetValue(__instance) as Node;
        if (container == null) return;
        var controls = container.GetChildren().OfType<Control>().ToArray();
        var tips = __state.OfType<HoverTip>().ToArray();
        for (var n = 0; n < Math.Min(controls.Length, tips.Length); n++)
        {
            var melody = MelodyCatalog.MelodyFromId(tips[n].Id);
            if (melody < 0) continue;
            var control = controls[n];
            DisplayRefresh.Hovers[control.GetInstanceId()] = (new WeakReference<Control>(control), melody);
            UpdateHover(control, melody);
        }
    }

    public static void UpdateHover(Control control, int melody)
    {
        var title = control.GetNodeOrNull<Label>("%Title");
        var icon = control.GetNodeOrNull<TextureRect>("%Icon");
        var description = control.GetNodeOrNull<RichTextLabel>("%Description");
        if (title == null || icon == null || description == null) return;
        var tag = MelodyCatalog.Tags[melody];
        var heading = title.GetParent().GetNodeOrNull<RichTextLabel>("FMRMelodyHeading");
        if (Config.MelodyDisplayConfig.ImagesMode || Config.MelodyDisplayConfig.ColorText)
        {
            if (heading == null)
            {
                heading = new RichTextLabel
                {
                    Name = "FMRMelodyHeading", BbcodeEnabled = true, FitContent = true, ScrollActive = false,
                    AutowrapMode = TextServer.AutowrapMode.Off, MouseFilter = Control.MouseFilterEnum.Ignore,
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(260, 30)
                };
                title.GetParent().AddChild(heading);
                title.GetParent().MoveChild(heading, title.GetIndex());
            }
            heading.AddThemeFontOverride("normal_font", title.GetThemeFont("font"));
            heading.AddThemeFontSizeOverride("normal_font_size", title.GetThemeFontSize("font_size"));
            heading.AddThemeColorOverride("default_color", title.GetThemeColor("font_color"));
            heading.TextDirection = title.TextDirection;
            heading.Text = MelodySource.FormatRichHeading(new LocString("static_hover_tips", tag + "_MELODY.title"));
            if (Config.MelodyDisplayConfig.DisplayMode == Config.MelodyDisplayMode.Replace || MelodyCatalog.Name(melody) != MelodyCatalog.NativeName(melody))
                heading.Text += " (" + MelodyCatalog.RichName(melody, MelodyCatalog.NativeName(melody)) + ")";
            heading.Visible = true;
            title.Visible = false;
            icon.Visible = !Config.MelodyDisplayConfig.ImagesMode;
            if (icon.Visible) icon.Texture = MelodyCatalog.Texture(melody);
        }
        else
        {
            if (heading != null) heading.Visible = false;
            title.Visible = icon.Visible = true;
            icon.Texture = MelodyCatalog.Texture(melody);
            title.Text = new LocString("static_hover_tips", tag + "_MELODY.title").GetFormattedText();
            if (MelodyCatalog.Name(melody) != MelodyCatalog.NativeName(melody)) title.Text += " (" + MelodyCatalog.NativeName(melody) + ")";
        }
        description.Text = new LocString("static_hover_tips", tag + "_MELODY.description").GetFormattedText();
        control.ResetSize();
    }

    public static void CardPostfix(Node __instance, object[] __args)
    {
        var model = AccessTools.Property(__instance.GetType(), "Model")?.GetValue(__instance) as MegaCrit.Sts2.Core.Models.CardModel;
        CardTitleDisplay.Update(__instance, model);
        if (model == null) { DisplayRefresh.Cards.Remove(__instance.GetInstanceId()); return; }
        var targetsDescription = MelodyCatalog.Targets.Contains("cards/" + model.Id.Entry + ".description");
        var targetsTitle = MelodyCatalog.Targets.Contains("cards/" + model.Id.Entry + ".title");
        if (!targetsDescription && !targetsTitle) { DisplayRefresh.Cards.Remove(__instance.GetInstanceId()); return; }
        DisplayRefresh.Cards[__instance.GetInstanceId()] = (new WeakReference<Node>(__instance), (object[])__args.Clone());
    }

    public static void CardModelPrefix(Node __instance, MegaCrit.Sts2.Core.Models.CardModel? value)
    {
        var previous = AccessTools.Property(__instance.GetType(), "Model")?.GetValue(__instance);
        if (ReferenceEquals(previous, value)) return;
        CardTitleDisplay.Reset(__instance);
        DisplayRefresh.Cards.Remove(__instance.GetInstanceId());
    }

    public static void VfxPrefix(Node __instance)
    {
        var names = new[] { "NWahVfx", "NChoVfx", "NKiVfx" };
        var i = Array.IndexOf(names, __instance.GetType().Name);
        if (i < 0) return;
        var tag = new[] { "Wah", "Cho", "Ki" }[i];
        var symbol = __instance.GetNodeOrNull<GpuParticles2D>("%" + tag + "Symbol");
        if (symbol != null)
        {
            symbol.Texture = MelodyCatalog.Texture(i);
            if (MelodyCatalog.Color(i).V < 0.3f)
            {
                symbol.UseParentMaterial = false;
                symbol.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Mix };
            }
        }
        var accent = __instance.GetNodeOrNull<GpuParticles2D>("%" + new[] { "AngrySparks", "SmoothLines", "KiSparks" }[i]);
        if (accent?.ProcessMaterial is ParticleProcessMaterial material)
        {
            var copy = (ParticleProcessMaterial)material.Duplicate();
            var color = MelodyCatalog.Color(i);
            copy.Color = new Color(color.R, color.G, color.B, material.Color.A);
            if (color.S < 0.01f) copy.HueVariationMin = copy.HueVariationMax = 0;
            accent.ProcessMaterial = copy;
            if (color.V < 0.3f)
            {
                accent.UseParentMaterial = false;
                accent.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Mix };
            }
        }
    }
}
