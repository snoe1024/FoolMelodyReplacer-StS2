using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

// Modify the text returned by the running game; never merge old paragraphs over its tables.
public static class MelodyLocalization
{
    public sealed record Span(int Start, int Length, int Melody);
    public sealed record Rule(string Table, string Key, string Sha256, Span[] Spans);
    public sealed record Manifest(int Schema, Rule[] Entries);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static Dictionary<string, Dictionary<string, Rule>> _rules = [];
    private static readonly ConcurrentDictionary<(string Target, string Raw), string> Cache = new();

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
        if (!_rules.TryGetValue(target, out var candidates) || raw.Contains("{Melody", StringComparison.Ordinal)) return raw;
        if (Cache.TryGetValue((target, raw), out var cached)) return cached;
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
        Cache.TryAdd((target, raw), rewritten);
        return rewritten;
    }

    public static void RawTextPostfix(string ____name, string key, ref string __result)
        => __result = Rewrite(____name, key, __result);
}
