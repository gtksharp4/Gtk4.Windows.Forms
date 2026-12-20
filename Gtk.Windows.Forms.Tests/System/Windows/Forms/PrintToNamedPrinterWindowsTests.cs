extern alias gtk;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using gtk::System.Drawing.Printing;

namespace GtkWinForms.Tests.System.Windows.Forms;

/// <summary>
/// Prints through GTK to a named Windows printer, "Microsoft Print to PDF". GTK honours PrinterSettings.PrinterName, but
/// that driver's port (PORTPROMPT:) always asks for the output file in its own "Save Print Output As" dialog and the
/// GTK Win32 backend has no output file for a physical printer, so the test answers that dialog like a user would.
/// </summary>
[Collection("NonParallelCollection")]
public class PrintToNamedPrinterWindowsTests
{
    private const string PrinterName = "Microsoft Print to PDF";

    [SkippableFact]
    public void Print_ToAPrinterByName_UsesThatPrinterNotTheDefaultOne()
    {
        Skip.IfNot(OperatingSystem.IsWindows(), "Windows only");
        Skip.IfNot(Environment.UserInteractive, "needs an interactive session for the driver's dialog");
        Skip.If(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI")) ||
                !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")), "the driver's dialog needs a desktop user; not run on CI");
        Skip.IfNot(PrinterIsInstalled(), $"{PrinterName} is not installed");
        Skip.If(DefaultPrinterIsThePdfPrinter(), $"{PrinterName} is the default printer, so the test could not tell that the name was used");
        Application.Init();
        var path = Path.Combine(Path.GetTempPath(), $"namedprinter_{Guid.NewGuid():N}.pdf");
        var document = new PrintDocument();
        document.PrinterSettings.PrinterName = PrinterName;
        document.PrintPage += (_, e) =>
        {
            e.Graphics.FillRectangle(gtk::System.Drawing.Brushes.Black, 100, 100, 200, 200);
            e.HasMorePages = false;
        };
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var answered = Task.Run(() => AnswerSaveDialog(path, stop.Token));
        // If the dialog was not answered in time, close it so that RunPrint returns and the test fails instead of hanging.
        using var watchdog = new global::System.Threading.Timer(_ => CloseDriverDialogs(), null, TimeSpan.FromSeconds(100), Timeout.InfiniteTimeSpan);
        try
        {
            using var dialog = new PrintDialog { Document = document, AllowPrintToFile = false };

            var printed = dialog.RunPrint(null, false);

            Assert.True(printed);
            Assert.True(File.Exists(path), "the PDF printer wrote no file: the printer name was not used");
            Assert.StartsWith("%PDF", Encoding.ASCII.GetString(File.ReadAllBytes(path), 0, 4));
            Assert.True(answered.Wait(5000));
        }
        finally
        {
            stop.Cancel();
            File.Delete(path);
        }
    }

    private static bool PrinterIsInstalled()
    {
        using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
            @"SYSTEM\CurrentControlSet\Control\Print\Printers\" + PrinterName);
        return key != null;
    }

    private static bool DefaultPrinterIsThePdfPrinter()
    {
        // "Device" is "name,winspool,port".
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Windows");
        var device = key?.GetValue("Device") as string;
        return device != null && device.StartsWith(PrinterName + ",", StringComparison.OrdinalIgnoreCase);
    }

    // The driver's file dialog is a common dialog (class #32770) of this process with a Save/OK button (id 1) and an
    // Edit child; its title is localized, so it is not used.
    private static IntPtr FindDriverDialog()
    {
        var pid = (uint)Environment.ProcessId;
        var dialog = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out var owner);
            if (owner == pid && IsWindowVisible(hwnd) && ClassName(hwnd) == "#32770" && GetDlgItem(hwnd, 1) != IntPtr.Zero)
            {
                dialog = hwnd;
                return false;
            }

            return true;
        }, IntPtr.Zero);
        return dialog;
    }

    private static void CloseDriverDialogs()
    {
        for (var dialog = FindDriverDialog(); dialog != IntPtr.Zero; dialog = FindDriverDialog())
        {
            SendMessage(dialog, WM_CLOSE, IntPtr.Zero, null);
            Thread.Sleep(200);
            if (IsWindowVisible(dialog))
            {
                break;
            }
        }
    }

    private static void AnswerSaveDialog(string path, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            var dialog = FindDriverDialog();
            if (dialog != IntPtr.Zero)
            {
                var edit = IntPtr.Zero;
                EnumChildWindows(dialog, (child, _) =>
                {
                    if (ClassName(child) == "Edit" && IsWindowVisible(child))
                    {
                        edit = child;
                        return false;
                    }

                    return true;
                }, IntPtr.Zero);
                var save = GetDlgItem(dialog, 1);
                if (edit != IntPtr.Zero && save != IntPtr.Zero)
                {
                    SendMessage(edit, WM_SETTEXT, IntPtr.Zero, path);
                    SendMessage(save, BM_CLICK, IntPtr.Zero, null);
                    return;
                }
            }

            Thread.Sleep(100);
        }
    }

    private const uint WM_CLOSE = 0x0010;
    private const uint WM_SETTEXT = 0x000C;
    private const uint BM_CLICK = 0x00F5;

    private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

    private static string WindowText(IntPtr hwnd)
    {
        var sb = new StringBuilder(256);
        GetWindowText(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private static string ClassName(IntPtr hwnd)
    {
        var sb = new StringBuilder(256);
        GetClassName(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr parent, EnumProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int count);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDlgItem(IntPtr hwnd, int id);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hwnd, uint message, IntPtr wParam, string? lParam);
}
