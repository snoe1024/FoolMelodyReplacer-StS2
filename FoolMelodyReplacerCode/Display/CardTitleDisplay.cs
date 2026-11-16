using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

public static class CardTitleDisplay
{
    public static void Reset(Node cardNode)
    {
        var label = cardNode.GetNodeOrNull<Label>("%TitleLabel");
        if (label == null) return;
        var overlay = label.GetNodeOrNull<RichTextLabel>("FMRMelodyTitle");
        if (overlay != null) { overlay.Visible = false; overlay.Text = ""; }
        if (label.HasMeta("fmr_original_color")) label.SelfModulate = label.GetMeta("fmr_original_color").AsColor();
    }

    public static void Update(Node cardNode, CardModel? model)
    {
        var label = cardNode.GetNodeOrNull<Label>("%TitleLabel");
        if (label == null) return;
        var overlay = label.GetNodeOrNull<RichTextLabel>("FMRMelodyTitle");
        var isRichTitle = model != null && (Config.MelodyDisplayConfig.ImagesMode || Config.MelodyDisplayConfig.ColorText) &&
            MelodyCatalog.Targets.Contains("cards/" + model.Id.Entry + ".title") && label.Text == model.Title;
        if (!isRichTitle)
        {
            Reset(cardNode);
            return;
        }
        if (overlay == null)
        {
            label.SetMeta("fmr_original_color", label.SelfModulate);
            overlay = new RichTextLabel
            {
                Name = "FMRMelodyTitle", BbcodeEnabled = true, ScrollActive = false,
                MouseFilter = Control.MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.Off
            };
            label.AddChild(overlay);
        }
        var title = MelodySource.FormatCardTitle(new LocString("cards", model!.Id.Entry + ".title"),label.GetThemeColor("font_outline_color"));
        if (model.IsUpgraded) title += model.MaxUpgradeLevel > 1 ? "+" + model.CurrentUpgradeLevel : "+";
        overlay.AddThemeFontOverride("normal_font", label.GetThemeFont("font"));
        overlay.AddThemeFontSizeOverride("normal_font_size", label.GetThemeFontSize("font_size"));
        overlay.AddThemeColorOverride("default_color", label.GetThemeColor("font_color"));
        overlay.AddThemeColorOverride("font_outline_color", label.GetThemeColor("font_outline_color"));
        overlay.AddThemeConstantOverride("outline_size", label.GetThemeConstant("outline_size"));
        overlay.AddThemeColorOverride("font_shadow_color", label.GetThemeColor("font_shadow_color"));
        foreach (var constant in new[] { "shadow_offset_x", "shadow_offset_y", "shadow_outline_size" })
            overlay.AddThemeConstantOverride(constant, label.GetThemeConstant(constant));
        overlay.TextDirection = label.TextDirection;
        overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        overlay.Scale = Vector2.One;
        overlay.Size = label.Size;
        var padding = overlay.HasThemeStyleboxOverride("normal") ? (StyleBoxEmpty)overlay.GetThemeStylebox("normal") : new StyleBoxEmpty();
        padding.ContentMarginLeft = padding.ContentMarginRight = padding.ContentMarginTop = padding.ContentMarginBottom = 0;
        overlay.AddThemeStyleboxOverride("normal", padding);
        overlay.Text = title;
        // Match the stock title's font size unless the image+text actually exceeds
        // its width. Outline/shadow paint can extend outside the stock Label rect.
        var content = new Vector2(Math.Max(1, overlay.GetContentWidth()), Math.Max(1, overlay.GetContentHeight()));
        var outline = Math.Max(0, label.GetThemeConstant("outline_size"));
        var shadow = Math.Max(0, label.GetThemeConstant("shadow_outline_size")) +
            Math.Max(Math.Abs(label.GetThemeConstant("shadow_offset_x")), Math.Abs(label.GetThemeConstant("shadow_offset_y")));
        var margin = Math.Max(outline, shadow) + 2;
        padding.ContentMarginLeft = padding.ContentMarginRight = padding.ContentMarginTop = padding.ContentMarginBottom = margin;
        var scale = Math.Min(1f, label.Size.X / content.X);
        // RichTextLabel clips its own painting. Reserve actual space for the stroke
        // instead of measuring it, then drawing into an unpadded content-sized rect.
        overlay.Size = content + Vector2.One * (2 * margin);
        overlay.Scale = Vector2.One * Math.Max(0, scale);
        overlay.Visible = true;
        overlay.Position = (label.Size - overlay.Size * overlay.Scale) / 2;
        var original = label.GetMeta("fmr_original_color").AsColor();
        label.SelfModulate = new Color(original.R, original.G, original.B, 0);
    }
}
