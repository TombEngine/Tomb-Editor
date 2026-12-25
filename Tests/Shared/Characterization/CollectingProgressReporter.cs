using TombLib.Utils;

namespace TestSupport;

/// <summary>A progress reporter that keeps what a compiler or a conversion reports, so a test can check it.</summary>
internal sealed class CollectingProgressReporter : IProgressReporter
{
    /// <summary>Gets the warnings in the order they were reported.</summary>
    public List<string> Warnings { get; } = [];

    /// <summary>Gets the messages and the warnings together, in the order they were reported. A warning starts with <c>WARNING: </c>.</summary>
    public List<string> Log { get; } = [];

    public void ReportWarn(string message)
    {
        Warnings.Add(message);
        Log.Add("WARNING: " + message);
    }

    public void ReportInfo(string message)
        => Log.Add(message);

    public void ReportProgress(float progress, string message) { }

    public void RaiseDialog(IDialogDescription description) { }
}
