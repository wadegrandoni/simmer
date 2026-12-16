using FluentAssertions;
using Simmer.Core.Parrot.Normalization;

namespace Simmer.Core.Tests.Parrot.Normalization;

public class NumberParserTests
{
    #region TryParse - Digit Strings

    [Theory]
    [InlineData("0", 0)]
    [InlineData("1", 1)]
    [InlineData("9", 9)]
    [InlineData("10", 10)]
    [InlineData("42", 42)]
    [InlineData("99", 99)]
    [InlineData("07", 7)]
    [InlineData("00", 0)]
    public void TryParse_DigitString_ReturnsCorrectNumber(string input, int expected)
    {
        NumberParser.TryParse(input, out var result).Should().BeTrue();
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("100")]
    [InlineData("-1")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    public void TryParse_InvalidDigitString_ReturnsFalse(string input)
    {
        NumberParser.TryParse(input, out _).Should().BeFalse();
    }

    #endregion

    #region TryParse - Single Word Numbers

    [Theory]
    [InlineData("zero", 0)]
    [InlineData("one", 1)]
    [InlineData("two", 2)]
    [InlineData("three", 3)]
    [InlineData("four", 4)]
    [InlineData("five", 5)]
    [InlineData("six", 6)]
    [InlineData("seven", 7)]
    [InlineData("eight", 8)]
    [InlineData("nine", 9)]
    [InlineData("ten", 10)]
    [InlineData("eleven", 11)]
    [InlineData("twelve", 12)]
    [InlineData("thirteen", 13)]
    [InlineData("fourteen", 14)]
    [InlineData("fifteen", 15)]
    [InlineData("sixteen", 16)]
    [InlineData("seventeen", 17)]
    [InlineData("eighteen", 18)]
    [InlineData("nineteen", 19)]
    public void TryParse_TeensAndSingleDigits_ReturnsCorrectNumber(string input, int expected)
    {
        NumberParser.TryParse(input, out var result).Should().BeTrue();
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("twenty", 20)]
    [InlineData("thirty", 30)]
    [InlineData("forty", 40)]
    [InlineData("fifty", 50)]
    [InlineData("sixty", 60)]
    [InlineData("seventy", 70)]
    [InlineData("eighty", 80)]
    [InlineData("ninety", 90)]
    public void TryParse_Tens_ReturnsCorrectNumber(string input, int expected)
    {
        NumberParser.TryParse(input, out var result).Should().BeTrue();
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("ZERO", 0)]
    [InlineData("ONE", 1)]
    [InlineData("TwEnTy", 20)]
    [InlineData("FORTY TWO", 42)]
    public void TryParse_CaseInsensitive_ReturnsCorrectNumber(string input, int expected)
    {
        NumberParser.TryParse(input, out var result).Should().BeTrue();
        result.Should().Be(expected);
    }

    #endregion

    #region TryParse - Compound Numbers

    [Theory]
    [InlineData("twenty one", 21)]
    [InlineData("twenty two", 22)]
    [InlineData("thirty three", 33)]
    [InlineData("forty two", 42)]
    [InlineData("fifty five", 55)]
    [InlineData("sixty six", 66)]
    [InlineData("seventy seven", 77)]
    [InlineData("eighty eight", 88)]
    [InlineData("ninety nine", 99)]
    public void TryParse_CompoundTensOnes_ReturnsCorrectNumber(string input, int expected)
    {
        NumberParser.TryParse(input, out var result).Should().BeTrue();
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("twenty-one", 21)]
    [InlineData("forty-two", 42)]
    [InlineData("sixty-six", 66)]
    public void TryParse_HyphenatedCompound_ReturnsCorrectNumber(string input, int expected)
    {
        NumberParser.TryParse(input, out var result).Should().BeTrue();
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("six six", 66)]
    [InlineData("five five", 55)]
    [InlineData("one two", 12)]
    [InlineData("nine nine", 99)]
    [InlineData("oh five", 5)]
    [InlineData("two oh", 20)]
    [InlineData("one zero", 10)]      // TTS now says "one zero" for bib 10
    [InlineData("three three", 33)]   // TTS now says "three three" for bib 33
    [InlineData("four two", 42)]      // TTS now says "four two" for bib 42
    [InlineData("zero one", 1)]       // Edge case: leading zero
    [InlineData("zero zero", 0)]      // Edge case: bib 00
    public void TryParse_DigitDigitPattern_ReturnsCorrectNumber(string input, int expected)
    {
        NumberParser.TryParse(input, out var result).Should().BeTrue();
        result.Should().Be(expected);
    }

    #endregion

    #region TryParse - Special Cases

    [Theory]
    [InlineData("oh", 0)]
    [InlineData("o", 0)]
    public void TryParse_OhAsZero_ReturnsZero(string input, int expected)
    {
        NumberParser.TryParse(input, out var result).Should().BeTrue();
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("fourty", 40)] // Common misspelling
    [InlineData("fourty two", 42)]
    public void TryParse_CommonMisspellings_ReturnsCorrectNumber(string input, int expected)
    {
        NumberParser.TryParse(input, out var result).Should().BeTrue();
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("to", 2)] // Whisper mishearing
    [InlineData("too", 2)]
    [InlineData("for", 4)]
    [InlineData("won", 1)] // Whisper mishearing
    [InlineData("tree", 3)] // Whisper mishearing
    [InlineData("ate", 8)] // Whisper mishearing
    [InlineData("niner", 9)] // Radio pronunciation
    [InlineData("fiver", 5)] // Radio pronunciation
    public void TryParse_CommonMishearings_ReturnsCorrectNumber(string input, int expected)
    {
        NumberParser.TryParse(input, out var result).Should().BeTrue();
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("  forty two  ", 42)]
    [InlineData("forty  two", 42)]
    public void TryParse_ExtraWhitespace_ReturnsCorrectNumber(string input, int expected)
    {
        NumberParser.TryParse(input, out var result).Should().BeTrue();
        result.Should().Be(expected);
    }

    #endregion

    #region TryParse - Invalid Inputs

    [Theory]
    [InlineData("hundred")]
    [InlineData("thousand")]
    [InlineData("one hundred")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_InvalidInput_ReturnsFalse(string? input)
    {
        NumberParser.TryParse(input!, out _).Should().BeFalse();
    }

    #endregion

    #region ExtractNumbers - Basic Extraction

    [Theory]
    [InlineData("42", new[] { 42 })]
    [InlineData("bib 42", new[] { 42 })]
    [InlineData("sight 12", new[] { 12 })]
    [InlineData("5 on 6 in", new[] { 5, 6 })]
    public void ExtractNumbers_DigitStrings_FindsAllNumbers(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("sight twelve", new[] { 12 })]
    [InlineData("cross eight", new[] { 8 })]
    [InlineData("finish sixty six", new[] { 66 })]
    public void ExtractNumbers_WordNumbers_FindsAllNumbers(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("five on six in", new[] { 5, 6 })]
    [InlineData("sixty six on sixty five in", new[] { 66, 65 })]
    [InlineData("forty two on forty three in", new[] { 42, 43 })]
    public void ExtractNumbers_StartCalls_FindsBothBibs(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    #endregion

    #region ExtractNumbers - Mixed Formats

    [Theory]
    [InlineData("bib forty two on course", new[] { 42 })]
    [InlineData("66 on course, sixty five in gate", new[] { 66, 65 })]
    public void ExtractNumbers_MixedFormats_FindsAllNumbers(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    #endregion

    #region ExtractNumbers - Edge Cases

    [Fact]
    public void ExtractNumbers_EmptyString_ReturnsEmpty()
    {
        NumberParser.ExtractNumbers("").Should().BeEmpty();
    }

    [Fact]
    public void ExtractNumbers_NullString_ReturnsEmpty()
    {
        NumberParser.ExtractNumbers(null!).Should().BeEmpty();
    }

    [Fact]
    public void ExtractNumbers_NoNumbers_ReturnsEmpty()
    {
        NumberParser.ExtractNumbers("hello world").Should().BeEmpty();
    }

    [Fact]
    public void ExtractNumbers_NumbersOver99_Ignored()
    {
        var result = NumberParser.ExtractNumbers("bib 100 and 42");
        result.Should().BeEquivalentTo(new[] { 42 });
    }

    #endregion

    #region ExtractNumbers - Ordering

    [Fact]
    public void ExtractNumbers_PreservesOrder()
    {
        var result = NumberParser.ExtractNumbers("first 1, second 2, third 3");
        result.Should().BeEquivalentTo(new[] { 1, 2, 3 }, options => options.WithStrictOrdering());
    }

    [Fact]
    public void ExtractNumbers_MixedWordAndDigit_PreservesOrder()
    {
        var result = NumberParser.ExtractNumbers("twelve then 42 then sixty six");
        result.Should().BeEquivalentTo(new[] { 12, 42, 66 }, options => options.WithStrictOrdering());
    }

    #endregion

    #region ExtractNumbers - Forerunner Bibs

    [Theory]
    [InlineData("eff one", new[] { -1 })]
    [InlineData("eff two", new[] { -2 })]
    [InlineData("eff three", new[] { -3 })]
    [InlineData("Eff One", new[] { -1 })]
    [InlineData("EFF TWO", new[] { -2 })]
    public void ExtractNumbers_ForerunnerEffWord_ReturnsNegative(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("eff 1", new[] { -1 })]
    [InlineData("eff 2", new[] { -2 })]
    [InlineData("eff 3", new[] { -3 })]
    public void ExtractNumbers_ForerunnerEffDigit_ReturnsNegative(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("f1", new[] { -1 })]
    [InlineData("f2", new[] { -2 })]
    [InlineData("f3", new[] { -3 })]
    [InlineData("F1", new[] { -1 })]
    [InlineData("F2", new[] { -2 })]
    [InlineData("F3", new[] { -3 })]
    public void ExtractNumbers_ForerunnerFDigit_ReturnsNegative(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("fa", new[] { -1 })]
    [InlineData("fb", new[] { -2 })]
    [InlineData("fc", new[] { -3 })]
    [InlineData("FA", new[] { -1 })]
    [InlineData("FB", new[] { -2 })]
    [InlineData("FC", new[] { -3 })]
    public void ExtractNumbers_ForerunnerFLetter_ReturnsNegative(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("sight eff two", new[] { -2 })]
    [InlineData("cross F2", new[] { -2 })]
    [InlineData("fb on fc in", new[] { -2, -3 })]
    [InlineData("eff one on eff two in", new[] { -1, -2 })]
    public void ExtractNumbers_ForerunnerInContext_ReturnsNegative(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("eff two on 5 in", new[] { -2, 5 })]
    [InlineData("12 on eff one in", new[] { 12, -1 })]
    public void ExtractNumbers_ForerunnerMixedWithRegular_FindsBoth(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    #endregion

    #region ExtractNumbers - Spaced Forerunner Patterns (Phase 1.1)

    [Theory]
    [InlineData("f a", new[] { -1 })]
    [InlineData("f b", new[] { -2 })]
    [InlineData("f c", new[] { -3 })]
    [InlineData("F A", new[] { -1 })]
    [InlineData("F B", new[] { -2 })]
    [InlineData("F C", new[] { -3 })]
    public void ExtractNumbers_SpacedForerunnerLetters_ReturnsNegative(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("f one", new[] { -1 })]
    [InlineData("f two", new[] { -2 })]
    [InlineData("f three", new[] { -3 })]
    [InlineData("F One", new[] { -1 })]
    [InlineData("F TWO", new[] { -2 })]
    [InlineData("F THREE", new[] { -3 })]
    public void ExtractNumbers_FWordPatterns_ReturnsNegative(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("f 1", new[] { -1 })]
    [InlineData("f 2", new[] { -2 })]
    [InlineData("f 3", new[] { -3 })]
    public void ExtractNumbers_FSpaceDigitPatterns_ReturnsNegative(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("f one on course", new[] { -1 })]
    [InlineData("sight f two", new[] { -2 })]
    [InlineData("cross f three", new[] { -3 })]
    [InlineData("f a on 5 in", new[] { -1, 5 })]
    [InlineData("42 on f b in", new[] { 42, -2 })]
    public void ExtractNumbers_SpacedForerunnerInContext_ReturnsCorrect(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("f one on f two in", new[] { -1, -2 })]
    [InlineData("f a on f b in", new[] { -1, -2 })]
    [InlineData("f 1 on f 2 in", new[] { -1, -2 })]
    public void ExtractNumbers_MultipleSpacedForerunners_FindsBoth(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("fa", new[] { -1 })]      // No space - still works
    [InlineData("f a", new[] { -1 })]     // Space - works
    [InlineData("f  a", new[] { -1 })]    // Multiple spaces - works (regex \s* handles it)
    public void ExtractNumbers_ForerunnerVariousSpacing_AllWork(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    #endregion

    #region ExtractNumbers - Whisper Mishearings in Context (Phase 1.2)

    [Theory]
    [InlineData("won on two in", new[] { 1, 2 })]
    [InlineData("tree on for in", new[] { 3, 4 })]
    [InlineData("ate on niner in", new[] { 8, 9 })]
    [InlineData("fiver on six in", new[] { 5, 6 })]
    public void ExtractNumbers_MishearingsInStartCall_ParsesCorrectly(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("sight won", new[] { 1 })]
    [InlineData("cross ate", new[] { 8 })]
    [InlineData("finish niner", new[] { 9 })]
    public void ExtractNumbers_MishearingsInFinishCall_ParsesCorrectly(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("twenty won", new[] { 21 })] // Compound with mishearing
    [InlineData("thirty tree", new[] { 33 })]
    [InlineData("forty ate", new[] { 48 })]
    public void ExtractNumbers_CompoundWithMishearings_ParsesCorrectly(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    #endregion

    #region ExtractNumbers - Spaced Digit Patterns (Whisper TTS spacing issue)

    [Theory]
    [InlineData("1 0", new[] { 1, 0 })]         // Isolated spaced digits - no context, keep separate
    [InlineData("5 6", new[] { 5, 6 })]         // Two separate bibs
    [InlineData("9 9", new[] { 9, 9 })]         // Keep separate without context
    public void ExtractNumbers_IsolatedSpacedDigits_KeepsSeparate(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("9 on 1 0 in", new[] { 9, 10 })]       // Original bug case: "9 on, 10 in" transcribed as "9 on 1 0 in"
    [InlineData("5 on 1 0 in", new[] { 5, 10 })]       // Mixed normal and spaced
    [InlineData("1 2 on 1 3 in", new[] { 12, 13 })]    // Both bibs with spaced digits
    public void ExtractNumbers_SpacedDigitsInStartCall_ParsesBothBibs(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("sight 1 0", new[] { 10 })]
    [InlineData("cross 2 5", new[] { 25 })]
    [InlineData("finish 4 2", new[] { 42 })]
    [InlineData("bib 1 0", new[] { 10 })]
    public void ExtractNumbers_SpacedDigitsInFinishCall_ParsesCorrectly(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("1 0 on course", new[] { 10 })]        // Spaced digits with following text
    [InlineData("bib 1 0 finish", new[] { 10 })]       // Spaced digits with surrounding text
    public void ExtractNumbers_SpacedDigitsWithContext_CombinesCorrectly(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("10", new[] { 10 })]           // Normal digit - still works
    [InlineData("one zero", new[] { 10 })]     // Word form - still works (handled by word parser)
    public void ExtractNumbers_TenVariousFormats_AllParseCorrectly(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    #endregion

    #region ExtractNumbers - Word-form digit sequences (digit-by-digit pronunciation)

    [Theory]
    [InlineData("one zero", new[] { 10 })]     // "1-0" spoken as words
    [InlineData("two three", new[] { 23 })]    // "2-3" spoken as words
    [InlineData("four two", new[] { 42 })]     // "4-2" spoken as words
    [InlineData("six six", new[] { 66 })]      // "6-6" spoken as words
    [InlineData("nine nine", new[] { 99 })]    // "9-9" spoken as words
    [InlineData("zero one", new[] { 1 })]      // "0-1" leading zero
    [InlineData("zero zero", new[] { 0 })]     // "0-0" double zero
    public void ExtractNumbers_WordFormDigitSequences_ParsesCorrectly(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("sight one zero", new[] { 10 })]
    [InlineData("cross two three", new[] { 23 })]
    [InlineData("finish four two", new[] { 42 })]
    [InlineData("bib six six", new[] { 66 })]
    public void ExtractNumbers_WordFormDigitsInFinishCall_ParsesCorrectly(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("one zero on two three in", new[] { 10, 23 })]
    [InlineData("four two on four three in", new[] { 42, 43 })]
    [InlineData("six six on six five in", new[] { 66, 65 })]
    [InlineData("nine nine on nine eight in", new[] { 99, 98 })]
    public void ExtractNumbers_WordFormDigitsInStartCall_ParsesBothBibs(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("one zero on 23 in", new[] { 10, 23 })]      // Mixed word-form and digits
    [InlineData("42 on four three in", new[] { 42, 43 })]    // Mixed digits and word-form
    [InlineData("one zero on twenty three in", new[] { 10, 23 })] // Word-form digits and compound word
    public void ExtractNumbers_MixedWordFormAndOtherFormats_ParsesCorrectly(string input, int[] expected)
    {
        var result = NumberParser.ExtractNumbers(input);
        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    #endregion

    #region ContainsSpokenDigits

    // The first four were scored as wrong bibs in real sessions.
    [Theory]
    [InlineData("1 7", 17)]
    [InlineData("1-9-1-2-0-1.", 19)]
    [InlineData("1-9-1-2-0-1.", 20)]
    [InlineData("1, 2, 1.", 12)]
    [InlineData("Four five one four six", 45)]
    [InlineData("eight one on eight two", 82)]
    public void ContainsSpokenDigits_DigitsSpokenTogether_ReturnsTrue(string text, int bib)
    {
        NumberParser.ContainsSpokenDigits(text, bib).Should().BeTrue();
    }

    [Theory]
    [InlineData("1 on 7 in", 17)]
    [InlineData("seven one", 17)]
    [InlineData("1 7", 7)]
    [InlineData("", 17)]
    public void ContainsSpokenDigits_OtherwiseReturnsFalse(string text, int bib)
    {
        NumberParser.ContainsSpokenDigits(text, bib).Should().BeFalse();
    }

    #endregion
}
