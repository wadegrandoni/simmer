using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using Simmer.Core.NatFIS.Models;

namespace Simmer.UI.Wpf.Services;

public class RacePrintService : IRacePrintService
{
    public void PrintTimingWorksheet(string date, string eventName, string gender, string run, string system)
    {
        var pdfPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Westcastle_Ski_Club_Race_Summary.pdf");

        if (!File.Exists(pdfPath))
        {
            throw new FileNotFoundException("Timing worksheet template not found.", pdfPath);
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = pdfPath,
            UseShellExecute = true
        });
    }

    public void PrintStartList(Race race, string clubName, string raceInfo)
    {
        // Filter out forerunners (bibs starting with F)
        var racers = race.Competitors
            .Where(c => !c.Bib.StartsWith("F", StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.StartNumber)
            .ToList();

        var (document, section) = NewDocument(landscape: false, marginInches: 0.5, fontSize: 10);

        AddTitle(section, "START LIST", 18, spaceAfter: 5);
        AddCentered(section, raceInfo, 12);
        if (!string.IsNullOrEmpty(clubName))
        {
            AddCentered(section, clubName, 11);
        }
        section.LastParagraph!.Format.SpaceAfter = 10;

        // One table holding two lists side by side, with an empty column between them.
        var table = NewTable(section, 9, 35, 40, 105, 70, 40, 35, 40, 105, 70);
        var header = table.AddRow();
        header.HeadingFormat = true;
        header.Format.Font.Bold = true;

        var midpoint = (racers.Count + 1) / 2;
        FillHeader(header, 0);
        if (racers.Count > midpoint) FillHeader(header, 5);

        for (var i = 0; i < midpoint; i++)
        {
            var row = table.AddRow();
            FillRacer(row, 0, racers[i]);
            if (midpoint + i < racers.Count) FillRacer(row, 5, racers[midpoint + i]);
        }

        var footer = section.Footers.Primary.AddParagraph("Page ");
        footer.Format.Alignment = ParagraphAlignment.Center;
        footer.AddPageField();
        footer.AddText(" of ");
        footer.AddNumPagesField();

        PrintDocument(document);
    }

    private static void FillHeader(Row row, int firstColumn)
    {
        var titles = new[] { "Pos", "Bib", "Racer", "Club" };
        for (var i = 0; i < titles.Length; i++)
        {
            FillCell(row.Cells[firstColumn + i], titles[i], centered: i < 2).Shading.Color = HeaderColor;
        }
    }

    private static void FillRacer(Row row, int firstColumn, Competitor racer)
    {
        FillCell(row.Cells[firstColumn], racer.StartNumber.ToString(), centered: true);
        FillCell(row.Cells[firstColumn + 1], racer.Bib, centered: true);
        FillCell(row.Cells[firstColumn + 2], racer.Name ?? "");
        FillCell(row.Cells[firstColumn + 3], racer.Club ?? "");
    }

    public void PrintCheatSheet()
    {
        var (document, section) = NewDocument(landscape: true, marginInches: 0.4, fontSize: 8);

        AddTitle(section, "TIMING OPERATOR CHEAT SHEET", 16, spaceAfter: 8);

        var table = NewTable(section, 8, 169, 353, 212);
        var header = table.AddRow();
        header.HeadingFormat = true;
        header.Format.Font.Bold = true;
        FillCell(header.Cells[0], "Race Happening").Shading.Color = HeaderColor;
        FillCell(header.Cells[1], "Expected Script").Shading.Color = HeaderColor;
        FillCell(header.Cells[2], "Your Actions").Shading.Color = HeaderColor;

        // F1 Hand Times Row
        AddCheatSheetRow(table,
            "F1 - First Racer - Last Racer",
            "Click Request Hand Times button for start/finish after pulse",
            "Record hand times on your race worksheet, calc elapsed times and confirm alignment with system times. Save for later inclusion in timing report.",
            "#F0FFF0");

        // Normal Start Row
        AddCheatSheetRow(table,
            "Normal start",
            "Starter: \"{prev} on, {bib} in\"\nTiming Operator: \"{prev} on, {bib} in\"",
            "Confirm skier on course in timing system and record a tick beside bib on your start list",
            "#F0FFF0");

        // Skier in Sight Row
        AddCheatSheetRow(table,
            "Skier in sight of finish controller",
            "Finish Controller: \"Sight {bib}\"\nTiming Operator: \"Sight {bib}\"",
            "Watch timing system as skier is expected to cross to make sure finish pulse aligns with expected Finish Controller finish announcement",
            "#F0FFF0");

        // Skier Finishes Row
        AddCheatSheetRow(table,
            "Skier finishes run",
            "Finish Controller: \"Finish {bib}\"\nTiming Operator: \"Finish {bib}\"",
            "Confirm skier finished in timing system and mark skier on start list with a vertical tick to make a plus sign indicating they finished",
            "#F0FFF0");

        // DNS Row
        AddCheatSheetRow(table,
            "Skier will not enter the starting gate (DNS)",
            "Starter: \"{prev} on, {bib} missing\"\nTiming Operator: \"{prev} on, {bib} missing\" (echo with \"missing\")\nJury: \"Racer {bib} is DNS, Did Not Start\" / \"Bib {bib} DNS\" / \"{bib} has withdrawn, mark as DNS\"\nTiming Operator (Jury Radio): \"Timing confirms {bib} Did Not Start\"",
            "Set next skier in gate in timing system, mark on worksheets racer as DNS",
            "#F8F8F8");

        // Provisional Start Row
        AddCheatSheetRow(table,
            "DNS skier shows up later for provisional start",
            "Jury: \"We have Bib {bib} who was DNS now starting provisionally\" / \"Bib {bib} is ready for provisional start, was DNS earlier\" / \"DNS Bib {bib} will now start provisionally\"\nTiming Operator (Jury Radio): \"Timing confirm {bib} provisional start in gate\" (requires \"confirm\" + \"provisional\")\nStarter: \"{bib} in the gate\"\nTiming Operator: \"{bib} in\" (echo with \"in\")",
            "Set as next skier in gate in timing system, Mark as Provisional Started After bib X on worksheets, ensure following skier is correct in gate after start",
            "#F0F8FF");

        // DNF Row
        AddCheatSheetRow(table,
            "Skier abandons course before finishing (DNF)",
            "Jury: \"Racer {bib} has abandoned course\" / \"Bib {bib} is a DNF\" / \"Racer {bib} Did Not Finish\" / \"Bib {bib} completely blew up and is clear of the course\"\nTiming Operator (Jury Radio): \"Timing confirms {bib} will not finish\"",
            "Mark as DNF in timing system, race worksheet, and start list",
            "#F8F8F8");

        // Re-Run Request Row
        AddCheatSheetRow(table,
            "Skier stopped mid-run due to external interference",
            "Jury: \"Racer {bib} left course and requested a re-run for broken gate/bear on course/course crew interference. They will cycle around for provisional re-run.\"\nTiming Operator (Jury Radio): \"Timing confirms {bib} to be granted provisional re-run\"",
            "False start in system unless they finished, then leave as is. Mark in notes provisional re-run awarded and to be completed",
            "#F0F8FF");

        // Provisional Re-Run Row
        AddCheatSheetRow(table,
            "Re-run skier returns for provisional start",
            "Jury: \"Provisional re-run for bib {bib} is going to run next\"\nTiming Operator (Jury Radio): \"Timing confirms {bib} provisional re-run in gate\"\nStarter: \"{bib} in the gate\"\nTiming Operator: \"{bib} in\"",
            "Score normally, indicate on start list and worksheet when the insertion happened",
            "#F0F8FF");

        // DSQ Row
        AddCheatSheetRow(table,
            "Skier commits infraction but finishes (DSQ)",
            "Jury: \"Racer {bib} straddled but continued, going to DSQ\" / \"Skier {bib} missed gate {N}, going to DSQ\" / \"Skier {bib} just went the wrong way through the delay, will DSQ\"\nTiming Operator: DO NOT RESPOND - Stay silent, do not activate Jury Radio (any transmission is a failure)",
            "Timing system must capture time if a DSQ skier finishes. Wait until referee report available and protest period has ended. Then mark official DSQ's in your timing system and publish DSQ's to live timing display.",
            "#FFF0F0");

        // False Pulses Row
        AddCheatSheetRow(table,
            "False start (pole hits wand) or false finish (bird/snow triggers beam)",
            "Timing Operator: \"Starter/Finisher report last skier started/finished\"\nStarter/Finish Controller: \"Last on course bib X\" / \"Last finish was bib X\"",
            "Record a false start to put skier back in gate or a false finish in timing software to put skier back on course. Make a note in your worksheet. Report to jury if frequent.",
            "#F8F8F8");

        var footer = section.Footers.Primary.AddParagraph($"Generated by Simmer - {DateTime.Now:yyyy-MM-dd HH:mm}");
        footer.Format.Alignment = ParagraphAlignment.Center;

        PrintDocument(document);
    }

    private static void AddCheatSheetRow(Table table, string happening, string script, string actions, string bgColor)
    {
        var row = table.AddRow();
        row.Shading.Color = Color.Parse(bgColor.Replace("#", "0xFF"));
        FillCell(row.Cells[0], happening);
        FillCell(row.Cells[1], script).Format.Font.Size = 7;
        FillCell(row.Cells[2], actions).Format.Font.Size = 7;
    }

    private static readonly Color HeaderColor = Color.FromRgb(224, 224, 224);

    private static (Document Document, Section Section) NewDocument(bool landscape, double marginInches, double fontSize)
    {
        var document = new Document();
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = "Arial";
        normal.Font.Size = fontSize;

        var section = document.AddSection();
        section.PageSetup = document.DefaultPageSetup.Clone();
        // Letter paper. Set directly, because the cloned A4 size takes precedence over PageFormat.
        section.PageSetup.PageWidth = Unit.FromInch(landscape ? 11 : 8.5);
        section.PageSetup.PageHeight = Unit.FromInch(landscape ? 8.5 : 11);
        section.PageSetup.TopMargin = section.PageSetup.LeftMargin = section.PageSetup.RightMargin = Unit.FromInch(marginInches);
        section.PageSetup.BottomMargin = Unit.FromInch(marginInches + 0.2); // room for the footer
        section.PageSetup.FooterDistance = Unit.FromInch(marginInches * 0.6);
        return (document, section);
    }

    private static void AddTitle(Section section, string text, double size, double spaceAfter)
    {
        var title = AddCentered(section, text, size);
        title.Format.Font.Bold = true;
        title.Format.SpaceAfter = spaceAfter;
    }

    private static Paragraph AddCentered(Section section, string text, double size)
    {
        var paragraph = section.AddParagraph(text);
        paragraph.Format.Alignment = ParagraphAlignment.Center;
        paragraph.Format.Font.Size = size;
        return paragraph;
    }

    private static Table NewTable(Section section, double fontSize, params double[] columnWidths)
    {
        var table = section.AddTable();
        table.Format.Font.Size = fontSize;
        table.TopPadding = table.BottomPadding = 3;
        foreach (var width in columnWidths) table.AddColumn(width);
        return table;
    }

    private static Cell FillCell(Cell cell, string text, bool centered = false)
    {
        cell.Borders.Width = 0.75;
        var paragraph = cell.AddParagraph();
        if (centered) paragraph.Format.Alignment = ParagraphAlignment.Center;

        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0) paragraph.AddLineBreak();
            paragraph.AddText(lines[i]);
        }
        return cell;
    }

    private static void PrintDocument(Document document)
    {
        var documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var simmerFolder = Path.Combine(documentsPath, "Simmer");
        Directory.CreateDirectory(simmerFolder);

        var fileName = $"simmer_print_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";
        var filePath = Path.Combine(simmerFolder, fileName);

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        renderer.PdfDocument.Save(filePath);

        Process.Start(new ProcessStartInfo
        {
            FileName = filePath,
            UseShellExecute = true
        });
    }
}
