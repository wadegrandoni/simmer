using Simmer.Core.Parrot.Normalization;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Simulation;

namespace Simmer.Core.Parrot.Services;

/// <summary>
/// Implementation of parrot scoring rules.
/// </summary>
public class ParrotScoringService : IParrotScoringService
{
    /// <inheritdoc />
    public ParrotScore Score(TranscriptionResult transcription, ExpectedCall expected, TimeSpan windowDuration)
    {
        if (!transcription.Success)
        {
            return new ParrotScore
            {
                Passed = false,
                Reason = $"Transcription failed: {transcription.Error}",
                CallType = expected.Type,
                TranscribedText = transcription.Text,
                NormalizedText = string.Empty,
                ExpectedCall = expected,
                TranscriptionTime = transcription.ProcessingTime,
                WindowDuration = windowDuration,
                Timestamp = DateTime.UtcNow
            };
        }

        return expected.Type switch
        {
            ParrotType.StartCall => expected.SecondaryBib != null
                ? ScoreStartCall(
                    transcription.Text,
                    expected.PrimaryBib,
                    expected.SecondaryBib.Value,
                    transcription.ProcessingTime,
                    windowDuration)
                : ScoreSingleBibStartCall(
                    transcription.Text,
                    expected,
                    transcription.ProcessingTime,
                    windowDuration),
            ParrotType.FinishSight => ScoreSightCall(
                transcription.Text,
                expected.PrimaryBib,
                transcription.ProcessingTime,
                windowDuration),
            ParrotType.FinishCross => ScoreCrossCall(
                transcription.Text,
                expected.PrimaryBib,
                transcription.ProcessingTime,
                windowDuration),
            ParrotType.JuryRadio => ScoreJuryRadioCall(
                transcription,
                expected,
                windowDuration),
            ParrotType.FalseStartInquiry => ScoreFalseInquiryCall(
                transcription.Text,
                expected,
                transcription.ProcessingTime,
                windowDuration,
                isStart: true),
            ParrotType.FalseFinishInquiry => ScoreFalseInquiryCall(
                transcription.Text,
                expected,
                transcription.ProcessingTime,
                windowDuration,
                isStart: false),
            ParrotType.JuryNoResponse => ScoreNoResponseCall(
                transcription,
                expected,
                windowDuration),
            ParrotType.ProvisionalStartConfirm => ScoreJuryRadioCall(
                transcription,
                expected,
                windowDuration),
            ParrotType.HandTimeStart or ParrotType.HandTimeFinish => ScoreHandTimeCall(
                transcription,
                expected,
                windowDuration),
            _ => throw new ArgumentOutOfRangeException(nameof(expected), "Unknown parrot type")
        };
    }

    /// <inheritdoc />
    public ParrotScore ScoreStartCall(string text, Bib onBib, Bib inBib, TimeSpan transcriptionTime, TimeSpan windowDuration)
    {
        var normalized = TextNormalizer.Normalize(text);
        var numbers = NumberParser.ExtractNumbers(normalized);

        var expectedOnBib = GetNumericBib(onBib);
        var expectedInBib = GetNumericBib(inBib);

        var breakdown = new ScoreBreakdown
        {
            OnKeywordFound = TextNormalizer.ContainsKeyword(text, "on"),
            InKeywordFound = TextNormalizer.ContainsKeyword(text, "in"),
            DetectedNumbers = numbers.ToList()
        };

        bool passed;
        string reason;

        // Check if at least one expected bib number was heard (lenient scoring)
        var hasOnBib = ContainsBibMatch(numbers, normalized, expectedOnBib);
        var hasInBib = ContainsBibMatch(numbers, normalized, expectedInBib);

        if (numbers.Count >= 2)
        {
            breakdown = breakdown with
            {
                DetectedOnBib = numbers[0],
                DetectedInBib = numbers[1]
            };
        }
        else if (numbers.Count == 1)
        {
            breakdown = breakdown with { DetectedOnBib = numbers[0] };
        }

        if (hasOnBib && hasInBib)
        {
            passed = true;
            reason = "Correct start call";
            breakdown = breakdown with { BibOrderCorrect = true };
        }
        else if (hasOnBib || hasInBib)
        {
            passed = true;
            reason = hasOnBib
                ? $"Heard 'on' bib ({expectedOnBib}), missed 'in' bib ({expectedInBib})"
                : $"Heard 'in' bib ({expectedInBib}), missed 'on' bib ({expectedOnBib})";
        }
        else if (breakdown.OnKeywordFound && breakdown.InKeywordFound)
        {
            passed = true;
            reason = "Heard 'on' and 'in' keywords";
        }
        else
        {
            passed = false;
            reason = numbers.Count == 0
                ? "No bib numbers found"
                : $"Wrong bibs: heard {string.Join(", ", numbers)}, expected {expectedOnBib}, {expectedInBib}";
        }

        return new ParrotScore
        {
            Passed = passed,
            Reason = reason,
            CallType = ParrotType.StartCall,
            TranscribedText = text,
            NormalizedText = normalized,
            ExpectedCall = new ExpectedCall
            {
                Type = ParrotType.StartCall,
                PrimaryBib = onBib,
                SecondaryBib = inBib,
                ExpectedPhrase = $"{onBib.DisplayValue} on, {inBib.DisplayValue} in",
                PromptId = Guid.Empty
            },
            TranscriptionTime = transcriptionTime,
            WindowDuration = windowDuration,
            Breakdown = breakdown,
            Timestamp = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Scores a single-bib start call for provisional starts where only the racer
    /// in gate is announced (no "next" racer). Only validates primary bib and "in" keyword.
    /// </summary>
    private ParrotScore ScoreSingleBibStartCall(string text, ExpectedCall expected, TimeSpan transcriptionTime, TimeSpan windowDuration)
    {
        var normalized = TextNormalizer.Normalize(text);
        var numbers = NumberParser.ExtractNumbers(normalized);
        var expectedBibNum = GetNumericBib(expected.PrimaryBib);

        var breakdown = new ScoreBreakdown
        {
            InKeywordFound = TextNormalizer.ContainsKeyword(text, "in"),
            DetectedNumbers = numbers.ToList()
        };

        bool passed;
        string reason;

        var hasCorrectBib = ContainsBibMatch(numbers, normalized, expectedBibNum);

        if (numbers.Count > 0)
        {
            breakdown = breakdown with { DetectedBib = numbers[0] };
        }

        if (hasCorrectBib && breakdown.InKeywordFound)
        {
            passed = true;
            reason = "Correct provisional start call";
        }
        else if (hasCorrectBib)
        {
            passed = true;
            reason = "Heard correct bib number";
        }
        else if (breakdown.InKeywordFound)
        {
            passed = true;
            reason = "Heard 'in' keyword";
        }
        else
        {
            passed = false;
            reason = numbers.Count == 0
                ? "No bib number or 'in' keyword found"
                : $"Wrong bib: heard {numbers[0]}, expected {expectedBibNum}";
        }

        return new ParrotScore
        {
            Passed = passed,
            Reason = reason,
            CallType = ParrotType.StartCall,
            TranscribedText = text,
            NormalizedText = normalized,
            ExpectedCall = expected,
            TranscriptionTime = transcriptionTime,
            WindowDuration = windowDuration,
            Breakdown = breakdown,
            Timestamp = DateTime.UtcNow
        };
    }

    /// <inheritdoc />
    public ParrotScore ScoreSightCall(string text, Bib expectedBib, TimeSpan transcriptionTime, TimeSpan windowDuration)
    {
        var normalized = TextNormalizer.Normalize(text);
        var numbers = NumberParser.ExtractNumbers(normalized);
        var expectedBibNum = GetNumericBib(expectedBib);

        var breakdown = new ScoreBreakdown
        {
            SightKeywordFound = TextNormalizer.ContainsKeyword(text, "sight"),
            DetectedNumbers = numbers.ToList()
        };

        bool passed;
        string reason;

        // Lenient scoring: pass if keyword "sight"/"site" heard OR correct bib number heard
        var hasSightKeyword = breakdown.SightKeywordFound || TextNormalizer.ContainsKeyword(text, "site");
        var hasCorrectBib = ContainsBibMatch(numbers, normalized, expectedBibNum);

        if (numbers.Count > 0)
        {
            breakdown = breakdown with { DetectedBib = numbers[0] };
        }

        if (hasCorrectBib)
        {
            passed = true;
            reason = "Correct sight call";
        }
        else if (hasSightKeyword)
        {
            passed = true;
            reason = "Heard 'sight' keyword";
        }
        else
        {
            passed = false;
            reason = numbers.Count == 0
                ? "No 'sight' keyword or bib number found"
                : $"Wrong bib: heard {numbers[0]}, expected {expectedBibNum}";
        }

        return new ParrotScore
        {
            Passed = passed,
            Reason = reason,
            CallType = ParrotType.FinishSight,
            TranscribedText = text,
            NormalizedText = normalized,
            ExpectedCall = new ExpectedCall
            {
                Type = ParrotType.FinishSight,
                PrimaryBib = expectedBib,
                ExpectedPhrase = $"sight {expectedBib.DisplayValue}",
                PromptId = Guid.Empty
            },
            TranscriptionTime = transcriptionTime,
            WindowDuration = windowDuration,
            Breakdown = breakdown,
            Timestamp = DateTime.UtcNow
        };
    }

    /// <inheritdoc />
    public ParrotScore ScoreCrossCall(string text, Bib expectedBib, TimeSpan transcriptionTime, TimeSpan windowDuration)
    {
        var normalized = TextNormalizer.Normalize(text);
        var numbers = NumberParser.ExtractNumbers(normalized);
        var expectedBibNum = GetNumericBib(expectedBib);

        // Check for "finish" keyword
        var breakdown = new ScoreBreakdown
        {
            FinishKeywordFound = TextNormalizer.ContainsKeyword(text, "finish"),
            DetectedNumbers = numbers.ToList()
        };

        bool passed;
        string reason;

        // Lenient scoring: pass if "finish" keyword heard OR correct bib number heard
        var hasFinishKeyword = breakdown.FinishKeywordFound;
        var hasCorrectBib = ContainsBibMatch(numbers, normalized, expectedBibNum);

        if (numbers.Count > 0)
        {
            breakdown = breakdown with { DetectedBib = numbers[0] };
        }

        if (hasCorrectBib)
        {
            passed = true;
            reason = "Correct finish call";
        }
        else if (hasFinishKeyword)
        {
            passed = true;
            reason = "Heard 'finish' keyword";
        }
        else
        {
            passed = false;
            reason = numbers.Count == 0
                ? "No 'finish' keyword or bib number found"
                : $"Wrong bib: heard {numbers[0]}, expected {expectedBibNum}";
        }

        return new ParrotScore
        {
            Passed = passed,
            Reason = reason,
            CallType = ParrotType.FinishCross,
            TranscribedText = text,
            NormalizedText = normalized,
            ExpectedCall = new ExpectedCall
            {
                Type = ParrotType.FinishCross,
                PrimaryBib = expectedBib,
                ExpectedPhrase = $"finish {expectedBib.DisplayValue}",
                PromptId = Guid.Empty
            },
            TranscriptionTime = transcriptionTime,
            WindowDuration = windowDuration,
            Breakdown = breakdown,
            Timestamp = DateTime.UtcNow
        };
    }

    /// <inheritdoc />
    public ParrotScore ScoreJuryRadioCall(TranscriptionResult transcription, ExpectedCall expected, TimeSpan windowDuration)
    {
        var normalized = TextNormalizer.Normalize(transcription.Text);
        var numbers = NumberParser.ExtractNumbers(normalized);
        var expectedBibNum = GetNumericBib(expected.PrimaryBib);

        // Helper to create a failed score
        ParrotScore Fail(string reason) => new()
        {
            Passed = false,
            Reason = reason,
            CallType = ParrotType.JuryRadio,
            TranscribedText = transcription.Text,
            NormalizedText = normalized,
            ExpectedCall = expected,
            TranscriptionTime = transcription.ProcessingTime,
            WindowDuration = windowDuration,
            Timestamp = DateTime.UtcNow
        };

        // Check PTT requirement first (hard gate)
        if (expected.RequiresPttHeld && !transcription.PttHeld)
        {
            return Fail("Push-to-talk was not held");
        }

        // Check for required bib number
        var requiredMentions = expected.RequiredBibMentions > 0 ? expected.RequiredBibMentions : 1;
        var bibMentionCount = numbers.Count(n => BibMatches(n, expectedBibNum));

        if (bibMentionCount < requiredMentions)
        {
            if (bibMentionCount == 0)
            {
                return Fail($"Bib number {expected.PrimaryBib.DisplayValue} not found in response");
            }
            return Fail($"Bib mentioned {bibMentionCount} time(s), expected {requiredMentions}");
        }

        // Check for required keywords (stem matching - "abandon" matches "abandoned")
        var keywords = expected.ExpectedPhraseKeywords ?? Array.Empty<string>();
        var missingKeywords = new List<string>();
        foreach (var keyword in keywords)
        {
            if (!ContainsKeywordStem(normalized, keyword))
            {
                missingKeywords.Add(keyword);
            }
        }

        if (missingKeywords.Count > 0)
        {
            return Fail($"Missing keywords: {string.Join(", ", missingKeywords)}");
        }

        // All checks passed
        return new ParrotScore
        {
            Passed = true,
            Reason = "Correct Jury radio call",
            CallType = ParrotType.JuryRadio,
            TranscribedText = transcription.Text,
            NormalizedText = normalized,
            ExpectedCall = expected,
            TranscriptionTime = transcription.ProcessingTime,
            WindowDuration = windowDuration,
            Timestamp = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Scores a false start/finish inquiry call from the operator.
    /// The operator should say "Starter report last skier started" or
    /// "Finisher report last skier finished".
    /// </summary>
    public ParrotScore ScoreFalseInquiryCall(
        string text,
        ExpectedCall expected,
        TimeSpan transcriptionTime,
        TimeSpan windowDuration,
        bool isStart)
    {
        var normalized = TextNormalizer.Normalize(text);

        // Check for required keywords: "report", "last", and context ("start"/"started"/"on"/"course" or "finish"/"finished")
        // Note: "started" gets normalized to "on" by SynonymMap, so we check for both
        var hasReport = TextNormalizer.ContainsKeyword(text, "report");
        var hasLast = TextNormalizer.ContainsKeyword(text, "last");
        var hasContext = isStart
            ? (TextNormalizer.ContainsKeyword(text, "start") ||
               TextNormalizer.ContainsKeyword(text, "started") ||
               TextNormalizer.ContainsKeyword(text, "on") ||
               TextNormalizer.ContainsKeyword(text, "course"))
            : (TextNormalizer.ContainsKeyword(text, "finish") ||
               TextNormalizer.ContainsKeyword(text, "finished"));

        // Lenient scoring: pass if (report && last && context) or (last && context) for flexibility
        bool passed = (hasReport && hasLast && hasContext) || (hasLast && hasContext);
        string reason = passed
            ? "Correct inquiry"
            : $"Missing keywords - need 'last' and context";

        return new ParrotScore
        {
            Passed = passed,
            Reason = reason,
            CallType = expected.Type,
            TranscribedText = text,
            NormalizedText = normalized,
            ExpectedCall = expected,
            TranscriptionTime = transcriptionTime,
            WindowDuration = windowDuration,
            Timestamp = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Scores a "no response" call where the operator should NOT respond.
    /// Used for DSQ announcements - any PTT activation is a failure.
    /// </summary>
    private ParrotScore ScoreNoResponseCall(TranscriptionResult transcription, ExpectedCall expected, TimeSpan windowDuration)
    {
        var normalized = TextNormalizer.Normalize(transcription.Text);

        // Pass if operator did NOT hold PTT (stayed silent)
        var passed = !transcription.PttHeld;
        var reason = passed
            ? "Correctly did not respond"
            : "Operator responded when no response was expected";

        return new ParrotScore
        {
            Passed = passed,
            Reason = reason,
            CallType = ParrotType.JuryNoResponse,
            TranscribedText = transcription.Text,
            NormalizedText = normalized,
            ExpectedCall = expected,
            TranscriptionTime = transcription.ProcessingTime,
            WindowDuration = windowDuration,
            Timestamp = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Scores a hand time call where the operator repeats back the time of day.
    /// Expected numbers: bib, minutes, seconds, hundredths.
    /// Hundredths allows +/-1 tolerance for speech recognition variance.
    /// </summary>
    private ParrotScore ScoreHandTimeCall(TranscriptionResult transcription, ExpectedCall expected, TimeSpan windowDuration)
    {
        var normalized = TextNormalizer.Normalize(transcription.Text);
        var spokenNumbers = NumberParser.ExtractNumbers(normalized);

        // Extract expected numbers from the expected phrase
        // Format: "Hand time for last bib X, minutes: MM, seconds: SS, hundredths: HH"
        var expectedNumbers = NumberParser.ExtractNumbers(expected.ExpectedPhrase);

        // We expect 4 numbers: bib, minutes, seconds, hundredths
        if (expectedNumbers.Count < 4)
        {
            return new ParrotScore
            {
                Passed = false,
                Reason = "Internal error: expected phrase missing time components",
                CallType = expected.Type,
                TranscribedText = transcription.Text,
                NormalizedText = normalized,
                ExpectedCall = expected,
                TranscriptionTime = transcription.ProcessingTime,
                WindowDuration = windowDuration,
                Timestamp = DateTime.UtcNow
            };
        }

        var expectedBib = expectedNumbers[0];
        var expectedMinutes = expectedNumbers[1];
        var expectedSeconds = expectedNumbers[2];
        var expectedHundredths = expectedNumbers[3];

        // Check if operator spoke enough numbers
        if (spokenNumbers.Count < 4)
        {
            return new ParrotScore
            {
                Passed = false,
                Reason = $"Not enough numbers heard (need 4: bib, minutes, seconds, hundredths). Heard: {string.Join(", ", spokenNumbers)}",
                CallType = expected.Type,
                TranscribedText = transcription.Text,
                NormalizedText = normalized,
                ExpectedCall = expected,
                TranscriptionTime = transcription.ProcessingTime,
                WindowDuration = windowDuration,
                Timestamp = DateTime.UtcNow
            };
        }

        // Match numbers in order: bib, minutes, seconds, hundredths
        var spokenBib = spokenNumbers[0];
        var spokenMinutes = spokenNumbers[1];
        var spokenSeconds = spokenNumbers[2];
        var spokenHundredths = spokenNumbers[3];

        var errors = new List<string>();

        // Validate bib (exact match)
        if (!BibMatches(spokenBib, expectedBib))
        {
            errors.Add($"bib: heard {spokenBib}, expected {expectedBib}");
        }

        // Validate minutes (exact match)
        if (spokenMinutes != expectedMinutes)
        {
            errors.Add($"minutes: heard {spokenMinutes}, expected {expectedMinutes}");
        }

        // Validate seconds (exact match)
        if (spokenSeconds != expectedSeconds)
        {
            errors.Add($"seconds: heard {spokenSeconds}, expected {expectedSeconds}");
        }

        // Validate hundredths (allow +/-1 tolerance for speech recognition variance)
        if (Math.Abs(spokenHundredths - expectedHundredths) > 1)
        {
            errors.Add($"hundredths: heard {spokenHundredths}, expected {expectedHundredths}");
        }

        var passed = errors.Count == 0;
        var reason = passed
            ? "Correct hand time"
            : $"Incorrect: {string.Join(", ", errors)}";

        return new ParrotScore
        {
            Passed = passed,
            Reason = reason,
            CallType = expected.Type,
            TranscribedText = transcription.Text,
            NormalizedText = normalized,
            ExpectedCall = expected,
            TranscriptionTime = transcription.ProcessingTime,
            WindowDuration = windowDuration,
            Timestamp = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Gets the numeric value of a bib for comparison.
    /// </summary>
    private static int GetNumericBib(Bib bib)
    {
        if (int.TryParse(bib.Value, out var num))
            return num;

        // Handle forerunner bibs: FA=-1, FB=-2, FC=-3 (spoken as "eff one", "eff two", "eff three")
        // Map to negative numbers to distinguish from regular bibs
        if (bib.IsForerunner && bib.Value.Length == 2)
            return -(bib.Value[1] - 'A' + 1);

        return -1;
    }

    /// <summary>
    /// Checks if a detected number matches an expected bib.
    /// For forerunners, both the negative value (-2 from "eff two") and
    /// positive value (2 from just "two") are accepted.
    /// </summary>
    private static bool BibMatches(int detected, int expected)
    {
        if (detected == expected)
            return true;

        // For forerunners (negative expected), also accept the positive equivalent
        // e.g., expected FB=-2 matches detected "eff two"=-2 OR "two"=2
        if (expected < 0 && detected == -expected)
            return true;

        return false;
    }

    /// <summary>
    /// Checks if the expected bib was heard, either as a number or as separately spoken digits.
    /// </summary>
    private static bool ContainsBibMatch(IReadOnlyList<int> numbers, string normalizedText, int expected)
    {
        foreach (var num in numbers)
        {
            if (BibMatches(num, expected))
                return true;
        }
        return NumberParser.ContainsSpokenDigits(normalizedText, expected);
    }

    /// <summary>
    /// Checks if the text contains a word that starts with the keyword (stem matching).
    /// For example, "abandon" matches "abandoned", "abandoning", etc.
    /// </summary>
    private static bool ContainsKeywordStem(string normalizedText, string keyword)
    {
        // Use word boundary at start only, not at end - this matches words starting with the keyword
        var pattern = $@"\b{System.Text.RegularExpressions.Regex.Escape(keyword.ToLowerInvariant())}";
        return System.Text.RegularExpressions.Regex.IsMatch(normalizedText, pattern);
    }
}
