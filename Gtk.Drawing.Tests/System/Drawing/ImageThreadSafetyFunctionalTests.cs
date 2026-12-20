extern alias gtk;
using System.Diagnostics;
using Bitmap = gtk::System.Drawing.Bitmap;

namespace System.Drawing;

/// <summary>
/// The first <see cref="Bitmap"/> of a process used to initialize GTK on whatever thread created it, and on
/// Windows <c>gtk_init</c> aborts the process ("OleInitialize failed") on any thread that is not an STA. Image
/// creation needs no GTK display, so it must work from any thread. The check needs a process whose first image
/// is created off an STA thread, so the test runs the probe in a child process.
/// </summary>
public class ImageThreadSafetyFunctionalTests
{
    private const string ChildVariable = "GTK_DRAWING_FIRST_IMAGE_PROBE";
    private const string ProbeName = nameof(Probe_CreatesTheFirstImageOnAThreadPoolThread);

    [Fact]
    public void FirstImageOnAThreadPoolThread_DoesNotKillTheProcess()
    {
        var assembly = typeof(ImageThreadSafetyFunctionalTests).Assembly.Location;
        var start = new ProcessStartInfo("dotnet")
        {
            ArgumentList = { assembly, "--filter", ProbeName },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.Environment[ChildVariable] = "1";

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(120_000), "the probe process did not finish");

        var log = output.Result + error.Result;
        Assert.True(process.ExitCode == 0, $"probe exit code {process.ExitCode}:{Environment.NewLine}{log}");
        Assert.Contains("Running 1 of", log);
    }

    /// <summary>Runs only inside the child process started by the test above.</summary>
    [Fact]
    public void Probe_CreatesTheFirstImageOnAThreadPoolThread()
    {
        if (Environment.GetEnvironmentVariable(ChildVariable) != "1")
        {
            return;
        }

        var size = Task.Run(() =>
        {
            using var bitmap = new Bitmap(4, 3);
            return bitmap.Width * 10 + bitmap.Height;
        }).GetAwaiter().GetResult();

        Assert.Equal(43, size);
    }
}
