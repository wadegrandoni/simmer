using FluentAssertions;
using Simmer.Core.Simulation;

namespace Simmer.Core.Tests.Simulation;

public class BibTests
{
    [Theory]
    [InlineData("FA", true)]
    [InlineData("FB", true)]
    [InlineData("FC", true)]
    [InlineData("FD", false)] // FD is NOT a forerunner (only FA-FC)
    [InlineData("1", false)]
    [InlineData("99", false)]
    [InlineData("F1", false)] // F1 is not a forerunner bib format
    [InlineData("FE", false)] // FE is outside forerunner range (only FA-FC)
    public void IsForerunner_ReturnsCorrectValue(string bibValue, bool expected)
    {
        var bib = new Bib(bibValue);

        bib.IsForerunner.Should().Be(expected);
    }

    [Theory]
    [InlineData("FA", "F one")]
    [InlineData("FB", "F two")]
    [InlineData("FC", "F three")]
    [InlineData("FD", "FD")]  // FD is not a forerunner and not all digits, returns as-is
    [InlineData("1", "one")]
    [InlineData("7", "seven")]
    [InlineData("10", "one zero")]
    [InlineData("33", "three three")]
    [InlineData("42", "four two")]
    [InlineData("99", "nine nine")]
    public void AnnouncementValue_ReturnsCorrectValue(string bibValue, string expected)
    {
        var bib = new Bib(bibValue);

        bib.AnnouncementValue.Should().Be(expected);
    }

    [Fact]
    public void Bib_FromInt_CreatesStringValue()
    {
        var bib = new Bib(5);

        bib.Value.Should().Be("5");
        bib.IsForerunner.Should().BeFalse();
    }

    [Fact]
    public void Bib_ImplicitFromInt_Works()
    {
        Bib bib = 5;

        bib.Value.Should().Be("5");
    }

    [Fact]
    public void Bib_ImplicitFromString_Works()
    {
        Bib bib = "FA";

        bib.Value.Should().Be("FA");
        bib.IsForerunner.Should().BeTrue();
    }

    [Fact]
    public void Bib_Forerunner_CreatesCorrectBib()
    {
        var fa = Bib.Forerunner(0);
        var fb = Bib.Forerunner(1);
        var fc = Bib.Forerunner(2);

        fa.Value.Should().Be("FA");
        fb.Value.Should().Be("FB");
        fc.Value.Should().Be("FC");
    }

    [Fact]
    public void Bib_ToString_ReturnsValue()
    {
        var bib = new Bib("FA");

        bib.ToString().Should().Be("FA");
    }

    [Fact]
    public void Bib_CompareTo_ForerunnersSortBeforeRegularBibs()
    {
        var bibs = new List<Bib> { "5", "1", "FC", "FA", "3", "FB" };

        bibs.Sort();

        bibs.Select(b => b.Value).Should().BeEquivalentTo(
            new[] { "FA", "FB", "FC", "1", "3", "5" },
            options => options.WithStrictOrdering());
    }

    [Fact]
    public void Bib_CompareTo_RegularBibsSortNumerically()
    {
        var bibs = new List<Bib> { "10", "2", "1", "9" };

        bibs.Sort();

        bibs.Select(b => b.Value).Should().BeEquivalentTo(
            new[] { "1", "2", "9", "10" },
            options => options.WithStrictOrdering());
    }

    [Fact]
    public void Bib_Equality_WorksCorrectly()
    {
        var bib1 = new Bib("FA");
        var bib2 = new Bib("FA");
        var bib3 = new Bib("FB");

        bib1.Should().Be(bib2);
        bib1.Should().NotBe(bib3);
    }
}
