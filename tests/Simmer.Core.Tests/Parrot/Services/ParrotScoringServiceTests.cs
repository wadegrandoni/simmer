using FluentAssertions;
using Simmer.Core.Parrot.Services;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Simulation;

namespace Simmer.Core.Tests.Parrot.Services;

public class ParrotScoringServiceTests
{
    private readonly ParrotScoringService _service = new();
    private readonly TimeSpan _defaultTranscriptionTime = TimeSpan.FromMilliseconds(150);
    private readonly TimeSpan _defaultWindowDuration = TimeSpan.FromSeconds(3.5);

    #region ScoreStartCall - Correct Calls

    [Theory]
    [InlineData("five on six in", 5, 6)]
    [InlineData("5 on 6 in", 5, 6)]
    [InlineData("Five on, six in", 5, 6)]
    [InlineData("five on course, six in the gate", 5, 6)]
    [InlineData("bib five on course, six in gate", 5, 6)]
    public void ScoreStartCall_CorrectCall_Passes(string text, int onBib, int inBib)
    {
        var result = _service.ScoreStartCall(
            text, new Bib(onBib), new Bib(inBib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue();
        result.CallType.Should().Be(ParrotType.StartCall);
        result.Reason.Should().Contain("Correct");
    }

    [Theory]
    [InlineData("sixty six on sixty five in", 66, 65)]
    [InlineData("66 on 65 in", 66, 65)]
    [InlineData("forty two on forty three in", 42, 43)]
    public void ScoreStartCall_TwoDigitBibs_Passes(string text, int onBib, int inBib)
    {
        var result = _service.ScoreStartCall(
            text, new Bib(onBib), new Bib(inBib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue();
    }

    #endregion

    #region ScoreStartCall - Lenient Scoring

    [Theory]
    [InlineData("six on five in", 5, 6)]  // Reversed bibs - passes because both bibs present
    [InlineData("five on seven in", 5, 6)] // Wrong 'in' bib - passes because 'on' bib correct
    [InlineData("four on six in", 5, 6)]   // Wrong 'on' bib - passes because 'in' bib correct
    public void ScoreStartCall_PartiallyCorrectBibs_PassesWithLenientScoring(string text, int onBib, int inBib)
    {
        var result = _service.ScoreStartCall(
            text, new Bib(onBib), new Bib(inBib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue("lenient scoring passes if at least one expected bib is heard");
    }

    [Theory]
    [InlineData("four on seven in", 5, 6, "Wrong bibs")]  // Both bibs wrong, but has keywords
    public void ScoreStartCall_WrongBibsWithKeywords_PassesWithLenientScoring(string text, int onBib, int inBib, string _)
    {
        var result = _service.ScoreStartCall(
            text, new Bib(onBib), new Bib(inBib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue("lenient scoring passes if 'on' and 'in' keywords are heard");
    }

    [Theory]
    [InlineData("5 6", 5, 6)]
    [InlineData("5 and 6", 5, 6)]
    [InlineData("five on six", 5, 6)]
    [InlineData("five then six", 5, 6)]
    public void ScoreStartCall_CorrectBibsWithoutKeywords_Passes(string text, int onBib, int inBib)
    {
        var result = _service.ScoreStartCall(
            text, new Bib(onBib), new Bib(inBib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue();
        result.Reason.Should().Contain("Correct");
    }

    [Theory]
    [InlineData("five on", 5, 6)]  // Has 'on' keyword and correct 'on' bib
    public void ScoreStartCall_OnlyOneBib_PassesWithLenientScoring(string text, int onBib, int inBib)
    {
        var result = _service.ScoreStartCall(
            text, new Bib(onBib), new Bib(inBib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue("lenient scoring passes if at least one expected bib is heard");
    }

    [Theory]
    [InlineData("on in")]      // Has both keywords, no bibs
    [InlineData("five on in")] // Has both keywords and one bib
    public void ScoreStartCall_KeywordsWithoutAllBibs_PassesWithLenientScoring(string text)
    {
        var result = _service.ScoreStartCall(
            text, new Bib(5), new Bib(6),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue("lenient scoring passes if keywords or at least one bib is heard");
    }

    [Theory]
    [InlineData("hello world", "No bib numbers found")]  // No keywords, no bibs
    [InlineData("seven eight", "Wrong bibs")]            // Wrong bibs, no keywords
    public void ScoreStartCall_NoMatchingBibsOrKeywords_Fails(string text, string reasonContains)
    {
        var result = _service.ScoreStartCall(
            text, new Bib(5), new Bib(6),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeFalse();
        result.Reason.Should().Contain(reasonContains);
    }

    [Fact]
    public void ScoreStartCall_EmptyText_Fails()
    {
        var result = _service.ScoreStartCall(
            "", new Bib(5), new Bib(6),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeFalse();
    }

    #endregion

    #region ScoreSightCall - Correct Calls

    [Theory]
    [InlineData("sight twelve", 12)]
    [InlineData("sight 12", 12)]
    [InlineData("sighted twelve", 12)]
    [InlineData("sighting 12", 12)]
    [InlineData("visual on twelve", 12)]
    [InlineData("I see twelve", 12)]
    public void ScoreSightCall_CorrectCall_Passes(string text, int bib)
    {
        var result = _service.ScoreSightCall(
            text, new Bib(bib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue();
        result.CallType.Should().Be(ParrotType.FinishSight);
        result.Reason.Should().Contain("Correct");
    }

    [Theory]
    [InlineData("sight sixty six", 66)]
    [InlineData("sight 66", 66)]
    [InlineData("visual forty two", 42)]
    public void ScoreSightCall_TwoDigitBibs_Passes(string text, int bib)
    {
        var result = _service.ScoreSightCall(
            text, new Bib(bib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue();
    }

    #endregion

    #region ScoreSightCall - Lenient Scoring

    [Theory]
    [InlineData("sight thirteen", 12)]  // Wrong bib but has 'sight' keyword
    [InlineData("sight 11", 12)]        // Wrong bib but has 'sight' keyword
    public void ScoreSightCall_WrongBibWithKeyword_PassesWithLenientScoring(string text, int expectedBib)
    {
        var result = _service.ScoreSightCall(
            text, new Bib(expectedBib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue("lenient scoring passes if 'sight' keyword is heard");
    }

    [Fact]
    public void ScoreSightCall_WrongBibWithoutKeyword_Fails()
    {
        // "hello 50" has no 'sight' keyword and wrong bib (expected 42)
        var result = _service.ScoreSightCall(
            "hello 50", new Bib(42),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeFalse();
        result.Reason.Should().Contain("Wrong bib: heard 50");
    }

    [Theory]
    [InlineData("twelve", 12)]
    [InlineData("bib twelve", 12)]
    [InlineData("12", 12)]
    public void ScoreSightCall_CorrectBibWithoutKeyword_Passes(string text, int bib)
    {
        var result = _service.ScoreSightCall(
            text, new Bib(bib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue();
        result.Reason.Should().Contain("Correct");
    }

    [Theory]
    [InlineData("sight")]
    [InlineData("sighted")]
    public void ScoreSightCall_KeywordWithoutBib_PassesWithLenientScoring(string text)
    {
        var result = _service.ScoreSightCall(
            text, new Bib(12),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue("lenient scoring passes if 'sight' keyword is heard");
    }

    [Fact]
    public void ScoreSightCall_NoKeywordOrBib_Fails()
    {
        var result = _service.ScoreSightCall(
            "hello world", new Bib(12),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeFalse();
        result.Reason.Should().Contain("No 'sight' keyword or bib number found");
    }

    #endregion

    #region ScoreCrossCall - Correct Calls

    [Theory]
    [InlineData("cross eight", 8)]
    [InlineData("cross 8", 8)]
    [InlineData("crossed eight", 8)]
    [InlineData("crossing 8", 8)]
    [InlineData("finish eight", 8)]
    [InlineData("finished 8", 8)]
    [InlineData("finishing eight", 8)]
    public void ScoreCrossCall_CorrectCall_Passes(string text, int bib)
    {
        var result = _service.ScoreCrossCall(
            text, new Bib(bib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue();
        result.CallType.Should().Be(ParrotType.FinishCross);
        result.Reason.Should().Contain("Correct");
    }

    [Theory]
    [InlineData("cross sixty six", 66)]
    [InlineData("finish 42", 42)]
    public void ScoreCrossCall_TwoDigitBibs_Passes(string text, int bib)
    {
        var result = _service.ScoreCrossCall(
            text, new Bib(bib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue();
    }

    #endregion

    #region ScoreCrossCall - Lenient Scoring

    [Theory]
    [InlineData("finish 7", 8)]  // Wrong bib but has 'finish' keyword
    public void ScoreCrossCall_WrongBibWithKeyword_PassesWithLenientScoring(string text, int expectedBib)
    {
        var result = _service.ScoreCrossCall(
            text, new Bib(expectedBib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue("lenient scoring passes if 'finish' keyword is heard");
    }

    [Theory]
    [InlineData("cross nine", 8, "Wrong bib: heard 9")]  // Wrong bib, no 'finish' keyword
    public void ScoreCrossCall_WrongBibWithoutKeyword_Fails(string text, int expectedBib, string reasonContains)
    {
        var result = _service.ScoreCrossCall(
            text, new Bib(expectedBib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeFalse();
        result.Reason.Should().Contain(reasonContains);
    }

    [Theory]
    [InlineData("eight", 8)]
    [InlineData("bib eight", 8)]
    [InlineData("8", 8)]
    public void ScoreCrossCall_CorrectBibWithoutKeyword_Passes(string text, int bib)
    {
        var result = _service.ScoreCrossCall(
            text, new Bib(bib),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue();
        result.Reason.Should().Contain("Correct");
    }

    [Theory]
    [InlineData("finished")]  // Contains 'finish' keyword
    [InlineData("finish")]
    public void ScoreCrossCall_KeywordWithoutBib_PassesWithLenientScoring(string text)
    {
        var result = _service.ScoreCrossCall(
            text, new Bib(8),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue("lenient scoring passes if 'finish' keyword is heard");
    }

    [Fact]
    public void ScoreCrossCall_NoKeywordOrBib_Fails()
    {
        var result = _service.ScoreCrossCall(
            "cross", new Bib(8),  // 'cross' is not the same as 'finish' keyword
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeFalse();
        result.Reason.Should().Contain("No 'finish' keyword or bib number found");
    }

    #endregion

    #region Score - Integration with TranscriptionResult

    [Fact]
    public void Score_SuccessfulTranscription_ScoresCorrectly()
    {
        var transcription = new TranscriptionResult
        {
            Text = "sight twelve",
            ProcessingTime = TimeSpan.FromMilliseconds(150),
            Success = true
        };

        var expected = new ExpectedCall
        {
            Type = ParrotType.FinishSight,
            PrimaryBib = new Bib(12),
            ExpectedPhrase = "sight 12",
            PromptId = Guid.NewGuid()
        };

        var result = _service.Score(transcription, expected, _defaultWindowDuration);

        result.Passed.Should().BeTrue();
        result.TranscriptionTime.Should().Be(TimeSpan.FromMilliseconds(150));
    }

    [Fact]
    public void Score_FailedTranscription_ReturnsFailed()
    {
        var transcription = TranscriptionResult.Failed("Audio processing error");

        var expected = new ExpectedCall
        {
            Type = ParrotType.FinishSight,
            PrimaryBib = new Bib(12),
            ExpectedPhrase = "sight 12",
            PromptId = Guid.NewGuid()
        };

        var result = _service.Score(transcription, expected, _defaultWindowDuration);

        result.Passed.Should().BeFalse();
        result.Reason.Should().Contain("Transcription failed");
    }

    [Fact]
    public void Score_StartCallType_CallsScoreStartCall()
    {
        var transcription = new TranscriptionResult
        {
            Text = "five on six in",
            ProcessingTime = TimeSpan.FromMilliseconds(100),
            Success = true
        };

        var expected = new ExpectedCall
        {
            Type = ParrotType.StartCall,
            PrimaryBib = new Bib(5),
            SecondaryBib = new Bib(6),
            ExpectedPhrase = "5 on, 6 in",
            PromptId = Guid.NewGuid()
        };

        var result = _service.Score(transcription, expected, _defaultWindowDuration);

        result.Passed.Should().BeTrue();
        result.CallType.Should().Be(ParrotType.StartCall);
    }

    #endregion

    #region Breakdown Population

    [Fact]
    public void ScoreStartCall_PopulatesBreakdown()
    {
        var result = _service.ScoreStartCall(
            "five on six in", new Bib(5), new Bib(6),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Breakdown.Should().NotBeNull();
        result.Breakdown!.OnKeywordFound.Should().BeTrue();
        result.Breakdown.InKeywordFound.Should().BeTrue();
        result.Breakdown.DetectedOnBib.Should().Be(5);
        result.Breakdown.DetectedInBib.Should().Be(6);
        result.Breakdown.BibOrderCorrect.Should().BeTrue();
        result.Breakdown.DetectedNumbers.Should().BeEquivalentTo([5, 6]);
    }

    [Fact]
    public void ScoreSightCall_PopulatesBreakdown()
    {
        var result = _service.ScoreSightCall(
            "sight twelve", new Bib(12),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Breakdown.Should().NotBeNull();
        result.Breakdown!.SightKeywordFound.Should().BeTrue();
        result.Breakdown.DetectedBib.Should().Be(12);
        result.Breakdown.DetectedNumbers.Should().BeEquivalentTo([12]);
    }

    [Fact]
    public void ScoreCrossCall_PopulatesBreakdown()
    {
        var result = _service.ScoreCrossCall(
            "finish eight", new Bib(8),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Breakdown.Should().NotBeNull();
        result.Breakdown!.FinishKeywordFound.Should().BeTrue();
        result.Breakdown.DetectedBib.Should().Be(8);
        result.Breakdown.DetectedNumbers.Should().BeEquivalentTo([8]);
    }

    #endregion

    #region Metadata Population

    [Fact]
    public void Score_PopulatesMetadata()
    {
        var result = _service.ScoreSightCall(
            "sight twelve", new Bib(12),
            TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(4));

        result.TranscriptionTime.Should().Be(TimeSpan.FromMilliseconds(200));
        result.WindowDuration.Should().Be(TimeSpan.FromSeconds(4));
        result.Timestamp.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        result.TranscribedText.Should().Be("sight twelve");
        result.NormalizedText.Should().NotBeEmpty();
    }

    #endregion

    #region Forerunner Bib Matching

    [Theory]
    [InlineData("eff two")]      // Full forerunner format
    [InlineData("F2")]           // Letter+digit format
    [InlineData("fb")]           // Letter code format
    [InlineData("two")]          // Just the number word (prefix optional)
    [InlineData("2")]            // Just the digit (prefix optional)
    public void ScoreSightCall_ForerunnerBib_AcceptsBothFormats(string text)
    {
        var result = _service.ScoreSightCall(
            text, new Bib("FB"),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue($"'{text}' should match forerunner FB");
    }

    [Theory]
    [InlineData("eff one on eff two in")]   // Full forerunner format
    [InlineData("F1 on F2 in")]             // Letter+digit format
    [InlineData("fa on fb in")]             // Letter code format
    [InlineData("one on two in")]           // Just numbers (prefix optional)
    [InlineData("1 on 2 in")]               // Just digits (prefix optional)
    public void ScoreStartCall_ForerunnerBibs_AcceptsBothFormats(string text)
    {
        var result = _service.ScoreStartCall(
            text, new Bib("FA"), new Bib("FB"),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue($"'{text}' should match forerunners FA on, FB in");
    }

    [Fact]
    public void ScoreCrossCall_ForerunnerBib_AcceptsJustNumber()
    {
        var result = _service.ScoreCrossCall(
            "three", new Bib("FC"),
            _defaultTranscriptionTime, _defaultWindowDuration);

        result.Passed.Should().BeTrue("'three' should match forerunner FC");
    }

    #endregion

    #region ScoreFalseInquiryCall - False Start Inquiry

    [Theory]
    [InlineData("Starter report last skier started")]
    [InlineData("starter report last skier started")]
    [InlineData("report last started")]
    [InlineData("report last start")]
    public void ScoreFalseInquiryCall_FalseStart_CorrectPhrase_Passes(string text)
    {
        var expected = new ExpectedCall
        {
            Type = ParrotType.FalseStartInquiry,
            PrimaryBib = new Bib(5),
            ExpectedPhrase = "Starter report last skier started",
            PromptId = Guid.NewGuid()
        };

        var result = _service.ScoreFalseInquiryCall(
            text, expected,
            _defaultTranscriptionTime, _defaultWindowDuration,
            isStart: true);

        result.Passed.Should().BeTrue();
        result.CallType.Should().Be(ParrotType.FalseStartInquiry);
    }

    [Theory]
    [InlineData("last skier started")]   // Missing 'report' but has 'last' and context
    [InlineData("last on course")]       // 'course' is also valid context
    [InlineData("last start")]           // Minimal valid phrase
    public void ScoreFalseInquiryCall_FalseStart_LenientScoring_Passes(string text)
    {
        var expected = new ExpectedCall
        {
            Type = ParrotType.FalseStartInquiry,
            PrimaryBib = new Bib(5),
            ExpectedPhrase = "Starter report last skier started",
            PromptId = Guid.NewGuid()
        };

        var result = _service.ScoreFalseInquiryCall(
            text, expected,
            _defaultTranscriptionTime, _defaultWindowDuration,
            isStart: true);

        result.Passed.Should().BeTrue("lenient scoring passes if 'last' and context are present");
    }

    [Theory]
    [InlineData("report skier")]         // Missing 'last' and context
    [InlineData("hello world")]          // No relevant keywords
    [InlineData("last")]                 // Missing context
    public void ScoreFalseInquiryCall_FalseStart_MissingKeywords_Fails(string text)
    {
        var expected = new ExpectedCall
        {
            Type = ParrotType.FalseStartInquiry,
            PrimaryBib = new Bib(5),
            ExpectedPhrase = "Starter report last skier started",
            PromptId = Guid.NewGuid()
        };

        var result = _service.ScoreFalseInquiryCall(
            text, expected,
            _defaultTranscriptionTime, _defaultWindowDuration,
            isStart: true);

        result.Passed.Should().BeFalse();
        result.Reason.Should().Contain("Missing keywords");
    }

    #endregion

    #region ScoreFalseInquiryCall - False Finish Inquiry

    [Theory]
    [InlineData("Finisher report last skier finished")]
    [InlineData("finisher report last skier finished")]
    [InlineData("report last finished")]
    [InlineData("report last finish")]
    public void ScoreFalseInquiryCall_FalseFinish_CorrectPhrase_Passes(string text)
    {
        var expected = new ExpectedCall
        {
            Type = ParrotType.FalseFinishInquiry,
            PrimaryBib = new Bib(5),
            ExpectedPhrase = "Finisher report last skier finished",
            PromptId = Guid.NewGuid()
        };

        var result = _service.ScoreFalseInquiryCall(
            text, expected,
            _defaultTranscriptionTime, _defaultWindowDuration,
            isStart: false);

        result.Passed.Should().BeTrue();
        result.CallType.Should().Be(ParrotType.FalseFinishInquiry);
    }

    [Theory]
    [InlineData("last skier finished")]  // Missing 'report' but has 'last' and context
    [InlineData("last finish")]          // Minimal valid phrase
    public void ScoreFalseInquiryCall_FalseFinish_LenientScoring_Passes(string text)
    {
        var expected = new ExpectedCall
        {
            Type = ParrotType.FalseFinishInquiry,
            PrimaryBib = new Bib(5),
            ExpectedPhrase = "Finisher report last skier finished",
            PromptId = Guid.NewGuid()
        };

        var result = _service.ScoreFalseInquiryCall(
            text, expected,
            _defaultTranscriptionTime, _defaultWindowDuration,
            isStart: false);

        result.Passed.Should().BeTrue("lenient scoring passes if 'last' and context are present");
    }

    [Theory]
    [InlineData("report skier")]         // Missing 'last' and context
    [InlineData("hello world")]          // No relevant keywords
    [InlineData("last")]                 // Missing context
    [InlineData("last started")]         // Wrong context (start instead of finish)
    public void ScoreFalseInquiryCall_FalseFinish_MissingKeywords_Fails(string text)
    {
        var expected = new ExpectedCall
        {
            Type = ParrotType.FalseFinishInquiry,
            PrimaryBib = new Bib(5),
            ExpectedPhrase = "Finisher report last skier finished",
            PromptId = Guid.NewGuid()
        };

        var result = _service.ScoreFalseInquiryCall(
            text, expected,
            _defaultTranscriptionTime, _defaultWindowDuration,
            isStart: false);

        result.Passed.Should().BeFalse();
        result.Reason.Should().Contain("Missing keywords");
    }

    #endregion
}
