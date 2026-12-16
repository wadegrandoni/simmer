using System.Text.RegularExpressions;

namespace Simmer.Core.Parrot.Normalization;

/// <summary>
/// Maps synonym phrases to canonical forms for scoring.
/// </summary>
public static partial class SynonymMap
{
    /// <summary>
    /// Multi-word synonyms (applied first, order matters).
    /// </summary>
    private static readonly (string Pattern, string Replacement)[] MultiWordSynonyms =
    [
        // "in the gate" variations -> "in"
        ("in the gate", "in"),
        ("in gate", "in"),
        ("into the gate", "in"),
        ("into gate", "in"),
        ("in the start", "in"),

        // "on course" variations -> "on"
        ("on course", "on"),
        ("on the course", "on"),
        ("has started", "on"),
        ("is started", "on"),
    ];

    /// <summary>
    /// Single word synonyms.
    /// </summary>
    private static readonly Dictionary<string, string> SingleWordSynonyms = new(StringComparer.OrdinalIgnoreCase)
    {
        // Start variations
        ["started"] = "on",

        // Interval cross call variations (not for finish controller)
        ["crossed"] = "cross",
        ["crossing"] = "cross",

        // Finish call variations
        ["finished"] = "finish",
        ["finishing"] = "finish",

        // Sight call variations
        ["sighted"] = "sight",
        ["sighting"] = "sight",
        ["visual"] = "sight",
        ["see"] = "sight",
        ["seeing"] = "sight",
        ["seen"] = "sight",

        // Confirmation variations (for jury radio responses)
        ["firm"] = "confirm",
        ["firms"] = "confirm",
    };

    // Regex to match word boundaries
    [GeneratedRegex(@"\b(\w+)\b", RegexOptions.Compiled)]
    private static partial Regex WordBoundaryPattern();

    /// <summary>
    /// Applies synonym substitutions to normalized text.
    /// </summary>
    /// <param name="normalizedText">Text that has already been lowercased and punctuation-removed.</param>
    /// <returns>Text with synonyms replaced.</returns>
    public static string ApplySynonyms(string normalizedText)
    {
        if (string.IsNullOrWhiteSpace(normalizedText))
            return normalizedText;

        var result = normalizedText;

        // Apply multi-word synonyms first (case-insensitive)
        foreach (var (pattern, replacement) in MultiWordSynonyms)
        {
            result = Regex.Replace(result, Regex.Escape(pattern), replacement, RegexOptions.IgnoreCase);
        }

        // Apply single-word synonyms
        result = WordBoundaryPattern().Replace(result, match =>
        {
            var word = match.Value;
            return SingleWordSynonyms.TryGetValue(word, out var replacement)
                ? replacement
                : word;
        });

        return result;
    }

    /// <summary>
    /// Checks if a keyword is present (with synonym support).
    /// </summary>
    /// <param name="text">Text to search.</param>
    /// <param name="keyword">Canonical keyword to find (e.g., "on", "in", "sight", "cross").</param>
    /// <returns>True if the keyword or any of its synonyms is present.</returns>
    public static bool ContainsKeyword(string text, string keyword)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var normalizedText = ApplySynonyms(text.ToLowerInvariant());
        var keywordPattern = $@"\b{Regex.Escape(keyword)}\b";
        return Regex.IsMatch(normalizedText, keywordPattern, RegexOptions.IgnoreCase);
    }
}
