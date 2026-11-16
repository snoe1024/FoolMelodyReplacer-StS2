using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

// Modify the text returned by the running game; never merge old paragraphs over its tables.
public static class MelodyLocalization
{
    public sealed record Span(int Start, int Length, int Melody);
    public sealed record Rule(string Table, string Key, string Sha256, Span[] Spans);
    public sealed record Manifest(int Schema, Rule[] Entries);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static Dictionary<string, Dictionary<string, Rule>> _rules = [];
    private sealed record CachedText(string Plain, string Colored);
    private static readonly ConcurrentDictionary<(string Target, string Raw), CachedText> Cache = new();
    private static readonly Regex GoldText = new(@"\[gold\]([^\[\]]*)\[/gold\]", RegexOptions.Compiled);
    private static readonly Regex MelodyToken = new(@"(\{Melody(?:Wa|Cho|Ki)(?:Text)?\})", RegexOptions.Compiled);

    // The game's gold custom effect overwrites [color] even when nested inside it.
    // Known source spans are either outside all tags or inside a simple gold scope.
    private static string SeparateGold(string text) => GoldText.Replace(text, match =>
    {
        var body = match.Groups[1].Value;
        if (!MelodyToken.IsMatch(body)) return match.Value;
        return string.Concat(MelodyToken.Split(body).Select(part => part.Length == 0 ? ""
            : MelodyToken.IsMatch(part) ? part : "[gold]" + part + "[/gold]"));
    });
    private static string Select(CachedText text) => Config.MelodyDisplayConfig.ColorText ? text.Colored : text.Plain;

    public static void Load(string json)
    {
        var manifest = JsonSerializer.Deserialize<Manifest>(json, JsonOptions)
            ?? throw new InvalidDataException("Missing melody localization rules.");
        if (manifest.Schema != 1) throw new InvalidDataException("Unsupported melody localization rule schema.");
        _rules = manifest.Entries.GroupBy(rule => rule.Table + "/" + rule.Key)
            .ToDictionary(group => group.Key, group => group.ToDictionary(rule => rule.Sha256, StringComparer.OrdinalIgnoreCase));
        Cache.Clear();
    }

    public static string Rewrite(string table, string key, string raw)
    {
        var target = table + "/" + key;
        if (!_rules.TryGetValue(target, out var candidates)) return raw;
        if (raw.Contains("{Melody", StringComparison.Ordinal)) return Config.MelodyDisplayConfig.ColorText ? SeparateGold(raw) : raw;
        if (Cache.TryGetValue((target, raw), out var cached)) return Select(cached);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
        // Unknown game/translation updates retain the actual text, without guessing name boundaries.
        if (!candidates.TryGetValue(hash, out var rule)) return raw;
        var result = new StringBuilder(raw.Length + rule.Spans.Length * 16);
        var offset = 0;
        foreach (var span in rule.Spans)
        {
            if (span.Start < offset || span.Length < 1 || span.Start + span.Length > raw.Length || span.Melody is < 0 or > 2)
                throw new InvalidDataException("Invalid melody localization span: " + target);
            result.Append(raw, offset, span.Start - offset);
            result.Append('{').Append(MelodyCatalog.Tokens[span.Melody]);
            if (key.EndsWith(".title", StringComparison.Ordinal)) result.Append("Text");
            result.Append('}');
            offset = span.Start + span.Length;
        }
        result.Append(raw, offset, raw.Length - offset);
        var rewritten = result.ToString();
        var prepared = new CachedText(rewritten, SeparateGold(rewritten));
        Cache.TryAdd((target, raw), prepared);
        return Select(prepared);
    }

    public static void RawTextPostfix(string ____name, string key, ref string __result)
        => __result = Rewrite(____name, key, __result);
}
