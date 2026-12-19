using System.Drawing.Printing;

namespace System.Windows.Forms;

/// <summary>
/// Runs a <see cref="PrintDocument" /> the way the WinForms print controller does: BeginPrint, then
/// QueryPageSettings and PrintPage for every page until PrintPage leaves <c>HasMorePages</c> false (or sets
/// <c>Cancel</c>), then EndPrint. Each page is drawn once, into a Cairo recording surface, in hundredths of an inch
/// (<see cref="Drawing.GraphicsUnit.Display" /> on a printer page); GTK, which needs the page count before it prints,
/// replays the recordings.
/// </summary>
internal sealed class PrintJob : IDisposable
{
    /// <summary>Points per hundredth of an inch: GTK prints in points, WinForms in hundredths of an inch.</summary>
    internal const double PointsPerUnit = 0.72;

    private readonly PrintDocument _document;

    private readonly List<Page> _pages = new();

    internal PrintJob(PrintDocument document) => _document = document;

    /// <summary>Gets the recorded pages.</summary>
    internal IReadOnlyList<Page> Pages => _pages;

    /// <summary>Gets a value indicating whether a handler cancelled the job.</summary>
    internal bool Cancelled { get; private set; }

    /// <summary>Raises BeginPrint, then records every page.</summary>
    internal void Record()
    {
        var begin = new PrintEventArgs();
        _document.OnBeginPrint(begin);
        if (begin.Cancel)
        {
            Cancelled = true;
            return;
        }

        bool hasMorePages;
        do
        {
            var query = new QueryPageSettingsEventArgs((PageSettings)_document.DefaultPageSettings.Clone());
            _document.OnQueryPageSettings(query);
            if (query.Cancel)
            {
                Cancelled = true;
                return;
            }

            var settings = query.PageSettings;
            var bounds = settings.Bounds;
            var margins = settings.Margins;
            var marginBounds = new Drawing.Rectangle(
                margins.Left,
                margins.Top,
                bounds.Width - (margins.Left + margins.Right),
                bounds.Height - (margins.Top + margins.Bottom));

            var page = new Page(settings, bounds);
            var graphics = page.CreateGraphics(_document.OriginAtMargins ? new Drawing.Point(margins.Left, margins.Top) : Drawing.Point.Empty);
            var args = new PrintPageEventArgs(graphics, marginBounds, bounds, settings);
            var recorded = false;
            try
            {
                _document.OnPrintPage(args);
                _pages.Add(page);
                recorded = true;
            }
            finally
            {
                graphics.Dispose();
                page.EndDrawing();
                if (!recorded)
                {
                    // A PrintPage handler that throws: nobody else owns the recording.
                    page.Dispose();
                }
            }

            if (args.Cancel)
            {
                Cancelled = true;
                return;
            }

            hasMorePages = args.HasMorePages;
        }
        while (hasMorePages);
    }

    /// <summary>Raises EndPrint.</summary>
    internal void End() => _document.OnEndPrint(new PrintEventArgs());

    public void Dispose()
    {
        foreach (var page in _pages)
        {
            page.Dispose();
        }

        _pages.Clear();
    }

    /// <summary>One recorded page.</summary>
    internal sealed class Page : IDisposable
    {
        internal Page(PageSettings settings, Drawing.Rectangle bounds)
        {
            Settings = settings;
            Bounds = bounds;
            Surface = new Cairo.RecordingSurface(Cairo.Content.ColorAlpha, new Cairo.Rectangle(0, 0, bounds.Width * PointsPerUnit, bounds.Height * PointsPerUnit));
        }

        /// <summary>Gets the page settings the page was printed with.</summary>
        internal PageSettings Settings { get; }

        /// <summary>Gets the page bounds, in hundredths of an inch.</summary>
        internal Drawing.Rectangle Bounds { get; }

        /// <summary>Gets the recording of the page, in points.</summary>
        internal Cairo.RecordingSurface Surface { get; }

        internal Drawing.Graphics CreateGraphics(Drawing.Point origin)
        {
            _context = new Cairo.Context(Surface);
            var context = _context;
            context.Scale(PointsPerUnit, PointsPerUnit);
            context.Translate(origin.X, origin.Y);
            var graphics = new Drawing.Graphics(context, new Gdk.Rectangle(0, 0, Bounds.Width, Bounds.Height));
            graphics.SetDisplayUnitsPerInch(100f);
            return graphics;
        }

        private Cairo.Context? _context;

        /// <summary>Releases the drawing context, which finishes the recording.</summary>
        internal void EndDrawing()
        {
            _context?.Dispose();
            _context = null;
        }

        public void Dispose()
        {
            EndDrawing();
            Surface.Dispose();
        }
    }
}
