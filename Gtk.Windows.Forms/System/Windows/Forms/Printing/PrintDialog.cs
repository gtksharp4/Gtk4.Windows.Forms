using System.ComponentModel;
using System.Drawing.Printing;
using Gtk;
using Gtk.Windows.Forms.Controls.ControlBase;

namespace System.Windows.Forms;

/// <summary>
/// Lets users select a printer and choose which sections of the document to print from a Windows Forms application.
/// </summary>
[DefaultProperty(nameof(Document))]
public sealed class PrintDialog : CommonDialog
{
    private PrintDocument? _printDocument;

    private PrinterSettings? _printerSettings;

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="T:System.Windows.Forms.PrintDialog" /> class.
    /// </summary>
    public PrintDialog() => Reset();

    /// <summary>
    /// Gets or sets a value indicating whether allow current page.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if allow current page; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    [DefaultValue(false)]
    public bool AllowCurrentPage
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets a value indicating whether allow print to file.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if allow print to file; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    [DefaultValue(true)]
    public bool AllowPrintToFile
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets a value indicating whether allow selection.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if allow selection; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    [DefaultValue(false)]
    public bool AllowSelection
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets a value indicating whether allow some pages.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if allow some pages; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    [DefaultValue(false)]
    public bool AllowSomePages
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets the document.
    /// </summary>
    /// <value>
    /// The document.
    /// </value>
    [DefaultValue(null)]
    public PrintDocument? Document
    {
        get => _printDocument;
        set
        {
            _printDocument = value;
            _printerSettings = _printDocument is null ? new PrinterSettings() : _printDocument.PrinterSettings;
        }
    }

    /// <summary>
    /// Gets or sets the printer settings.
    /// </summary>
    /// <value>
    /// The printer settings.
    /// </value>
    [DefaultValue(null)]
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public PrinterSettings PrinterSettings
    {
        get => _printerSettings ??= new PrinterSettings();
        set
        {
            if (value != PrinterSettings)
            {
                _printerSettings = value;
                _printDocument = null;
            }
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether print to file.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if print to file; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    [DefaultValue(false)]
    public bool PrintToFile
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets a value indicating whether show help.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if show help; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    [DefaultValue(false)]
    public bool ShowHelp
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets a value indicating whether show network.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if show network; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    [DefaultValue(true)]
    public bool ShowNetwork
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets a value indicating if we use ex dialog.
    /// </summary>
    /// <value>
    /// <c>
    /// true
    /// </c> if we use ex dialog; otherwise,
    /// <c>
    /// false
    /// </c>.
    /// </value>
    [DefaultValue(false)]
    public bool UseEXDialog
    {
        get;
        set;
    }

    /// <summary>
    /// Resets this instance.
    /// </summary>
    public override void Reset()
    {
        AllowCurrentPage = false;
        AllowSomePages = false;
        AllowPrintToFile = true;
        AllowSelection = false;
        _printDocument = null;
        PrintToFile = false;
        _printerSettings = null;
        ShowHelp = false;
        ShowNetwork = true;
    }

    internal static Gtk.PrintSettings CreateGtkPrintSettings(PrinterSettings printerSettings)
    {
        var settings = new Gtk.PrintSettings();
        // GTK prints to the printer named by the "printer" key (the default printer when it is not set).
        if (!string.IsNullOrWhiteSpace(printerSettings.PrinterName))
        {
            settings.Printer = printerSettings.PrinterName;
        }

        return settings;
    }

    /// <summary>
    /// Runs the print.
    /// </summary>
    /// <param name="owner">
    /// The owner.
    /// </param>
    /// <param name="showDialog">
    /// if set to
    /// <c>
    /// true
    /// </c>show dialog.
    /// </param>
    /// <returns>
    /// <c>
    /// true
    /// </c> if XXXX,
    /// <c>
    /// false
    /// </c> otherwise.
    /// </returns>
    public bool RunPrint(IWin32Window? owner, bool showDialog)
    {
        try
        {
            using var job = Document is null ? null : new PrintJob(Document);
            Exception? failure = null;
            var printOperation = new Gtk.PrintOperation
            {
                DefaultPageSetup = Document?.PageSetup,
                Unit = Unit.Points,
                ShowProgress = true,
                UseFullPage = true,
                PrintSettings = CreateGtkPrintSettings(PrinterSettings)
            };

            // GTK needs the page count before it prints, so BeginPrint records every page (QueryPageSettings and PrintPage
            // run once per page until HasMorePages is false) and draw-page replays the recordings.
            printOperation.BeginPrint += (_, _) =>
            {
                try
                {
                    if (job is null)
                    {
                        printOperation.NPages = 1;
                        return;
                    }

                    job.Record();
                    if (job.Pages.Count == 0)
                    {
                        printOperation.NPages = 1;
                        printOperation.Cancel();
                        return;
                    }

                    printOperation.NPages = job.Pages.Count;
                }
                catch (Exception ex)
                {
                    // An exception must not escape into the GLib callback.
                    failure = ex;
                    printOperation.NPages = 1;
                    printOperation.Cancel();
                }
            };
            printOperation.RequestPageSetup += (_, args) =>
            {
                if (job is null || args.PageNr >= job.Pages.Count)
                {
                    return;
                }

                var settings = job.Pages[args.PageNr].Settings;
                var paper = settings.PaperSize;
                args.Setup.PaperSize = new Gtk.PaperSize($"custom_{paper.Width}x{paper.Height}", paper.PaperName ?? "Custom", paper.Width / 100d, paper.Height / 100d, Unit.Inch);
                args.Setup.Orientation = settings.Landscape ? PageOrientation.Landscape : PageOrientation.Portrait;
            };
            printOperation.DrawPage += (_, args) =>
            {
                if (job is null || args.PageNr >= job.Pages.Count)
                {
                    return;
                }

                using var cr = args.Context.CairoContext;
                cr.SetSourceSurface(job.Pages[args.PageNr].Surface, 0, 0);
                cr.Paint();
            };
            printOperation.EndPrint += (_, _) => job?.End();
            printOperation.Preview += PrintOperation_Preview;
            var window = Gtk.Window.ListToplevels().LastOrDefault(o => o is FormBase && o.IsActive);
            Gtk.PrintOperationResult result;
            if (PrintToFile && AllowPrintToFile)
            {
                var exportFileName = _printerSettings?.PrintFileName;
                if (string.IsNullOrWhiteSpace(exportFileName))
                    exportFileName = $"print_{DateTime.Now.ToString("yyyyMMddHHmmss")}.pdf";
                else if (System.IO.Path.GetExtension(exportFileName).ToLower() != ".pdf")
                    exportFileName += ".pdf";

                printOperation.ExportFilename = exportFileName;
                result = printOperation.Run(PrintOperationAction.Export, owner == null ? window : ((Form)owner).self);
            }
            else
            {
                // showDialog was ignored and the print dialog was always shown, so unattended printing
                // blocked on a UI prompt. WinForms PrintDocument.Print() prints silently.
                var action = showDialog ? PrintOperationAction.PrintDialog : PrintOperationAction.Print;
                result = printOperation.Run(action, owner == null ? window : ((Form)owner).self);
            }

            if (failure != null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            }

            return result != Gtk.PrintOperationResult.Cancel && result != Gtk.PrintOperationResult.Error;
        }
        catch (Exception ex)
        {
            var messageDialog = new MessageDialog(owner == null ? null : ((Form)owner).self, DialogFlags.DestroyWithParent, MessageType.Error, ButtonsType.Ok, "");
            if (ex.Message.ToLower().Contains("doc"))
                messageDialog.Text = System.Properties.Resources.Gtk_PrintDialog_RunPrint_File_is_in_use_and_cannot_be_overwritten;
            else
                messageDialog.Text = ex.Message;
            messageDialog.Response += MessageDialog_Response;
            messageDialog.Show();
            return false;
        }
    }

    /// <summary>
    /// Runs the dialog.
    /// </summary>
    /// <param name="owner">
    /// The owner.
    /// </param>
    /// <returns>
    /// <c>
    /// true
    /// </c> if XXXX,
    /// <c>
    /// false
    /// </c> otherwise.
    /// </returns>
    protected override bool RunDialog(IWin32Window? owner)
    {
        return RunPrint(owner, true);
    }

    private void MessageDialog_Response(object o, ResponseArgs args)
    {
        var messageDialog = (Gtk.MessageDialog)o;
        messageDialog.Destroy();
    }

    private void PrintOperation_Preview(object o, PreviewArgs args)
    {
        args.Preview.RenderPage(0);
    }
}
