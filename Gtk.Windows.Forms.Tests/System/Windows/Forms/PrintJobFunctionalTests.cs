extern alias gtk;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using gtk::System.Drawing.Printing;
using Graphics = gtk::System.Drawing.Graphics;
using GraphicsUnit = gtk::System.Drawing.GraphicsUnit;
using Rectangle = global::System.Drawing.Rectangle;

namespace GtkWinForms.Tests.System.Windows.Forms;

/// <summary>
/// WinForms prints a document as BeginPrint, then QueryPageSettings and PrintPage for every page while PrintPage
/// sets HasMorePages, then EndPrint, with PageBounds and MarginBounds in hundredths of an inch and a Graphics whose
/// PageUnit is Display (also hundredths of an inch on a printer).
/// </summary>
[Collection("NonParallelCollection")]
public class PrintJobFunctionalTests
{
    private static PrintDocument Document(int pages, List<string> log, Action<PrintPageEventArgs, int>? onPage = null)
    {
        var document = new PrintDocument();
        var page = 0;
        document.BeginPrint += (_, _) => log.Add("Begin");
        document.QueryPageSettings += (_, _) => log.Add("Query");
        document.PrintPage += (_, e) =>
        {
            log.Add("Print");
            page++;
            onPage?.Invoke(e, page);
            e.HasMorePages = page < pages;
        };
        document.EndPrint += (_, _) => log.Add("End");
        return document;
    }

    private static PrintJob RecordAll(PrintDocument document)
    {
        var job = new PrintJob(document);
        job.Record();
        job.End();
        return job;
    }

    [Fact]
    public void EveryPageWithHasMorePages_RaisesQueryAndPrintInTurn()
    {
        var log = new List<string>();

        using var job = RecordAll(Document(3, log));

        Assert.Equal(3, job.Pages.Count);
        Assert.Equal(new[] { "Begin", "Query", "Print", "Query", "Print", "Query", "Print", "End" }, log);
    }

    [Fact]
    public void WithoutHasMorePages_PrintsOnePage()
    {
        var log = new List<string>();

        using var job = RecordAll(Document(1, log));

        Assert.Single(job.Pages);
        Assert.Equal(new[] { "Begin", "Query", "Print", "End" }, log);
    }

    [Fact]
    public void PageBoundsAndMarginBounds_AreInHundredthsOfAnInch()
    {
        var log = new List<string>();
        Rectangle pageBounds = default, marginBounds = default;
        var document = Document(1, log, (e, _) =>
        {
            pageBounds = e.PageBounds;
            marginBounds = e.MarginBounds;
        });

        using var job = RecordAll(document);

        Assert.Equal(new Rectangle(0, 0, 850, 1100), pageBounds);
        Assert.Equal(new Rectangle(100, 100, 650, 900), marginBounds);
    }

    [Fact]
    public void Graphics_UsesDisplayUnitsOfHundredthsOfAnInch()
    {
        var log = new List<string>();
        GraphicsUnit unit = GraphicsUnit.Pixel;
        float dpi = 0;
        var document = Document(1, log, (e, _) =>
        {
            unit = e.Graphics.PageUnit;
            dpi = e.Graphics.DpiX;
        });

        using var job = RecordAll(document);

        Assert.Equal(GraphicsUnit.Display, unit);
        Assert.Equal(100f, dpi);
    }

    [Fact]
    public void ARectangleOfOneInch_CoversSeventyTwoPoints()
    {
        var log = new List<string>();
        var document = Document(1, log, (e, _) => e.Graphics.FillRectangle(gtk::System.Drawing.Brushes.Black, 100, 200, 100, 100));

        using var job = RecordAll(document);

        var ink = job.Pages[0].Surface.InkExtents;
        Assert.Equal(72, ink.X, 0.5);
        Assert.Equal(144, ink.Y, 0.5);
        Assert.Equal(72, ink.Width, 0.5);
        Assert.Equal(72, ink.Height, 0.5);
    }

    [Fact]
    public void PointUnits_AreSeventyTwoPerInchOnAPrinterPage()
    {
        var log = new List<string>();
        var document = Document(1, log, (e, _) =>
        {
            e.Graphics.PageUnit = GraphicsUnit.Point;
            e.Graphics.FillRectangle(gtk::System.Drawing.Brushes.Black, 0, 0, 72, 72);
        });

        using var job = RecordAll(document);

        var ink = job.Pages[0].Surface.InkExtents;
        Assert.Equal(72, ink.Width, 0.5);
        Assert.Equal(72, ink.Height, 0.5);
    }

    [Fact]
    public void QueryPageSettings_CanChangeThePageSizeOfOnePage()
    {
        var log = new List<string>();
        var pageBounds = new List<Rectangle>();
        var document = Document(2, log, (e, _) => pageBounds.Add(e.PageBounds));
        var queried = 0;
        document.QueryPageSettings += (_, e) =>
        {
            queried++;
            e.PageSettings.Landscape = queried == 2;
        };

        using var job = RecordAll(document);

        Assert.Equal(new[] { new Rectangle(0, 0, 850, 1100), new Rectangle(0, 0, 1100, 850) }, pageBounds);
        Assert.True(job.Pages[1].Settings.Landscape);
    }

    [Fact]
    public void QueryPageSettingsCancel_StopsBeforeThePage()
    {
        var log = new List<string>();
        var document = Document(3, log);
        var queried = 0;
        document.QueryPageSettings += (_, e) => e.Cancel = ++queried == 2;

        using var job = RecordAll(document);

        Assert.True(job.Cancelled);
        Assert.Single(job.Pages);
        Assert.Equal(new[] { "Begin", "Query", "Print", "Query", "End" }, log);
    }

    [Fact]
    public void PrintPageThatThrows_PropagatesAndLeavesNoRecordedPage()
    {
        var log = new List<string>();
        var document = Document(3, log, (_, page) =>
        {
            if (page == 2)
            {
                throw new InvalidOperationException("boom");
            }
        });
        using var job = new PrintJob(document);

        Assert.Throws<InvalidOperationException>(() => job.Record());

        Assert.Single(job.Pages);
    }

    [Fact]
    public void PrintPageCancel_StopsAfterThePage()
    {
        var log = new List<string>();
        var document = Document(5, log, (e, page) => e.Cancel = page == 2);

        using var job = RecordAll(document);

        Assert.True(job.Cancelled);
        Assert.Equal(2, job.Pages.Count);
    }

    [Fact]
    public void OriginAtMargins_ShiftsTheDrawingOrigin()
    {
        var log = new List<string>();
        var document = Document(1, log, (e, _) => e.Graphics.FillRectangle(gtk::System.Drawing.Brushes.Black, 0, 0, 100, 100));
        document.OriginAtMargins = true;

        using var job = RecordAll(document);

        Assert.Equal(72, job.Pages[0].Surface.InkExtents.X, 0.5);
    }

    /// <summary>The PDF text with every Flate stream inflated: cairo keeps the page tree in a compressed object stream.</summary>
    private static string PdfText(byte[] pdf)
    {
        var latin1 = global::System.Text.Encoding.Latin1;
        var text = new global::System.Text.StringBuilder(latin1.GetString(pdf));
        foreach (Match stream in Regex.Matches(latin1.GetString(pdf), @"(?<!end)stream\r?\n"))
        {
            var start = stream.Index + stream.Length;
            var end = latin1.GetString(pdf).IndexOf("endstream", start, StringComparison.Ordinal);
            try
            {
                using var inflater = new global::System.IO.Compression.ZLibStream(new MemoryStream(pdf, start, end - start), global::System.IO.Compression.CompressionMode.Decompress);
                using var reader = new StreamReader(inflater, latin1);
                text.Append('\n').Append(reader.ReadToEnd());
            }
            catch (InvalidDataException)
            {
            }
        }

        return text.ToString();
    }

    [Fact]
    public void PrintToFile_UsesThePaperSizeAndOrientationOfEachPage()
    {
        var path = Path.Combine(Path.GetTempPath(), $"printjob_{Guid.NewGuid():N}.pdf");
        try
        {
            var document = Document(2, new List<string>());
            var queried = 0;
            document.QueryPageSettings += (_, e) => e.PageSettings.Landscape = ++queried == 2;
            document.PrinterSettings.PrintFileName = path;
            using var dialog = new PrintDialog { Document = document, AllowPrintToFile = true, PrintToFile = true };

            Assert.True(dialog.RunPrint(null, false));

            var pdf = PdfText(File.ReadAllBytes(path));
            Assert.Contains("/MediaBox [ 0 0 612 792 ]", pdf);
            Assert.Contains("/MediaBox [ 0 0 792 612 ]", pdf);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void PrintToFile_WritesEveryPageOfTheDocument()
    {
        var path = Path.Combine(Path.GetTempPath(), $"printjob_{Guid.NewGuid():N}.pdf");
        try
        {
            var log = new List<string>();
            var document = Document(3, log, (e, _) => e.Graphics.FillRectangle(gtk::System.Drawing.Brushes.Black, 100, 100, 100, 100));
            document.PrinterSettings.PrintFileName = path;
            using var dialog = new PrintDialog { Document = document, AllowPrintToFile = true, PrintToFile = true };

            var printed = dialog.RunPrint(null, false);

            Assert.True(printed);
            Assert.Equal(new[] { "Begin", "Query", "Print", "Query", "Print", "Query", "Print", "End" }, log);
            var pdf = PdfText(File.ReadAllBytes(path));
            Assert.Equal(3, Regex.Matches(pdf, @"/Type\s*/Page(?![s\w])").Count);
            Assert.Contains("/MediaBox [ 0 0 612 792 ]", pdf);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Print_OfADocumentWhoseSettingsPrintToFile_WritesThePdf()
    {
        var path = Path.Combine(Path.GetTempPath(), $"printjob_{Guid.NewGuid():N}.pdf");
        try
        {
            var document = Document(2, new List<string>(), (e, _) => e.Graphics.FillRectangle(gtk::System.Drawing.Brushes.Black, 100, 100, 100, 100));
            document.PrinterSettings.PrintToFile = true;
            document.PrinterSettings.PrintFileName = path;

            global::System.Drawing.Printing.PrintDocumentExtension.Print(document);

            var pdf = PdfText(File.ReadAllBytes(path));
            Assert.Equal(2, Regex.Matches(pdf, @"/Type\s*/Page(?![s\w])").Count);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
