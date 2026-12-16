using FluentAssertions;
using Simmer.Core.Parrot.Normalization;

namespace Simmer.Core.Tests.Parrot.Normalization;

public class SynonymMapTests
{
    #region ApplySynonyms - Multi-Word Patterns

    [Theory]
    [InlineData("in the gate", "in")]
    [InlineData("in gate", "in")]
    [InlineData("into the gate", "in")]
    [InlineData("into gate", "in")]
    [InlineData("in the start", "in")]
    public void ApplySynonyms_InGateVariations_MapsToIn(string input, string expected)
    {
        SynonymMap.ApplySynonyms(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("on course", "on")]
    [InlineData("on the course", "on")]
    [InlineData("has started", "on")]
    [InlineData("is started", "on")]
    public void ApplySynonyms_OnCourseVariations_MapsToOn(string input, string expected)
    {
        SynonymMap.ApplySynonyms(input).Should().Be(expected);
    }

    #endregion

    #region ApplySynonyms - Single Word Patterns

    [Theory]
    [InlineData("crossed", "cross")]
    [InlineData("crossing", "cross")]
    public void ApplySynonyms_CrossVariations_MapsToCross(string input, string expected)
    {
        SynonymMap.ApplySynonyms(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("finish", "finish")]
    [InlineData("finished", "finish")]
    [InlineData("finishing", "finish")]
    public void ApplySynonyms_FinishVariations_MapsToFinish(string input, string expected)
    {
        SynonymMap.ApplySynonyms(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("sighted", "sight")]
    [InlineData("sighting", "sight")]
    [InlineData("visual", "sight")]
    [InlineData("see", "sight")]
    [InlineData("seeing", "sight")]
    [InlineData("seen", "sight")]
    public void ApplySynonyms_SightVariations_MapsToSight(string input, string expected)
    {
        SynonymMap.ApplySynonyms(input).Should().Be(expected);
    }

    [Fact]
    public void ApplySynonyms_Started_MapsToOn()
    {
        SynonymMap.ApplySynonyms("started").Should().Be("on");
    }

    #endregion

    #region ApplySynonyms - Combined Text

    [Fact]
    public void ApplySynonyms_StartCall_NormalizesCorrectly()
    {
        SynonymMap.ApplySynonyms("five on course six in the gate")
            .Should().Be("five on six in");
    }

    [Fact]
    public void ApplySynonyms_SightCall_NormalizesCorrectly()
    {
        SynonymMap.ApplySynonyms("sighted twelve")
            .Should().Be("sight twelve");
    }

    [Fact]
    public void ApplySynonyms_CrossCall_NormalizesCorrectly()
    {
        SynonymMap.ApplySynonyms("crossed eight")
            .Should().Be("cross eight");
    }

    [Fact]
    public void ApplySynonyms_FinishCall_NormalizesCorrectly()
    {
        SynonymMap.ApplySynonyms("finished eight")
            .Should().Be("finish eight");
    }

    #endregion

    #region ApplySynonyms - Preservation

    [Theory]
    [InlineData("on")]
    [InlineData("in")]
    [InlineData("cross")]
    [InlineData("sight")]
    public void ApplySynonyms_CanonicalKeywords_PreservedUnchanged(string input)
    {
        SynonymMap.ApplySynonyms(input).Should().Be(input);
    }

    [Fact]
    public void ApplySynonyms_Numbers_PreservedUnchanged()
    {
        SynonymMap.ApplySynonyms("42 on 43 in").Should().Be("42 on 43 in");
    }

    [Fact]
    public void ApplySynonyms_UnknownWords_PreservedUnchanged()
    {
        SynonymMap.ApplySynonyms("hello world").Should().Be("hello world");
    }

    #endregion

    #region ApplySynonyms - Edge Cases

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void ApplySynonyms_EmptyOrNull_ReturnsAsIs(string? input)
    {
        SynonymMap.ApplySynonyms(input!).Should().Be(input);
    }

    #endregion

    #region ContainsKeyword

    [Theory]
    [InlineData("five on six in", "on", true)]
    [InlineData("five on six in", "in", true)]
    [InlineData("five on course six in the gate", "on", true)]
    [InlineData("five on course six in the gate", "in", true)]
    public void ContainsKeyword_StartCallKeywords_ReturnsTrue(string text, string keyword, bool expected)
    {
        SynonymMap.ContainsKeyword(text, keyword).Should().Be(expected);
    }

    [Theory]
    [InlineData("sight twelve", "sight", true)]
    [InlineData("sighted twelve", "sight", true)]
    [InlineData("visual twelve", "sight", true)]
    public void ContainsKeyword_SightWithSynonyms_ReturnsTrue(string text, string keyword, bool expected)
    {
        SynonymMap.ContainsKeyword(text, keyword).Should().Be(expected);
    }

    [Theory]
    [InlineData("cross eight", "cross", true)]
    [InlineData("crossed eight", "cross", true)]
    public void ContainsKeyword_CrossWithSynonyms_ReturnsTrue(string text, string keyword, bool expected)
    {
        SynonymMap.ContainsKeyword(text, keyword).Should().Be(expected);
    }

    [Theory]
    [InlineData("finish eight", "finish", true)]
    [InlineData("finished eight", "finish", true)]
    public void ContainsKeyword_FinishWithSynonyms_ReturnsTrue(string text, string keyword, bool expected)
    {
        SynonymMap.ContainsKeyword(text, keyword).Should().Be(expected);
    }

    [Fact]
    public void ContainsKeyword_MissingKeyword_ReturnsFalse()
    {
        SynonymMap.ContainsKeyword("five on six in", "cross").Should().BeFalse();
        SynonymMap.ContainsKeyword("sight twelve", "cross").Should().BeFalse();
    }

    #endregion
}
