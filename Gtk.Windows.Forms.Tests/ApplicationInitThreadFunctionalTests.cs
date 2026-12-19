using System.Diagnostics;

namespace GtkWinForms.Tests;

/// <summary>
/// The one-time GTK initialization must work when the first call comes from a thread that cannot host it. On
/// Windows <c>gtk_init</c> calls <c>OleInitialize</c>, which aborts the process ("OleInitialize failed") on a
/// thread-pool or other MTA thread. <c>Application.Init</c> (and the <c>Application</c> static constructor that
/// calls it) marshals the initialization to its own pumping STA thread instead. The check needs a process in
/// which nothing initialized GTK earlier, so the probe runs in a child process with the test framework's own
/// pre-initialization switched off.
/// </summary>
public class ApplicationInitThreadFunctionalTests
{
    private const string ChildVariable = "GTK_WINFORMS_INIT_PROBE";
    private const string ProbeName = nameof(Probe_InitializesGtkFromAThreadPoolThread);

    [Fact]
    public void FirstInitOnAThreadPoolThread_DoesNotKillTheProcess()
    {
        var assembly = typeof(ApplicationInitThreadFunctionalTests).Assembly.Location;
        var start = new ProcessStartInfo("dotnet")
        {
            ArgumentList = { assembly, "--filter", ProbeName },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.Environment[ChildVariable] = "1";
        start.Environment["GTK_TESTS_SKIP_PREINIT"] = "1";
        // This process already registered the default application id; the child must not wait for it.
        start.Environment["GTK_WINFORMS_APPLICATION_ID"] = "Gtk.Windows.Forms.InitProbe";

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        var finished = process.WaitForExit(120_000);
        if (!finished)
        {
            // A host that cannot initialize GTK on this thread hangs instead of exiting.
            process.Kill(entireProcessTree: true);
        }

        Assert.True(finished, "the probe process did not finish");

        var log = output.Result + error.Result;
        Assert.True(process.ExitCode == 0, $"probe exit code {process.ExitCode}:{Environment.NewLine}{log}");
        Assert.Contains("Running 1 of", log);
    }

    /// <summary>Runs only inside the child process started by the test above.</summary>
    [Fact]
    public void Probe_InitializesGtkFromAThreadPoolThread()
    {
        if (Environment.GetEnvironmentVariable(ChildVariable) != "1")
        {
            return;
        }

        var result = Task.Run(() =>
        {
            try
            {
                var app = global::System.Windows.Forms.Application.Init();
                var again = global::System.Windows.Forms.Application.Init();
                return (app != null, ReferenceEquals(app, again), Gdk.Display.Default != null);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("PROBE FAILURE: " + ex);
                throw;
            }
        }).GetAwaiter().GetResult();

        Assert.True(result.Item1, "Application.Init returned no application");
        Assert.True(result.Item2, "a second Init must return the same application");
        Assert.True(result.Item3, "GTK has no default display after Init");
    }
}
