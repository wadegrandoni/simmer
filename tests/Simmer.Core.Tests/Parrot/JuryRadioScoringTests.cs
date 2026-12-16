using Simmer.Core.Parrot.Services;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Simulation;
using Xunit;

namespace Simmer.Core.Tests.Parrot;

public sealed class JuryRadioScoringTests
{
    private readonly ParrotScoringService _service = new();

    [Fact]
    public void Fails_when_PTT_required_but_not_held()
    {
        // Arrange
        var expected = new ExpectedCall
        {
            Type = ParrotType.JuryRadio,
            PrimaryBib = new Bib(65),
            ExpectedPhrase = "six five has abandoned confirm six five will not finish",
            PromptId = Guid.NewGuid(),
            RequiresPttHeld = true,
            ExpectedPhraseKeywords = new[] { "abandon", "confirm" }
        };

        var transcription = new TranscriptionResult
        {
            Text = "Timing six five has abandoned confirm six five will not finish",
            PttHeld = false,
            ProcessingTime = TimeSpan.FromMilliseconds(100),
            Success = true
        };

        // Act
        var score = _service.ScoreJuryRadioCall(transcription, expected, TimeSpan.FromSeconds(3));

        // Assert
        Assert.False(score.Passed);
        Assert.Contains("Push-to-talk", score.Reason);
    }

    [Fact]
    public void Passes_when_text_matches_and_PTT_held()
    {
        // Arrange
        var expected = new ExpectedCall
        {
            Type = ParrotType.JuryRadio,
            PrimaryBib = new Bib(65),
            ExpectedPhrase = "six five has abandoned confirm six five will not finish",
            PromptId = Guid.NewGuid(),
            RequiresPttHeld = true,
            ExpectedPhraseKeywords = new[] { "abandon", "confirm" },
            RequiredBibMentions = 2
        };

        var transcription = new TranscriptionResult
        {
            Text = "Timing six five has abandoned, confirm six five will not finish",
            PttHeld = true,
            ProcessingTime = TimeSpan.FromMilliseconds(100),
            Success = true
        };

        // Act
        var score = _service.ScoreJuryRadioCall(transcription, expected, TimeSpan.FromSeconds(3));

        // Assert
        Assert.True(score.Passed);
    }

    [Fact]
    public void Fails_when_missing_keywords()
    {
        // Arrange
        var expected = new ExpectedCall
        {
            Type = ParrotType.JuryRadio,
            PrimaryBib = new Bib(65),
            ExpectedPhrase = "six five has abandoned confirm six five will not finish",
            PromptId = Guid.NewGuid(),
            RequiresPttHeld = true,
            ExpectedPhraseKeywords = new[] { "abandon", "confirm" }
        };

        var transcription = new TranscriptionResult
        {
            Text = "Timing six five will not finish",
            PttHeld = true,
            ProcessingTime = TimeSpan.FromMilliseconds(100),
            Success = true
        };

        // Act
        var score = _service.ScoreJuryRadioCall(transcription, expected, TimeSpan.FromSeconds(3));

        // Assert
        Assert.False(score.Passed);
        Assert.Contains("Missing keywords", score.Reason);
    }

    [Fact]
    public void Fails_when_bib_not_mentioned()
    {
        // Arrange
        var expected = new ExpectedCall
        {
            Type = ParrotType.JuryRadio,
            PrimaryBib = new Bib(65),
            ExpectedPhrase = "six five has abandoned confirm six five will not finish",
            PromptId = Guid.NewGuid(),
            RequiresPttHeld = true,
            ExpectedPhraseKeywords = new[] { "abandon", "confirm" }
        };

        var transcription = new TranscriptionResult
        {
            Text = "Timing racer has abandoned confirm will not finish",
            PttHeld = true,
            ProcessingTime = TimeSpan.FromMilliseconds(100),
            Success = true
        };

        // Act
        var score = _service.ScoreJuryRadioCall(transcription, expected, TimeSpan.FromSeconds(3));

        // Assert
        Assert.False(score.Passed);
        Assert.Contains("not found", score.Reason);
    }

    [Fact]
    public void Fails_when_bib_mentioned_fewer_times_than_required()
    {
        // Arrange
        var expected = new ExpectedCall
        {
            Type = ParrotType.JuryRadio,
            PrimaryBib = new Bib(65),
            ExpectedPhrase = "six five has abandoned confirm six five will not finish",
            PromptId = Guid.NewGuid(),
            RequiresPttHeld = true,
            ExpectedPhraseKeywords = new[] { "abandon", "confirm" },
            RequiredBibMentions = 2
        };

        var transcription = new TranscriptionResult
        {
            Text = "Timing six five has abandoned confirm will not finish",
            PttHeld = true,
            ProcessingTime = TimeSpan.FromMilliseconds(100),
            Success = true
        };

        // Act
        var score = _service.ScoreJuryRadioCall(transcription, expected, TimeSpan.FromSeconds(3));

        // Assert
        Assert.False(score.Passed);
        Assert.Contains("mentioned 1 time", score.Reason);
    }

    [Fact]
    public void Passes_without_PTT_when_not_required()
    {
        // Arrange
        var expected = new ExpectedCall
        {
            Type = ParrotType.JuryRadio,
            PrimaryBib = new Bib(2),
            ExpectedPhrase = "two has abandoned",
            PromptId = Guid.NewGuid(),
            RequiresPttHeld = false,
            ExpectedPhraseKeywords = new[] { "abandon" }
        };

        var transcription = new TranscriptionResult
        {
            Text = "two has abandoned the course",
            PttHeld = false,
            ProcessingTime = TimeSpan.FromMilliseconds(100),
            Success = true
        };

        // Act
        var score = _service.ScoreJuryRadioCall(transcription, expected, TimeSpan.FromSeconds(3));

        // Assert
        Assert.True(score.Passed);
    }
}
