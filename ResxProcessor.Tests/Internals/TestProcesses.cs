using System.Diagnostics;

namespace ResxProcessor.Tests.Internals;

internal class TestProcesses : Processes
{
    private int _callCount = 0;
    private readonly int _timesToReturnProcess;

    public TestProcesses(int timesToReturnProcess)
    {
        _timesToReturnProcess = timesToReturnProcess;
    }

    public int CallCount => _callCount;

    public bool SharedHost { get; init; }

    protected override bool RunsUnderSharedHost() => SharedHost;

    public override Process? IsProcessRunning(string processName)
    {
        _callCount++;

        if (_callCount <= _timesToReturnProcess)
        {
            return Process.GetCurrentProcess(); // safe dummy
        }

        return null;
    }

    protected override void WaitProcessExit(Process process)
    {

    }

}