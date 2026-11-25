using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using SmartFormat;
using SmartFormat.Core.Extensions;
using System.Text.RegularExpressions;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

// Also covers callers that inline or bypass LocString.GetFormattedText.
public sealed class MelodySource : ISource
{
    private static LocManager? _subscribed;
    [ThreadStatic] private static int _cardTitleDepth;
    [ThreadStatic] private static int _richHeadingDepth;
    [ThreadStatic] private static int _titleStyle;
    private static readonly Regex PlainToken = new(@"\{Melody(Wa|Cho|Ki)Text\}", RegexOptions.Compiled);

    private static string PlainName(int melody) => Config.MelodyDisplayConfig.DisplayMode == Config.MelodyDisplayMode.Replace
        ? MelodyCatalog.NativeName(melody) : MelodyCatalog.Name(melody);

    // EpochModel embeds raw card titles as formatter arguments; SmartFormat does
    // not recursively evaluate those argument values. Resolve only our tokens in
    // one pass, keeping the timeline's rarity tags and escaping literal user text.
    public static void TimelineCardNamePostfix(ref string __result)
        => __result = PlainToken.Replace(__result, match => MelodyCatalog.Escape(PlainName(
            match.Groups[1].Value == "Wa" ? 0 : match.Groups[1].Value == "Cho" ? 1 : 2)));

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
                    : PlainName(i);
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
