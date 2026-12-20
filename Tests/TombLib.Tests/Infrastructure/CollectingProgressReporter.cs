using TombLib.Utils;

namespace TombLib.Tests.Infrastructure;

/// <summary>A progress reporter that keeps the warnings a level compiler reports, so a test can check them.</summary>
internal sealed class CollectingProgressReporter : IProgressReporter
{
    /// <summary>Gets the warnings in the order they were reported.</summary>
    public List<string> Warnings { get; } = [];

    public void ReportWarn(string message)
        => Warnings.Add(message);

    public void ReportInfo(string message) { }

    public void ReportProgress(float progress, string message) { }

    public void RaiseDialog(IDialogDescription description) { }
}
