using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using SmartFormat;
using SmartFormat.Core.Extensions;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

// Also covers callers that inline or bypass LocString.GetFormattedText.
public sealed class MelodySource : ISource
{
    private static LocManager? _subscribed;
    [ThreadStatic] private static int _cardTitleDepth;
    [ThreadStatic] private static int _richHeadingDepth;
    [ThreadStatic] private static int _titleStyle;

    public static string FormatCardTitle(LocString title,Godot.Color? outlineColor=null)
    {
        var previous=_titleStyle;_titleStyle=TitleTextures.MatchStyle(outlineColor??TitleTextures.ColorForStyle(0));
        _cardTitleDepth++;
        try { return title.GetFormattedText(); }
        finally { _cardTitleDepth--;_titleStyle=previous; }
    }

    public static string FormatRichHeading(LocString title)
    {
        _richHeadingDepth++;
        try { return title.GetFormattedText(); }
        finally { _richHeadingDepth--; }
    }
    public bool TryEvaluateSelector(ISelectorInfo selectorInfo)
    {
        for (var i = 0; i < MelodyCatalog.Tokens.Length; i++)
        {
            var token = MelodyCatalog.Tokens[i];
            if (selectorInfo.SelectorText == token)
            {
                selectorInfo.Result = ImageOrText(i);
                return true;
            }
            if (selectorInfo.SelectorText == token + "Text")
            {
                selectorInfo.Result = _richHeadingDepth > 0 || _cardTitleDepth > 0 ? ImageOrText(i)
                    : Config.MelodyDisplayConfig.DisplayMode == Config.MelodyDisplayMode.Replace ? MelodyCatalog.NativeName(i) : MelodyCatalog.Name(i);
                return true;
            }
        }
        return false;
    }

    private static string ImageOrText(int melody) => _cardTitleDepth > 0 && Config.MelodyDisplayConfig.ImagesMode
        ? MelodyCatalog.Fragment(melody, true, TitleTextures.Path(melody,_titleStyle)) : MelodyCatalog.Fragment(melody, true);

    public static void Register()
    {
        if (AccessTools.Field(typeof(LocManager), "_smartFormatter").GetValue(null) is SmartFormatter formatter) Register(formatter);
        var manager = LocManager.Instance;
        if (manager != null && !ReferenceEquals(manager, _subscribed))
        {
            LocString.SubscribeToLocaleChange(DisplayRefresh.Request);
            _subscribed = manager;
        }
    }

    public static void Register(SmartFormatter formatter)
    {
        if (!formatter.GetSourceExtensions().OfType<MelodySource>().Any()) formatter.AddExtensions(new MelodySource());
    }
}
