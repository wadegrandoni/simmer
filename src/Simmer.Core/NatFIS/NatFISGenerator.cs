using System.Xml.Linq;
using Simmer.Core.NatFIS.Models;

namespace Simmer.Core.NatFIS;

public class NatFISGenerator
{
    // Famous ski racer last names and nationality-appropriate first names
    // Compiled from 50+ years of World Cup, Olympic, and World Championship champions
    private static readonly string[] Nationalities = ["AUT", "SUI", "SWE", "ITA", "FRA", "NOR", "USA", "CAN", "GER", "SLO", "CRO"];

    private static readonly Dictionary<string, (string[] LastNames, string[] MaleFirstNames, string[] FemaleFirstNames)> NamesByNationality = new()
    {
        ["AUT"] = (
            ["KLAMMER", "MAIER", "HIRSCHER", "RAICH", "MOSER", "VEITH", "MAYER", "STROLZ",
             "KRIECHMAYR", "SCHWARZ", "HERBST", "REICHELT", "WALCHHOFER", "STROBL", "SCHILD",
             "PROELL", "GIRARDELLI", "GRISSMANN", "KNEISSL", "ORTLIEB", "STOCK", "EBERHARTER"],
            ["Franz", "Hermann", "Marcel", "Benjamin", "Matthias", "Stefan", "Hans", "Klaus",
             "Max", "Felix", "Rainer", "Michael", "Christian", "Patrick", "Johannes", "Vincent"],
            ["Anna", "Marlies", "Nicole", "Kathrin", "Elisabeth", "Michaela", "Petra", "Renate",
             "Annemarie", "Cornelia", "Regina", "Stefanie", "Tamara", "Carmen", "Eva", "Ramona"]
        ),
        ["SUI"] = (
            ["ZURBRIGGEN", "SCHNEIDER", "CUCHE", "ODERMATT", "FEUZ", "JANKA", "RUSSI", "MUELLER",
             "GUT", "GISIN", "VONGRUENIGEN", "HEINZER", "COLOGNA", "CAVIEZEL", "MEILLARD", "AERNI"],
            ["Pirmin", "Didier", "Marco", "Beat", "Carlo", "Bruno", "Daniel", "Patrick",
             "Bernhard", "Peter", "Paul", "Urs", "Martin", "Joel", "Loic", "Gino"],
            ["Vreni", "Lara", "Michelle", "Corinne", "Maria", "Dominique", "Wendy", "Brigitte",
             "Sonja", "Erika", "Jasmine", "Camille", "Joana", "Priska", "Andrea", "Melanie"]
        ),
        ["SWE"] = (
            ["STENMARK", "MYHRER", "HANSDOTTER", "HECTOR", "HARGIN", "BYGGMARK", "ZETTEL",
             "LARSSON", "SWENN", "PAERSON", "JAKOBSEN", "LINDELL", "FJALLSTROM", "NORBERG"],
            ["Ingemar", "Andre", "Markus", "Mattias", "Jens", "Lars", "Erik", "Per",
             "Sven", "Jonas", "Patrik", "Fredrik", "Johan", "Gustav", "Oscar", "Axel"],
            ["Frida", "Anja", "Pernilla", "Sara", "Maria", "Anna", "Jessica", "Therese",
             "Helena", "Ylva", "Ebba", "Emelie", "Kajsa", "Elin", "Ida", "Sofia"]
        ),
        ["ITA"] = (
            ["TOMBA", "THOENI", "BRIGNONE", "GOGGIA", "COMPAGNONI", "PARIS", "FILL", "GROSS",
             "RAZZOLI", "MOELGG", "INNERHOFER", "RUNGGALDIER", "GHEDINA", "TONETTI", "VINATZER"],
            ["Alberto", "Gustav", "Luca", "Dominik", "Manfred", "Giuliano", "Pietro", "Massimo",
             "Cristian", "Patrick", "Christof", "Werner", "Alex", "Simon", "Stefano", "Matteo"],
            ["Federica", "Sofia", "Elena", "Deborah", "Isolde", "Nadia", "Daniela", "Denise",
             "Francesca", "Marta", "Roberta", "Chiara", "Valentina", "Giulia", "Irene", "Serena"]
        ),
        ["FRA"] = (
            ["KILLY", "PINTURAULT", "WORLEY", "NOEL", "THEAUX", "POISSON", "OREILLER", "GOITSCHEL",
             "ALPHAND", "GRANGE", "FOURCADE", "MISSILLIER", "FAIVRE", "MUFFAT", "CLAREY", "FANARA"],
            ["Jean-Claude", "Alexis", "Clement", "Luc", "Julien", "Thomas", "Adrien", "Cyprien",
             "Mathieu", "Gauthier", "Jean-Baptiste", "Maxence", "Thibaut", "Blaise", "Victor", "Nils"],
            ["Tessa", "Carole", "Perrine", "Nastasia", "Marion", "Sandrine", "Ingrid", "Florence",
             "Marie", "Anne", "Clara", "Doriane", "Romane", "Laurie", "Camille", "Lea"]
        ),
        ["NOR"] = (
            ["SVINDAL", "KJUS", "KRISTOFFERSEN", "JANSRUD", "KILDE", "AAMODT", "LUND", "FURUSETH",
             "SKJERDAL", "BRAATHEN", "HAUGEN", "NORSTEGAARD", "MCGRATH", "WINDINGSTAD", "FOSS"],
            ["Aksel", "Lasse", "Henrik", "Kjetil", "Leif", "Ole", "Bjorn", "Aleksander",
             "Atle", "Harald", "Lars", "Magnus", "Sebastian", "Lucas", "Timon", "Adrian"],
            ["Ragnhild", "Nina", "Maren", "Kajsa", "Thea", "Ingrid", "Kristin", "Marte",
             "Randi", "Else", "Astrid", "Kari", "Helga", "Thea", "Maria", "Silje"]
        ),
        ["USA"] = (
            ["VONN", "SHIFFRIN", "MILLER", "STREET", "MANCUSO", "LIGETY", "WEIBRECHT", "JOHNSON",
             "COCHRAN", "MAHRE", "NYMAN", "GANONG", "GOLDBERG", "FORD", "BENNETT", "RADAMUS"],
            ["Bode", "Ted", "Tommy", "Travis", "Steven", "Ryan", "Jake", "Bryce",
             "Jared", "Andrew", "Phil", "Kyle", "Sam", "Luke", "River", "Isaiah"],
            ["Lindsey", "Mikaela", "Picabo", "Julia", "Laurenne", "Katie", "Alice", "Nina",
             "Resi", "Paula", "AJ", "Kaylin", "Jackie", "Bella", "Keely", "Ainsley"]
        ),
        ["CAN"] = (
            ["PODBORSKI", "READ", "MURRAY", "IRWIN", "GUAY", "CRAWFORD", "OSBORNE", "GRENIER",
             "THOMPSON", "LEE", "CRICHTON", "REUBEN", "THOMSEN", "POISSON", "FRENETTE", "REMME"],
            ["Erik", "Steve", "Ken", "Dave", "Manuel", "Jan", "Robbie", "Jeff",
             "Dustin", "James", "Cameron", "Brady", "Trevor", "Brodie", "Simon", "Jeffrey"],
            ["Nancy", "Kerrin", "Karen", "Gail", "Emily", "Melanie", "Larisa", "Candace",
             "Kelly", "Erin", "Georgia", "Ali", "Cassidy", "Valérie", "Marie-Michèle", "Laurence"]
        ),
        ["GER"] = (
            ["NEUREUTHER", "RIESCH", "REBENSBURG", "WASMEIER", "LUITZ", "STRAUB", "ERTL", "DUERR",
             "WEIRATHER", "HOSP", "DOPFER", "STEHLE", "KEPPLER", "HOLZMANN", "SCHMID", "SCHMOTZ"],
            ["Felix", "Fritz", "Markus", "Josef", "Andreas", "Florian", "Linus", "Alexander",
             "Stefan", "Thomas", "Sebastian", "Dominik", "Tobias", "Julian", "Fabian", "Jonas"],
            ["Maria", "Viktoria", "Lena", "Kira", "Marina", "Hilde", "Katja", "Martina",
             "Christina", "Petra", "Michaela", "Monika", "Andrea", "Eva", "Emma", "Lena"]
        ),
        ["SLO"] = (
            ["MAZE", "KRANJEC", "STUHEC", "FERK", "KOREN", "JERMAN", "HROBAT", "BUCIK",
             "VALENČIČ", "ČATER", "KLINE", "DVORNIK", "ROBNIK", "HROVAT", "SLOKAR"],
            ["Zan", "Bojan", "Rok", "Andrej", "Mitja", "Jure", "Klemen", "Martin",
             "Stefan", "Miha", "Tilen", "Nejc", "Žan", "Urban", "Blaž", "Luka"],
            ["Tina", "Ilka", "Ana", "Petra", "Marusa", "Spela", "Andreja", "Alenka",
             "Katja", "Nataša", "Meta", "Nika", "Sara", "Tanja", "Urška", "Maruša"]
        ),
        ["CRO"] = (
            ["KOSTELIC", "ZUBCIC", "VIDOVIC", "RODES", "LJUTIC", "POPOVIC", "KOLEGA", "KOMŠIĆ",
             "CVJETKO", "BRKIC", "JEZERSEK", "TREMMEL", "ŠTIMAC", "PAVELIĆ", "MATKOVIĆ"],
            ["Ivica", "Filip", "Samuel", "Istok", "Elias", "Matej", "Luka", "Ivan",
             "Ante", "Josip", "Kristijan", "Marin", "Nikola", "Antonio", "Lovro", "Patrik"],
            ["Janica", "Leona", "Zrinka", "Ana", "Andrea", "Nika", "Ida", "Sara",
             "Lucija", "Petra", "Marta", "Nina", "Karla", "Tea", "Klara", "Mia"]
        )
    };

    // Western Canadian ski clubs from BC Alpine and Alberta Alpine
    private static readonly (string Abbreviation, string FullName)[] WesternCanadianClubs =
    [
        // BC Alpine - Coast Zone
        ("CYPRE", "Cypress Ski Club"),
        ("GROUS", "Grouse Mountain Tyee Ski Club"),
        ("MANN", "Manning Ski Club"),
        ("SEYMR", "Mt Seymour Ski Club"),
        ("MTWAS", "Mt Washington Ski Club"),
        ("SMSC", "Sasquatch Mtn Ski Club"),
        ("VST", "Vancouver Ski Team"),
        ("WHIST", "Whistler Mountain Ski Club"),
        // BC Alpine - Kootenay Zone
        ("BDOGS", "Black Dogs Ski Club"),
        ("FERNI", "Fernie Alpine Ski Team"),
        ("GKHAT", "Golden Kicking Horse Alpine Team"),
        ("KAT", "Kimberley Alpine Team"),
        ("PHOEN", "Phoenix Ski Club"),
        ("REDMT", "Red Mountain Racers"),
        ("NAKUS", "Summit Lake Racers"),
        ("FAIR", "Team Fairmont"),
        ("WHWTR", "Whitewater Ski Team"),
        ("WINDR", "Windermere Valley Ski Club"),
        // BC Alpine - North Zone
        ("DAWSO", "Bear Mountain"),
        ("LIGHT", "Lightning Creek Ski Club"),
        ("STJAM", "Murray Ridge Alpine Team"),
        ("PINE", "Powder King Ski Club"),
        ("PGEOR", "Prince George Ski Club"),
        ("SMTRS", "Smithers Ski & Snowboard Club"),
        // BC Alpine - Okanagan Zone
        ("APEX", "Apex Ski Club"),
        ("BIGWH", "Big White Ski Club"),
        ("HARPR", "Harper Mountain Ski Club"),
        ("OST", "Okanagan Ski Team"),
        ("REVEL", "Revelstoke Ski Club"),
        ("SPAC", "Sun Peaks Alpine Club"),
        ("VERNO", "Vernon Ski Club"),
        // Alberta Alpine
        ("BANFF", "Banff Alpine Racers"),
        ("BVQ", "Bow Valley Quikies"),
        ("CARC", "Calgary Alpine Racing Club"),
        ("CAS", "Calgary Alpine Snoflyers"),
        ("CWASC", "Calgary Westside Alpine Ski Club"),
        ("FAST", "FAST"),
        ("JSC", "Jasper Ski Club"),
        ("KAR", "Kananaskis Alpine Racers"),
        ("LLAM", "Lake Louise All Mountain"),
        ("LLG", "Lake Louise Grizzlies"),
        ("LKLSE", "Lake Louise Ski Club"),
        ("NASA", "Nakiska Alpine Ski Association"),
        ("NATC", "National Alpine Training Centre"),
        ("PANO", "Team Panorama"),
        ("PASKA", "Paskapoo Ski Club"),
        ("RHSC", "Rabbit Hill Ski Club"),
        ("RHST", "Rabbit Hill Race Team"),
        ("SNOW", "Snow Valley Ski Club"),
        ("SUNSH", "Sunshine Alpine Racers"),
        ("SSS", "Sunshine Speedsters"),
        ("RDSC", "Red Deer Ski Club"),
        ("EVLVE", "Evolve Ski and Snowboard Club"),
        ("FMAC", "Fort McMurray Ski Club"),
        ("MAST", "Mount Allen Ski Team"),
        ("WSC", "Westcastle Ski Club")
    ];

    public static string GenerateSuggestedFileName(string raceName, string raceType, string gender)
    {
        return $"{raceName.Replace(" ", "_")}_{raceType}_{gender}.NatFIS";
    }

    public Race GenerateRace(string raceName, string raceType, string gender, int competitorCount, bool includeForerunners = true, bool randomOrder = false)
    {
        var competitors = new List<Competitor>();

        if (includeForerunners)
        {
            competitors.AddRange(GenerateForerunners(gender));
        }

        var regularCompetitors = GenerateCompetitors(competitorCount, gender);

        if (randomOrder)
        {
            // Shuffle the start numbers while keeping bibs intact
            var random = new Random();
            var startNumbers = regularCompetitors.Select(c => c.StartNumber).OrderBy(_ => random.Next()).ToList();
            for (int i = 0; i < regularCompetitors.Count; i++)
            {
                regularCompetitors[i].StartNumber = startNumbers[i];
            }
            // Sort by new start number so they appear in start order
            regularCompetitors = regularCompetitors.OrderBy(c => c.StartNumber).ToList();
        }

        competitors.AddRange(regularCompetitors);

        var race = new Race
        {
            CurrentSex = gender,
            Header = new Header
            {
                RaceName = raceName,
                RaceType = GetRaceTypeCode(raceType),
                NumRuns = raceType == "SL" ? 2 : 1,
                RaceDate = DateTime.Today.ToOADate().ToString("F0"),
                Location = "TRAINING COURSE",
                Organization = "SIMMER TRAINING",
                CourseName = "SIMMER SKI AREA",
                StartElevation = 2000,
                FinishElevation = 1700,
                VerticalDrop = 300
            },
            Competitors = competitors
        };

        return race;
    }

    private List<Competitor> GenerateForerunners(string gender, int count = 3)
    {
        var random = new Random();
        var forerunners = new List<Competitor>();

        // Generate up to 3 forerunners (FA, FB, FC)
        for (int i = 0; i < Math.Min(count, 3); i++)
        {
            // Pick random nationality
            var nation = Nationalities[random.Next(Nationalities.Length)];
            var names = NamesByNationality[nation];

            // Pick random last name from that nationality
            var lastName = names.LastNames[random.Next(names.LastNames.Length)];

            // Pick first name matching gender and nationality
            var firstNames = gender == "Men" ? names.MaleFirstNames : names.FemaleFirstNames;
            var firstName = firstNames[random.Next(firstNames.Length)];

            // Pick random Western Canadian ski club
            var club = WesternCanadianClubs[random.Next(WesternCanadianClubs.Length)];

            forerunners.Add(new Competitor
            {
                Bib = $"F{(char)('A' + i)}",
                StartNumber = -(count - i), // FA = -4, FB = -3, FC = -2, FD = -1
                Name = $"{lastName}, {firstName}",
                Nation = nation,
                Club = club.Abbreviation,
                NatCode = $" {100000 + random.Next(99999)}"
            });
        }

        return forerunners;
    }

    public void SaveToFile(Race race, string filePath)
    {
        var doc = GenerateDocument(race);
        doc.Save(filePath);
    }

    public string GenerateXml(Race race)
    {
        var doc = GenerateDocument(race);
        return doc.ToString();
    }

    private XDocument GenerateDocument(Race race)
    {
        var sexElement = GenerateSexElement(race);

        var root = new XElement("SST_USSA_FIS_Race",
            new XElement("CurrentSex", race.CurrentSex),
            sexElement,
            GenerateEmptyOtherSex(race.CurrentSex),
            new XElement("TimingLog",
                race.TimingLog.Select(log => new XElement("Log", log))
            )
        );

        ExpandEmptyElements(root);

        // No comments: Split Second 27.02 rejects any file containing one.
        return new XDocument(
            new XDeclaration("1.0", "UTF-8", null),
            root
        );
    }

    // Sections that hold other elements, as opposed to single values.
    private static readonly HashSet<string> SectionElements =
        ["Officials", "RunData1", "RunData2", "FFactors", "RTData", "FISLiveData", "Notes", "TimingLog"];

    /// <summary>
    /// Writes empty elements the way Split Second does. It reads race files line by line: self-closing tags
    /// are rejected, and an empty section opened and closed on one line silently loses every competitor.
    /// </summary>
    private static void ExpandEmptyElements(XElement root)
    {
        foreach (var element in root.Descendants().Where(e => e.IsEmpty).ToList())
        {
            // Sections need the end tag on its own line; empty values stay on one line.
            element.Value = SectionElements.Contains(element.Name.LocalName) ? "\n" : "";
        }
    }

    private XElement GenerateSexElement(Race race)
    {
        var header = race.Header ?? new Header();

        // Separate forerunners from regular competitors
        var forerunners = race.Competitors.Where(c => c.Bib.StartsWith("F") && c.Bib.Length == 2).ToList();
        var regularCompetitors = race.Competitors.Where(c => !c.Bib.StartsWith("F") || c.Bib.Length != 2).ToList();

        return new XElement(race.CurrentSex,
            new XElement("NumberComps", regularCompetitors.Count),
            new XElement("Header",
                new XElement("Country", "USA"),
                new XElement("GoverningBody", header.Organization ?? "SIMMER TRAINING"),
                new XElement("LGB", "NAT"),
                new XElement("ClubName", "SIMMER CLUB"),
                new XElement("SkiAreaName", header.CourseName ?? "SIMMER SKI AREA"),
                new XElement("State", "CO"),
                new XElement("TimingEquipment", "SIMMER SIMULATOR"),
                new XElement("RaceName", header.RaceName ?? "SIMMER TRAINING RACE"),
                new XElement("USSARaceCode", "SIM01"),
                new XElement("RaceDate", header.RaceDate ?? DateTime.Today.ToOADate().ToString("F0")),
                new XElement("RaceType", header.RaceType),
                new XElement("RaceLevel", "U"),
                new XElement("RaceLocation", header.Location ?? "TRAINING COURSE"),
                new XElement("StartElev", header.StartElevation),
                new XElement("FinishElev", header.FinishElevation),
                new XElement("NumRuns", header.NumRuns),
                new XElement("NumInTopSeed", 30),
                new XElement("NumToReverse", 30),
                new XElement("ScoredRace", "Y"),
                new XElement("USCSAVideoOutput", "Y")
            ),
            new XElement("Officials"),
            GenerateRunData1(forerunners),
            new XElement("RunData2",
                new XElement("StartTime", "50400")
            ),
            new XElement("FFactors",
                new XElement("FNumber1", "1250"),
                new XElement("FNumber2", "730"),
                new XElement("FNumber3", "1010"),
                new XElement("FNumber4", "1190"),
                new XElement("FNumber5", "1360"),
                new XElement("FNumber6", "850")
            ),
            new XElement("RTData"),
            new XElement("FISLiveData"),
            new XElement("Notes",
                new XElement("CurrentPage", "0")
            ),
            // Only write regular competitors as Comp elements, not forerunners
            regularCompetitors.Select(GenerateCompetitorElement)
        );
    }

    /// <summary>
    /// Generates the RunData1 element with forerunner names.
    /// Note: "Forunner" (not "Forerunner") matches Split Second's NatFIS format.
    /// </summary>
    private XElement GenerateRunData1(List<Competitor> forerunners)
    {
        var runData = new XElement("RunData1");

        // Write forerunners as Forunner1, Forunner2, Forunner3
        for (int i = 0; i < forerunners.Count && i < 3; i++)
        {
            runData.Add(new XElement($"Forunner{i + 1}",
                new XElement("Name", forerunners[i].Name)));
        }

        runData.Add(new XElement("StartTime", "36000"));
        return runData;
    }

    private XElement GenerateEmptyOtherSex(string currentSex)
    {
        var otherSex = currentSex == "Men" ? "Women" : "Men";
        return new XElement(otherSex,
            new XElement("NumberComps", 0),
            new XElement("Header",
                new XElement("Country", "USA"),
                new XElement("RaceType", 2),
                new XElement("NumRuns", 2)
            ),
            new XElement("Officials"),
            new XElement("RunData1"),
            new XElement("RunData2"),
            new XElement("FFactors"),
            new XElement("RTData"),
            new XElement("FISLiveData"),
            new XElement("Notes")
        );
    }

    private XElement GenerateCompetitorElement(Competitor comp)
    {
        var element = new XElement("Comp",
            new XElement("Bib", comp.Bib),
            new XElement("Name", comp.Name),
            new XElement("StartNumber", comp.StartNumber),
            new XElement("USSANumber", comp.NatCode ?? $" {100000 + Math.Abs(comp.StartNumber)}"),
            new XElement("CompClass", "U16"),
            new XElement("Team", comp.Club ?? "TRAIN"),
            new XElement("YearOfBirth", DateTime.Now.Year - 16),
            new XElement("UssaPoints1", "99900"),
            new XElement("UssaPoints2", "50000"),
            new XElement("UssaPoints3", "50000"),
            new XElement("UssaPoints4", "50000"),
            new XElement("UssaPoints5", "99900"),
            new XElement("FisPoints1", "99900"),
            new XElement("FisPoints2", "99900"),
            new XElement("FisPoints3", "99900"),
            new XElement("FisPoints4", "99900"),
            new XElement("FisPoints5", "99900"),
            new XElement("FisPoints6", "99900"),
            new XElement("ClubQuota", comp.Club ?? "TRAIN"),
            new XElement("Custom1", comp.Club ?? "TRAIN")
        );

        if (comp.Time1 != null)
        {
            element.Add(GenerateTimeElement("Time1", comp.Time1));
        }

        if (comp.Time2 != null)
        {
            element.Add(GenerateTimeElement("Time2", comp.Time2));
        }

        return element;
    }

    private XElement GenerateTimeElement(string name, TimeRecord time)
    {
        var element = new XElement(name,
            new XElement("Status", time.Status),
            new XElement("MicroStart", time.MicroStart),
            new XElement("MicroFinish", time.MicroFinish),
            new XElement("MicroElapsed", time.MicroElapsed)
        );

        // DSQ entries (Status=4) include the gate number where the infraction occurred
        if (time.IsDSQ && time.GateNumber.HasValue)
        {
            element.Add(new XElement("GateNumber", time.GateNumber.Value));
        }

        return element;
    }

    private List<Competitor> GenerateCompetitors(int count, string gender)
    {
        var random = new Random();
        var competitors = new List<Competitor>();

        for (int i = 1; i <= count; i++)
        {
            // Pick random nationality
            var nation = Nationalities[random.Next(Nationalities.Length)];
            var names = NamesByNationality[nation];

            // Pick random last name from that nationality
            var lastName = names.LastNames[random.Next(names.LastNames.Length)];

            // Pick first name matching gender and nationality
            var firstNames = gender == "Men" ? names.MaleFirstNames : names.FemaleFirstNames;
            var firstName = firstNames[random.Next(firstNames.Length)];

            // Pick random Western Canadian ski club
            var club = WesternCanadianClubs[random.Next(WesternCanadianClubs.Length)];

            competitors.Add(new Competitor
            {
                Bib = i.ToString(),
                StartNumber = i,
                Name = $"{lastName}, {firstName}",
                Nation = nation,
                Club = club.Abbreviation,
                NatCode = $" {100000 + random.Next(99999)}"
            });
        }

        return competitors;
    }

    private static int GetRaceTypeCode(string raceType)
    {
        return raceType.ToUpperInvariant() switch
        {
            "DH" => 1,
            "SL" => 2,
            "GS" => 3,
            "SG" => 4,
            "AC" => 5,
            _ => 2
        };
    }
}
