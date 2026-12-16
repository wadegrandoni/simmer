using System.Text.RegularExpressions;

namespace Simmer.Core.Parrot.Normalization;

/// <summary>
/// Normalizes transcribed text for consistent scoring.
/// </summary>
public static partial class TextNormalizer
{
    // Regex to remove punctuation (keep alphanumeric and spaces)
    [GeneratedRegex(@"[^\w\s]", RegexOptions.Compiled)]
    private static partial Regex PunctuationPattern();

    // Regex to collapse multiple whitespace
    [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
    private static partial Regex WhitespacePattern();

    /// <summary>
    /// Fully normalizes text for scoring:
    /// 1. Lowercase
    /// 2. Remove punctuation
    /// 3. Normalize whitespace (collapse multiple spaces, trim)
    /// 4. Apply synonym substitutions
    /// </summary>
    /// <param name="text">Raw text to normalize.</param>
    /// <returns>Normalized text.</returns>
    public static string Normalize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        // Step 1: Lowercase
        var result = text.ToLowerInvariant();

        // Step 2: Remove punctuation
        result = PunctuationPattern().Replace(result, " ");

        // Step 3: Collapse whitespace
        result = WhitespacePattern().Replace(result, " ").Trim();

        // Step 4: Apply synonyms
        result = SynonymMap.ApplySynonyms(result);

        return result;
    }

    /// <summary>
    /// Basic normalization without synonym substitution.
    /// </summary>
    /// <param name="text">Raw text to normalize.</param>
    /// <returns>Normalized text without synonyms applied.</returns>
    public static string NormalizeBasic(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        // Step 1: Lowercase
        var result = text.ToLowerInvariant();

        // Step 2: Remove punctuation
        result = PunctuationPattern().Replace(result, " ");

        // Step 3: Collapse whitespace
        result = WhitespacePattern().Replace(result, " ").Trim();

        return result;
    }

    /// <summary>
    /// Checks if the normalized text contains a specific keyword.
    /// </summary>
    /// <param name="text">Text to search (will be normalized).</param>
    /// <param name="keyword">Keyword to find.</param>
    /// <returns>True if keyword is present.</returns>
    public static bool ContainsKeyword(string text, string keyword)
    {
        var normalized = Normalize(text);
        var pattern = $@"\b{Regex.Escape(keyword.ToLowerInvariant())}\b";
        return Regex.IsMatch(normalized, pattern);
    }
}
