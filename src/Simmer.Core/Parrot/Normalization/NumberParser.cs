using System.Text.RegularExpressions;

namespace Simmer.Core.Parrot.Normalization;

/// <summary>
/// Parses number words (0-99) to their integer equivalents.
/// Handles both digit strings and word forms.
/// </summary>
public static partial class NumberParser
{
    private static readonly Dictionary<string, int> WordToNumber = new(StringComparer.OrdinalIgnoreCase)
    {
        // 0-19
        ["zero"] = 0,
        ["oh"] = 0,
        ["o"] = 0,
        ["one"] = 1,
        ["won"] = 1, // Common Whisper mishearing
        ["two"] = 2,
        ["too"] = 2,
        ["to"] = 2, // Common Whisper mishearing
        ["three"] = 3,
        ["tree"] = 3, // Common Whisper mishearing
        ["four"] = 4,
        ["for"] = 4, // Common Whisper mishearing
        ["five"] = 5,
        ["fiver"] = 5, // Radio pronunciation
        ["six"] = 6,
        ["seven"] = 7,
        ["eight"] = 8,
        ["ate"] = 8, // Common Whisper mishearing
        ["appreciate"] = 8, // Whisper mishearing of "eight"
        ["nine"] = 9,
        ["niner"] = 9, // Radio pronunciation
        ["ten"] = 10,
        ["eleven"] = 11,
        ["twelve"] = 12,
        ["thirteen"] = 13,
        ["fourteen"] = 14,
        ["fifteen"] = 15,
        ["sixteen"] = 16,
        ["seventeen"] = 17,
        ["eighteen"] = 18,
        ["nineteen"] = 19,

        // Tens
        ["twenty"] = 20,
        ["thirty"] = 30,
        ["forty"] = 40,
        ["fourty"] = 40, // Common misspelling
        ["fifty"] = 50,
        ["sixty"] = 60,
        ["seventy"] = 70,
        ["eighty"] = 80,
        ["ninety"] = 90
    };

    // Regex to find digit sequences
    [GeneratedRegex(@"\d+", RegexOptions.Compiled)]
    private static partial Regex DigitPattern();

    // Regex to find word boundaries
    [GeneratedRegex(@"[a-zA-Z]+", RegexOptions.Compiled)]
    private static partial Regex WordPattern();

    // Regex for forerunner patterns: "eff one", "eff 1", "f1", "fa", "f one", "F2", "FB", etc.
    // Handles: eff one/two/three, eff 1/2/3, f1/f2/f3, fa/fb/fc, f one/f two/f three, f a/f b/f c
    [GeneratedRegex(@"\b(?:eff\s*(one|two|three|1|2|3)|f\s*(a|b|c|1|2|3|one|two|three))\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ForerunnerPattern();

    /// <summary>
    /// Attempts to parse a number from text (0-99).
    /// Handles: "42", "forty two", "forty-two", etc.
    /// </summary>
    /// <param name="text">Text to parse.</param>
    /// <param name="result">The parsed number if successful.</param>
    /// <returns>True if parsing succeeded.</returns>
    public static bool TryParse(string text, out int result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var trimmed = text.Trim();

        // Check for negative numbers first (invalid for our 0-99 range)
        if (trimmed.StartsWith('-'))
            return false;

        // Normalize: lowercase, replace hyphens with spaces (for compound numbers like forty-two)
        var normalized = trimmed.ToLowerInvariant().Replace("-", " ");

        // Try direct digit parse first
        if (int.TryParse(normalized, out var directResult) && directResult is >= 0 and <= 99)
        {
            result = directResult;
            return true;
        }

        // Try single word lookup
        if (WordToNumber.TryGetValue(normalized, out var singleWord))
        {
            result = singleWord;
            return true;
        }

        // Try compound number (e.g., "forty two", "twenty one")
        var words = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 2)
        {
            // Pattern: tens + ones (e.g., "forty two")
            if (WordToNumber.TryGetValue(words[0], out var tens) && tens >= 20 && tens % 10 == 0 &&
                WordToNumber.TryGetValue(words[1], out var ones) && ones is >= 0 and <= 9)
            {
                result = tens + ones;
                return true;
            }

            // Pattern: single digit + single digit for bib (e.g., "six six" = 66)
            if (WordToNumber.TryGetValue(words[0], out var digit1) && digit1 is >= 0 and <= 9 &&
                WordToNumber.TryGetValue(words[1], out var digit2) && digit2 is >= 0 and <= 9)
            {
                result = digit1 * 10 + digit2;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Extracts all numbers found in the text, in order of appearance.
    /// </summary>
    /// <param name="text">Text to search for numbers.</param>
    /// <returns>List of numbers found in order.</returns>
    public static IReadOnlyList<int> ExtractNumbers(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        var results = new List<(int Position, int Number)>();
        var normalized = text.Trim().ToLowerInvariant().Replace("-", " ");
        var usedPositions = new HashSet<int>();

        // First pass: look for forerunner patterns (eff one, f1, fa, etc.)
        // These return negative values: FA=-1, FB=-2, FC=-3
        // Must run before digit extraction to prevent "1" in "f1" being captured separately
        var forerunnerMatches = ForerunnerPattern().Matches(normalized);

        foreach (Match match in forerunnerMatches)
        {
            var value = ParseForerunnerValue(match);
            if (value != 0)
            {
                results.Add((match.Index, value));
                // Mark all positions covered by this match
                for (int i = match.Index; i < match.Index + match.Length; i++)
                    usedPositions.Add(i);
            }
        }

        // Second pass: extract digit sequences (skip positions used by forerunners)
        // Also combine adjacent single digits that are separated by spaces when it appears
        // that Whisper has spaced out digits within a number (e.g., "9 on 1 0 in" -> 9, 10)
        var digitMatches = DigitPattern().Matches(normalized);
        var digitList = digitMatches
            .Where(m => !usedPositions.Contains(m.Index))
            .ToList();

        for (int i = 0; i < digitList.Count; i++)
        {
            var match = digitList[i];

            // Skip if this digit is part of a forerunner match
            if (usedPositions.Contains(match.Index))
                continue;

            // Check if this is a single digit that could be combined with the next single digit
            // For example: "1 0" in "9 on 1 0 in" should become 10
            // But "5 6" alone should remain as 5 and 6 (two separate bibs)
            if (match.Value.Length == 1 && i + 1 < digitList.Count)
            {
                var nextMatch = digitList[i + 1];

                // Check if the next match is also a single digit and they're adjacent (only whitespace between)
                if (nextMatch.Value.Length == 1)
                {
                    var gapStart = match.Index + match.Length;
                    var gapEnd = nextMatch.Index;
                    var gap = normalized.Substring(gapStart, gapEnd - gapStart);

                    // Only combine if the gap is just whitespace (spaces)
                    if (!string.IsNullOrEmpty(gap) && gap.All(c => c == ' '))
                    {
                        // Check if there's intervening text (letters) between the previous digit and this one
                        // This indicates a word separator like "on", "in", etc.
                        // If so, Whisper likely spaced out digits within a number and we should combine them
                        bool hasPrecedingWord = false;
                        if (i > 0)
                        {
                            var prevMatch = digitList[i - 1];
                            var prevGapStart = prevMatch.Index + prevMatch.Length;
                            var prevGapEnd = match.Index;
                            if (prevGapEnd > prevGapStart)
                            {
                                var prevGap = normalized.Substring(prevGapStart, prevGapEnd - prevGapStart);
                                hasPrecedingWord = prevGap.Any(char.IsLetter);
                            }
                        }
                        else
                        {
                            // No previous digit - check if there's text before this digit
                            if (match.Index > 0)
                            {
                                var textBefore = normalized.Substring(0, match.Index);
                                hasPrecedingWord = textBefore.Any(char.IsLetter);
                            }
                        }

                        // Also check if there's text after the second digit (to handle trailing context)
                        bool hasFollowingWord = false;
                        var endOfPair = nextMatch.Index + nextMatch.Length;
                        if (endOfPair < normalized.Length)
                        {
                            var textAfter = normalized.Substring(endOfPair);
                            hasFollowingWord = textAfter.Any(char.IsLetter);
                        }

                        // Combine the digits if there's contextual word separation
                        // This helps distinguish "9 on 1 0 in" (combine 1 0) from "5 6" (keep separate)
                        if (hasPrecedingWord || hasFollowingWord)
                        {
                            var combinedValue = int.Parse(match.Value) * 10 + int.Parse(nextMatch.Value);

                            // Only accept if the combined value is valid (0-99)
                            if (combinedValue is >= 0 and <= 99)
                            {
                                results.Add((match.Index, combinedValue));

                                // Mark positions as used
                                for (int j = match.Index; j < nextMatch.Index + nextMatch.Length; j++)
                                    usedPositions.Add(j);

                                i++; // Skip the next digit since we combined it
                                continue;
                            }
                        }
                    }
                }
            }

            // Single digit or multi-digit that couldn't be combined
            if (int.TryParse(match.Value, out var num) && num is >= 0 and <= 99)
            {
                results.Add((match.Index, num));
                for (int j = match.Index; j < match.Index + match.Length; j++)
                    usedPositions.Add(j);
            }
        }

        // Third pass: look for word numbers
        var words = WordPattern().Matches(normalized);
        var wordList = words.Select(m => (m.Index, m.Value)).ToList();

        for (int i = 0; i < wordList.Count; i++)
        {
            var (pos, word) = wordList[i];

            // Skip if this position overlaps with already extracted numbers
            if (usedPositions.Contains(pos))
                continue;

            // Try single word number
            if (WordToNumber.TryGetValue(word, out var singleNum))
            {
                // Check for compound: tens + ones
                if (singleNum >= 20 && singleNum % 10 == 0 && i + 1 < wordList.Count)
                {
                    var nextWord = wordList[i + 1].Value;
                    if (WordToNumber.TryGetValue(nextWord, out var ones) && ones is >= 1 and <= 9)
                    {
                        results.Add((pos, singleNum + ones));
                        i++; // Skip the ones word
                        continue;
                    }
                }

                // Check for digit-digit pattern (e.g., "six six")
                if (singleNum is >= 0 and <= 9 && i + 1 < wordList.Count)
                {
                    var nextWord = wordList[i + 1].Value;
                    if (WordToNumber.TryGetValue(nextWord, out var secondDigit) && secondDigit is >= 0 and <= 9)
                    {
                        // Only combine if they're adjacent (no other words between)
                        var gap = wordList[i + 1].Index - (pos + word.Length);
                        if (gap <= 2) // Allow for space/punctuation
                        {
                            results.Add((pos, singleNum * 10 + secondDigit));
                            i++; // Skip the second digit word
                            continue;
                        }
                    }
                }

                // Single number word
                if (singleNum <= 99)
                {
                    results.Add((pos, singleNum));
                }
            }
        }

        // Sort by position and return just the numbers
        return results
            .OrderBy(x => x.Position)
            .Select(x => x.Number)
            .ToList();
    }

    /// <summary>
    /// Checks whether a two-digit bib was spoken digit by digit, e.g. 17 in "1 7", "1-9-1-7" or "one seven on".
    /// <see cref="ExtractNumbers"/> cannot always tell "1 7" (bib 17) from bibs 1 and 7; knowing the expected
    /// bib settles it. Digits separated by another word, as in "1 on 7 in", do not count.
    /// </summary>
    public static bool ContainsSpokenDigits(string text, int bib)
    {
        if (bib is < 10 or > 99 || string.IsNullOrWhiteSpace(text)) return false;

        var digits = text.ToLowerInvariant()
            .Split([' ', '-', ',', '.'], StringSplitOptions.RemoveEmptyEntries)
            .Select(word => word.Length == 1 && char.IsDigit(word[0]) ? word[0] - '0'
                : WordToNumber.TryGetValue(word, out var number) && number <= 9 ? number
                : -1)
            .ToList();

        return digits.Zip(digits.Skip(1)).Any(pair => pair.First == bib / 10 && pair.Second == bib % 10);
    }

    /// <summary>
    /// Parses a forerunner match to its negative value.
    /// FA/eff one → -1, FB/eff two → -2, FC/eff three → -3
    /// </summary>
    private static int ParseForerunnerValue(Match match)
    {
        // Group 1: "eff X" pattern (one/two/three/1/2/3)
        if (match.Groups[1].Success)
        {
            return match.Groups[1].Value.ToLowerInvariant() switch
            {
                "one" or "1" => -1,
                "two" or "2" => -2,
                "three" or "3" => -3,
                _ => 0
            };
        }

        // Group 2: "fX" pattern (a/b/c/1/2/3/one/two/three)
        if (match.Groups[2].Success)
        {
            return match.Groups[2].Value.ToLowerInvariant() switch
            {
                "a" or "1" or "one" => -1,
                "b" or "2" or "two" => -2,
                "c" or "3" or "three" => -3,
                _ => 0
            };
        }

        return 0;
    }
}
