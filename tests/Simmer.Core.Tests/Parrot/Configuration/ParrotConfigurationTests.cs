using FluentAssertions;
using Simmer.Core.Parrot.Configuration;

namespace Simmer.Core.Tests.Parrot.Configuration;

public class ParrotConfigurationTests
{
    #region Default Values

    [Fact]
    public void TranscriptionWorkerCount_DefaultValue_IsTwo()
    {
        var config = new ParrotConfiguration();

        config.TranscriptionWorkerCount.Should().Be(2);
    }

    [Fact]
    public void PostTtsBufferMs_DefaultValue_Is50()
    {
        var config = new ParrotConfiguration();

        config.PostTtsBufferMs.Should().Be(50);
    }

    [Fact]
    public void ListeningWindowSeconds_DefaultValue_Is2Point5()
    {
        var config = new ParrotConfiguration();

        config.ListeningWindowSeconds.Should().Be(2.5);
    }

    [Fact]
    public void MinTtsSeparationSeconds_DefaultValue_Is1()
    {
        var config = new ParrotConfiguration();

        config.MinTtsSeparationSeconds.Should().Be(1.0);
    }

    [Fact]
    public void EnableVadEarlyTermination_DefaultValue_IsTrue()
    {
        var config = new ParrotConfiguration();

        config.EnableVadEarlyTermination.Should().BeTrue();
    }

    [Fact]
    public void VadSilenceThresholdMs_DefaultValue_Is500()
    {
        var config = new ParrotConfiguration();

        config.VadSilenceThresholdMs.Should().Be(500);
    }

    [Fact]
    public void VadSpeechThreshold_DefaultValue_Is0Point02()
    {
        var config = new ParrotConfiguration();

        config.VadSpeechThreshold.Should().Be(0.02f);
    }

    [Fact]
    public void VadMinWindowMs_DefaultValue_Is500()
    {
        var config = new ParrotConfiguration();

        config.VadMinWindowMs.Should().Be(500);
    }

    [Fact]
    public void OverlapHandling_DefaultValue_IsPreferLatest()
    {
        var config = new ParrotConfiguration();

        config.OverlapHandling.Should().Be(OverlapHandlingMode.PreferLatest);
    }

    #endregion

    #region Configuration Mutability

    [Fact]
    public void EnableVadEarlyTermination_CanBeSetToFalse()
    {
        var config = new ParrotConfiguration { EnableVadEarlyTermination = false };

        config.EnableVadEarlyTermination.Should().BeFalse();
    }

    [Theory]
    [InlineData(100)]
    [InlineData(200)]
    [InlineData(300)]
    [InlineData(500)]
    public void VadSilenceThresholdMs_AcceptsValidValues(int threshold)
    {
        var config = new ParrotConfiguration { VadSilenceThresholdMs = threshold };

        config.VadSilenceThresholdMs.Should().Be(threshold);
    }

    [Theory]
    [InlineData(0.01f)]
    [InlineData(0.02f)]
    [InlineData(0.05f)]
    [InlineData(0.1f)]
    public void VadSpeechThreshold_AcceptsValidValues(float threshold)
    {
        var config = new ParrotConfiguration { VadSpeechThreshold = threshold };

        config.VadSpeechThreshold.Should().Be(threshold);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(300)]
    [InlineData(500)]
    [InlineData(1000)]
    public void VadMinWindowMs_AcceptsValidValues(int minWindow)
    {
        var config = new ParrotConfiguration { VadMinWindowMs = minWindow };

        config.VadMinWindowMs.Should().Be(minWindow);
    }

    [Fact]
    public void OverlapHandling_CanBeSetToSkipBoth()
    {
        var config = new ParrotConfiguration { OverlapHandling = OverlapHandlingMode.SkipBoth };

        config.OverlapHandling.Should().Be(OverlapHandlingMode.SkipBoth);
    }

    [Theory]
    [InlineData(OverlapHandlingMode.SkipBoth)]
    [InlineData(OverlapHandlingMode.PreferLatest)]
    public void OverlapHandling_AcceptsAllEnumValues(OverlapHandlingMode mode)
    {
        var config = new ParrotConfiguration { OverlapHandling = mode };

        config.OverlapHandling.Should().Be(mode);
    }

    #endregion
}
