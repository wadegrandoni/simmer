using Simmer.Core.NatFIS.Models;

namespace Simmer.UI.Wpf.Services;

public interface IRacePrintService
{
    void PrintTimingWorksheet(string date, string eventName, string gender, string run, string system);
    void PrintStartList(Race race, string clubName, string raceInfo);
    void PrintCheatSheet();
}
