using FluentAssertions;
using Simmer.Core.Interop;

namespace Simmer.Core.Tests.Interop;

public class SplitSecondSettingsTests
{
    private static string Defaults(string serialLan, string usbTimerIndex) => $"""
        <TimingData>
        <SBDisplayTime>10</SBDisplayTime>
        <SerialLAN>{serialLan}</SerialLAN>
        <USBTimerIndex>{usbTimerIndex}</USBTimerIndex>
        <CustomSBUDPChecked>>N</CustomSBUDPChecked>>
        </TimingData>
        """;

    [Fact]
    public void NoTimer_IsPracticeMode()
    {
        var settings = SplitSecondSettings.Parse(Defaults("0", "0"));

        settings.TimerConfigured.Should().BeFalse();
        settings.PracticeModeWarning.Should().BeNull();
    }

    [Fact]
    public void UsbTimer_IsDetected()
    {
        // The settings found on a machine where F11/F12 silently did nothing.
        var settings = SplitSecondSettings.Parse(Defaults("2", "1"));

        settings.TimerConfigured.Should().BeTrue();
        settings.ConnectionDescription.Should().Be("USB (timer 1)");
        settings.PracticeModeWarning.Should().Contain("Timing > Setup and Test").And.Contain("Serial Port set to none");
    }

    [Fact]
    public void LanTimer_IsDetected()
    {
        SplitSecondSettings.Parse(Defaults("1", "0")).TimerConfigured.Should().BeTrue();
    }

    [Fact]
    public void UsbTimerIndex_AloneIsDetected()
    {
        SplitSecondSettings.Parse(Defaults("0", "3")).TimerConfigured.Should().BeTrue();
    }

    [Fact]
    public void MissingElements_AreNotTreatedAsATimer()
    {
        var settings = SplitSecondSettings.Parse("<TimingData>\n</TimingData>");

        settings.ConnectionType.Should().BeNull();
        settings.TimerConfigured.Should().BeFalse();
    }

    [Fact]
    public void DataFolder_IsAnExistingFolderOrTheDocumentsDefault()
    {
        // Split Second's data folder can be moved (it is C:\timing on one machine); the default is in Documents.
        var folder = SplitSecondSettings.DataFolder;
        var defaultFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Split Second", "National FIS");

        (Directory.Exists(folder) || folder == defaultFolder).Should().BeTrue();
        SplitSecondSettings.DefaultPath.Should().Be(Path.Combine(folder, "National FIS Defaults.NatFIS"));
    }

    [Fact]
    public void TryLoad_MissingFile_ReturnsNull()
    {
        SplitSecondSettings.TryLoad(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".NatFIS")).Should().BeNull();
    }

    [Fact]
    public void TryLoad_ReadsFile()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".NatFIS");
        File.WriteAllText(path, Defaults("2", "1"));
        try
        {
            SplitSecondSettings.TryLoad(path)!.TimerConfigured.Should().BeTrue();
        }
        finally
        {
            File.Delete(path);
        }
    }
}
