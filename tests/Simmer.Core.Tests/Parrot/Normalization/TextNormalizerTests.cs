using FluentAssertions;
using Simmer.Core.Parrot.Normalization;

namespace Simmer.Core.Tests.Parrot.Normalization;

public class TextNormalizerTests
{
    #region Normalize - Basic Operations

    [Theory]
    [InlineData("HELLO WORLD", "hello world")]
    [InlineData("Hello World", "hello world")]
    [InlineData("hElLo WoRlD", "hello world")]
    public void Normalize_Lowercase_ConvertsProperly(string input, string expected)
    {
        TextNormalizer.Normalize(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("Hello, World!", "hello world")]
    [InlineData("Five on, Six in!", "five on six in")]
    [InlineData("sight 12.", "sight 12")]
    [InlineData("cross-eight", "cross eight")]
    [InlineData("'hello'", "hello")]
    [InlineData("\"hello\"", "hello")]
    public void Normalize_RemovesPunctuation(string input, string expected)
    {
        TextNormalizer.Normalize(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("  hello   world  ", "hello world")]
    [InlineData("hello    world", "hello world")]
    [InlineData("\thello\tworld\t", "hello world")]
    [InlineData("hello\nworld", "hello world")]
    public void Normalize_CollapsesWhitespace(string input, string expected)
    {
        TextNormalizer.Normalize(input).Should().Be(expected);
    }

    #endregion

    #region Normalize - Synonym Application

    [Theory]
    [InlineData("in the gate", "in")]
    [InlineData("IN THE GATE", "in")]
    [InlineData("into the gate", "in")]
    [InlineData("into gate", "in")]
    public void Normalize_AppliesSynonyms_InTheGate(string input, string expected)
    {
        TextNormalizer.Normalize(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("on course", "on")]
    [InlineData("on the course", "on")]
    public void Normalize_AppliesSynonyms_OnCourse(string input, string expected)
    {
        TextNormalizer.Normalize(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("crossed", "cross")]
    [InlineData("crossing", "cross")]
    public void Normalize_AppliesSynonyms_CrossVariations(string input, string expected)
    {
        TextNormalizer.Normalize(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("finish", "finish")]
    [InlineData("finished", "finish")]
    [InlineData("finishing", "finish")]
    public void Normalize_AppliesSynonyms_FinishVariations(string input, string expected)
    {
        TextNormalizer.Normalize(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("sighted", "sight")]
    [InlineData("sighting", "sight")]
    [InlineData("visual", "sight")]
    [InlineData("see", "sight")]
    public void Normalize_AppliesSynonyms_SightVariations(string input, string expected)
    {
        TextNormalizer.Normalize(input).Should().Be(expected);
    }

    #endregion

    #region Normalize - Combined Operations

    [Theory]
    [InlineData("Five on course, Six in the gate!", "five on six in")]
    [InlineData("CROSSED 12!", "cross 12")]
    [InlineData("  SIGHTED   42  ", "sight 42")]
    public void Normalize_CombinesAllOperations(string input, string expected)
    {
        TextNormalizer.Normalize(input).Should().Be(expected);
    }

    [Fact]
    public void Normalize_PreservesNumbers()
    {
        TextNormalizer.Normalize("Bib 42 on course").Should().Be("bib 42 on");
    }

    [Fact]
    public void Normalize_RealWorldStartCall()
    {
        TextNormalizer.Normalize("Sixty-six on course, sixty-five in the gate.")
            .Should().Be("sixty six on sixty five in");
    }

    [Fact]
    public void Normalize_RealWorldSightCall()
    {
        TextNormalizer.Normalize("Sighted twelve!")
            .Should().Be("sight twelve");
    }

    [Fact]
    public void Normalize_RealWorldCrossCall()
    {
        TextNormalizer.Normalize("Crossed eight.")
            .Should().Be("cross eight");
    }

    #endregion

    #region Normalize - Edge Cases

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Normalize_EmptyOrNull_ReturnsEmpty(string? input)
    {
        TextNormalizer.Normalize(input!).Should().BeEmpty();
    }

    #endregion

    #region NormalizeBasic - Without Synonyms

    [Fact]
    public void NormalizeBasic_DoesNotApplySynonyms()
    {
        TextNormalizer.NormalizeBasic("crossed").Should().Be("crossed");
        TextNormalizer.NormalizeBasic("in the gate").Should().Be("in the gate");
    }

    [Fact]
    public void NormalizeBasic_StillNormalizesOther()
    {
        TextNormalizer.NormalizeBasic("HELLO, WORLD!").Should().Be("hello world");
    }

    #endregion

    #region ContainsKeyword

    [Theory]
    [InlineData("five on six in", "on", true)]
    [InlineData("five on six in", "in", true)]
    [InlineData("sight twelve", "sight", true)]
    [InlineData("cross eight", "cross", true)]
    public void ContainsKeyword_FindsKeyword(string text, string keyword, bool expected)
    {
        TextNormalizer.ContainsKeyword(text, keyword).Should().Be(expected);
    }

    [Theory]
    [InlineData("five on six in", "cross", false)]
    [InlineData("sight twelve", "on", false)]
    public void ContainsKeyword_DoesNotFindMissingKeyword(string text, string keyword, bool expected)
    {
        TextNormalizer.ContainsKeyword(text, keyword).Should().Be(expected);
    }

    [Fact]
    public void ContainsKeyword_WithSynonyms()
    {
        // "crossed" should match "cross" after synonym normalization
        TextNormalizer.ContainsKeyword("Crossed 12!", "cross").Should().BeTrue();

        // "in the gate" should match "in" after synonym normalization
        TextNormalizer.ContainsKeyword("five on, six in the gate", "in").Should().BeTrue();
    }

    [Fact]
    public void ContainsKeyword_WholeWordMatch()
    {
        // "on" should not match "one"
        TextNormalizer.ContainsKeyword("one two three", "on").Should().BeFalse();

        // "in" should not match "nine"
        TextNormalizer.ContainsKeyword("nine ten eleven", "in").Should().BeFalse();
    }

    #endregion
}
