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
    private const string HoldVariable = "GTK_WINFORMS_INIT_PROBE_HOLD_MS";
    private const string OnCallerVariable = "GTK_WINFORMS_INIT_PROBE_ON_CALLER";
    private const string ProbeName = nameof(Probe_InitializesGtkFromAThreadPoolThread);

    /// <summary>
    /// Skipped on macOS: AppKit allows the UI only on the process main thread and aborts the process
    /// (NSInternalInconsistencyException) when GTK starts on any other thread. The layer cannot move the start-up
    /// there before GTK exists, so on macOS the first <c>Application.Init</c> must come from the main thread.
    /// </summary>
    private sealed class NotOnMacOSFactAttribute : FactAttribute
    {
        public NotOnMacOSFactAttribute()
        {
            if (OperatingSystem.IsMacOS())
            {
                Skip = "macOS allows GTK only on the process main thread; GTK cannot start on a thread-pool thread there.";
            }
        }
    }

    [NotOnMacOSFact]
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

    [Fact]
    public void TwoProcessesOfTheSameApplication_CanStartConcurrently()
    {
        // No id override: both children and this process get the id the layer derives for themselves. Each child
        // holds its registration for a while, so the two overlap with each other and with this process.
        _ = global::System.Windows.Forms.Application.Init();
        var assembly = typeof(ApplicationInitThreadFunctionalTests).Assembly.Location;
        var children = Enumerable.Range(0, 2).Select(_ =>
        {
            var start = new ProcessStartInfo("dotnet")
            {
                ArgumentList = { assembly, "--filter", ProbeName },
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            start.Environment[ChildVariable] = "1";
            start.Environment[HoldVariable] = "6000";
            start.Environment["GTK_TESTS_SKIP_PREINIT"] = "1";
            if (OperatingSystem.IsMacOS())
            {
                // The registration is what this test checks; on macOS GTK can start only on the main thread.
                start.Environment[OnCallerVariable] = "1";
            }
            return Process.Start(start)!;
        }).ToList();
        try
        {
            var outputs = children.Select(c => c.StandardOutput.ReadToEndAsync()).ToList();
            var errors = children.Select(c => c.StandardError.ReadToEndAsync()).ToList();
            var finished = children.All(c => c.WaitForExit(120_000));
            if (!finished)
            {
                foreach (var child in children.Where(c => !c.HasExited))
                {
                    child.Kill(entireProcessTree: true);
                }
            }

            Assert.True(finished, "a probe process did not finish (blocked in Application.Register?)");
            for (var i = 0; i < children.Count; i++)
            {
                var log = outputs[i].Result + errors[i].Result;
                Assert.True(children[i].ExitCode == 0, $"probe {i} exit code {children[i].ExitCode}:{Environment.NewLine}{log}");
                Assert.Contains("Running 1 of", log);
            }
        }
        finally
        {
            foreach (var child in children)
            {
                child.Dispose();
            }
        }
    }

    [Fact]
    public void DefaultApplicationId_IsAValidGApplicationIdOfTheEntryAssembly()
    {
        var id = global::System.Windows.Forms.Application.DefaultApplicationId();

        Assert.True(GLib.Application.IdIsValid(id), id);
        Assert.NotEqual("Gtk.Windows.Forms", id);
    }

    /// <summary>Runs only inside the child process started by the tests above.</summary>
    [Fact]
    public void Probe_InitializesGtkFromAThreadPoolThread()
    {
        if (Environment.GetEnvironmentVariable(ChildVariable) != "1")
        {
            return;
        }

        Func<(bool, bool, bool)> init = () =>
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
        };
        // On the calling (main) thread only when a test asks for it; otherwise on a thread-pool thread.
        var result = Environment.GetEnvironmentVariable(OnCallerVariable) == "1"
            ? init()
            : Task.Run(init).GetAwaiter().GetResult();

        Assert.True(result.Item1, "Application.Init returned no application");
        Assert.True(result.Item2, "a second Init must return the same application");
        Assert.True(result.Item3, "GTK has no default display after Init");

        if (int.TryParse(Environment.GetEnvironmentVariable(HoldVariable), out var holdMs))
        {
            Thread.Sleep(holdMs);
        }
    }
}
