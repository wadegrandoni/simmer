using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Simmer.Core.NatFIS.Models;

namespace Simmer.Core.NatFIS;

public class NatFISParser
{
    public Race Parse(string filePath)
    {
        // Allow for Split Second having the file open.
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return ParseFromString(Decode(buffer.ToArray()));
    }

    /// <summary>
    /// Decodes a race file. Split Second 27.02 declares UTF-8 but saves in the Windows ANSI code page, so a
    /// name such as "Žan" is not valid UTF-8. Simmer and earlier Split Second versions write real UTF-8.
    /// </summary>
    private static string Decode(byte[] bytes)
    {
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            // Code page 0 is the system's ANSI code page.
            return CodePagesEncodingProvider.Instance.GetEncoding(0)!.GetString(bytes);
        }
    }

    public Race ParseFromString(string xml)
    {
        var doc = XDocument.Parse(xml);
        return ParseDocument(doc);
    }

    private Race ParseDocument(XDocument doc)
    {
        var root = doc.Root ?? throw new InvalidOperationException("Invalid NatFIS file: no root element");

        if (root.Name.LocalName != "SST_USSA_FIS_Race")
        {
            throw new InvalidOperationException($"Invalid NatFIS file: expected SST_USSA_FIS_Race root element, got {root.Name.LocalName}");
        }

        var race = new Race
        {
            CurrentSex = root.Element("CurrentSex")?.Value ?? "Men"
        };

        // Parse timing log first (needed for forerunner finish times)
        var timingLogEntries = new List<string>();
        var timingLog = root.Element("TimingLog");
        if (timingLog != null)
        {
            timingLogEntries = timingLog.Elements("Log")
                .Select(e => e.Value)
                .ToList();
            race.TimingLog = timingLogEntries;
        }

        // Parse the appropriate sex section
        var sexElement = root.Element(race.CurrentSex);
        if (sexElement != null)
        {
            race.Header = ParseHeader(sexElement.Element("Header"));

            // Parse forerunners from RunData1 with timing info from log
            var forerunners = ParseForerunners(sexElement.Element("RunData1"), timingLogEntries);

            // Parse regular competitors
            var competitors = ParseCompetitors(sexElement);

            // Prepend forerunners to competitors list
            race.Competitors = forerunners.Concat(competitors).ToList();
        }

        return race;
    }

    private Header? ParseHeader(XElement? headerElement)
    {
        if (headerElement == null) return null;

        return new Header
        {
            RaceName = headerElement.Element("RaceName")?.Value,
            RaceType = ParseInt(headerElement.Element("RaceType")?.Value),
            NumRuns = ParseInt(headerElement.Element("NumRuns")?.Value),
            RaceDate = headerElement.Element("RaceDate")?.Value,
            Location = headerElement.Element("RaceLocation")?.Value,
            Organization = headerElement.Element("GoverningBody")?.Value,
            CourseName = headerElement.Element("SkiAreaName")?.Value,
            CourseSetter = GetCourseSetterName(headerElement.Parent),
            StartElevation = ParseInt(headerElement.Element("StartElev")?.Value),
            FinishElevation = ParseInt(headerElement.Element("FinishElev")?.Value),
            HomologationNumber = headerElement.Parent?.Element("RunData1")?.Element("Homologation")?.Value
        };
    }

    private string? GetCourseSetterName(XElement? parent)
    {
        var officials = parent?.Element("Officials");
        return officials?.Element("CrsSetter1")?.Element("Name")?.Value;
    }

    /// <summary>
    /// Parses forerunners from the RunData1 section.
    /// NatFIS files store forerunners as Forunner1, Forunner2, etc. (note the typo is intentional - it matches Split Second's format).
    /// Finish times are extracted from the TimingLog since Split Second doesn't store them in structured elements.
    /// </summary>
    private List<Competitor> ParseForerunners(XElement? runData, List<string> timingLog)
    {
        var forerunners = new List<Competitor>();
        if (runData == null) return forerunners;

        // Parse finish times from timing log
        var finishTimes = ParseForerunnerFinishTimes(timingLog);

        // Parse up to 3 forerunners (Forunner1 through Forunner3)
        // Note: "Forunner" is the actual element name in Split Second's NatFIS format (typo)
        for (int i = 1; i <= 3; i++)
        {
            var forunner = runData.Element($"Forunner{i}");
            if (forunner != null)
            {
                var name = forunner.Element("Name")?.Value?.Trim();
                if (!string.IsNullOrEmpty(name))
                {
                    var bib = $"F{(char)('A' + i - 1)}";
                    var competitor = new Competitor
                    {
                        Bib = bib,
                        Name = name,
                        // Negative start numbers so they sort before racers
                        // Use (i - 4) so FA=-3, FB=-2, FC=-1, ensuring correct ascending order
                        StartNumber = i - 4
                    };

                    // Add Time1 if finish time exists in log
                    if (finishTimes.TryGetValue(bib, out var microFinish))
                    {
                        competitor.Time1 = new TimeRecord
                        {
                            Status = 1,  // Finished
                            MicroFinish = microFinish
                        };
                    }

                    forerunners.Add(competitor);
                }
            }
        }

        return forerunners;
    }

    /// <summary>
    /// Parses forerunner finish times from the TimingLog entries.
    /// Split Second stores forerunner times in log format: "Bib FA   finish assigned 16:15:06.000000 run 1"
    /// </summary>
    private static Dictionary<string, long> ParseForerunnerFinishTimes(List<string> timingLog)
    {
        var times = new Dictionary<string, long>();
        // Match: "Bib FA   finish assigned 16:15:06.000000 run 1"
        var pattern = @"Bib\s+(F[ABC])\s+finish assigned\s+(\d{1,2}):(\d{2}):(\d{2})\.(\d+)\s+run";

        foreach (var line in timingLog)
        {
            var match = Regex.Match(line, pattern);
            if (match.Success)
            {
                var bib = match.Groups[1].Value;
                var hours = int.Parse(match.Groups[2].Value);
                var minutes = int.Parse(match.Groups[3].Value);
                var seconds = int.Parse(match.Groups[4].Value);
                var microsStr = match.Groups[5].Value.PadRight(6, '0').Substring(0, 6);
                var micros = int.Parse(microsStr);

                // Convert to microseconds since midnight
                long totalMicros = ((hours * 3600L + minutes * 60L + seconds) * 1_000_000L) + micros;
                times[bib] = totalMicros;
            }
        }
        return times;
    }

    private List<Competitor> ParseCompetitors(XElement sexElement)
    {
        return sexElement.Elements("Comp")
            .Select(ParseCompetitor)
            .ToList();
    }

    private Competitor ParseCompetitor(XElement comp)
    {
        return new Competitor
        {
            Bib = comp.Element("Bib")?.Value ?? "",
            Name = comp.Element("Name")?.Value,
            StartNumber = ParseInt(comp.Element("StartNumber")?.Value),
            Club = comp.Element("ClubQuota")?.Value ?? comp.Element("Team")?.Value,
            Nation = comp.Element("Nation")?.Value,
            FISCode = comp.Element("FISNumber")?.Value,
            NatCode = comp.Element("USSANumber")?.Value?.Trim(),
            FISPoints = ParseDouble(comp.Element("FisPoints4")?.Value),
            SeedPoints = ParseDouble(comp.Element("UssaPoints4")?.Value),
            Time1 = ParseTimeRecord(comp.Element("Time1")),
            Time2 = ParseTimeRecord(comp.Element("Time2"))
        };
    }

    private TimeRecord? ParseTimeRecord(XElement? timeElement)
    {
        if (timeElement == null) return null;

        var status = ParseInt(timeElement.Element("Status")?.Value);
        if (status == 0) return null;

        var timeRecord = new TimeRecord
        {
            Status = status,
            MicroStart = ParseLong(timeElement.Element("MicroStart")?.Value),
            MicroFinish = ParseLong(timeElement.Element("MicroFinish")?.Value),
            MicroElapsed = ParseLong(timeElement.Element("MicroElapsed")?.Value)
        };

        // DSQ entries (Status=4) include the gate number where the infraction occurred
        if (timeRecord.IsDSQ)
        {
            var gateNumberValue = timeElement.Element("GateNumber")?.Value;
            if (!string.IsNullOrEmpty(gateNumberValue))
            {
                timeRecord.GateNumber = ParseInt(gateNumberValue);
            }
        }

        return timeRecord;
    }

    private static int ParseInt(string? value)
    {
        return int.TryParse(value, out var result) ? result : 0;
    }

    private static long ParseLong(string? value)
    {
        return long.TryParse(value, out var result) ? result : 0;
    }

    private static double ParseDouble(string? value)
    {
        return double.TryParse(value, out var result) ? result : 0;
    }
}
