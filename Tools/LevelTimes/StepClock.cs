using System.Diagnostics;
using TombLib.Utils;

namespace LevelTimes;

/// <summary>What one step used: time on the clock, time of all processors, and memory that was given out.</summary>
internal readonly record struct StepCost(double Seconds, double ProcessorSeconds, long AllocatedBytes)
{
    public static StepCost operator +(StepCost left, StepCost right)
        => new(left.Seconds + right.Seconds, left.ProcessorSeconds + right.ProcessorSeconds, left.AllocatedBytes + right.AllocatedBytes);
}

/// <summary>
/// Times the steps of an opening or a build. A step starts with the message that the loader or the compiler reports at its start, and lasts until the message that starts another step.
/// </summary>
internal sealed class StepClock : IProgressReporter
{
    private readonly IReadOnlyDictionary<string, string> _stepsByMessage;
    private readonly Dictionary<string, StepCost> _costs = new(StringComparer.Ordinal);
    private readonly List<string> _order = [];
    private readonly List<string> _messages = [];
    private readonly Process _process = Process.GetCurrentProcess();
    private readonly object _lock = new();
    private string _step;
    private long _startTime;
    private TimeSpan _startProcessorTime;
    private long _startAllocated;

    /// <summary>Starts the clock.</summary>
    /// <param name="stepsByMessage">The name of the step that each message starts. Any other message belongs to the running step.</param>
    /// <param name="firstStep">The name of the step that runs until the first of the messages.</param>
    public StepClock(IReadOnlyDictionary<string, string> stepsByMessage, string firstStep)
    {
        _stepsByMessage = stepsByMessage;
        _step = firstStep;
        Mark();
    }

    /// <summary>Gets the messages and the warnings in their order. A warning starts with <c>WARNING: </c>.</summary>
    public IReadOnlyList<string> Messages => _messages;

    /// <summary>Ends the last step and returns what each step used, in the order in which the steps started first.</summary>
    public IReadOnlyList<(string Step, StepCost Cost)> Stop()
    {
        lock (_lock)
        {
            Close();
            return [.. _order.Select(step => (step, _costs[step]))];
        }
    }

    public void ReportWarn(string message)
    {
        lock (_lock)
            _messages.Add("WARNING: " + message);
    }

    public void ReportInfo(string message) => Report(message);

    public void ReportProgress(float progress, string message) => Report(message);

    public void RaiseDialog(IDialogDescription description)
        => ReportWarn("The program asks: " + description.GetType().Name);

    private void Report(string message)
    {
        lock (_lock)
        {
            _messages.Add(message);

            if (!_stepsByMessage.TryGetValue(message.Trim(), out string? step) || step == _step)
                return;

            Close();
            _step = step;
        }
    }

    private void Close()
    {
        _process.Refresh();

        var cost = new StepCost(Stopwatch.GetElapsedTime(_startTime).TotalSeconds, (_process.TotalProcessorTime - _startProcessorTime).TotalSeconds,
            GC.GetTotalAllocatedBytes() - _startAllocated);

        if (!_costs.TryAdd(_step, cost))
            _costs[_step] += cost;
        else
            _order.Add(_step);

        Mark();
    }

    private void Mark()
    {
        _process.Refresh();
        _startProcessorTime = _process.TotalProcessorTime;
        _startAllocated = GC.GetTotalAllocatedBytes();
        _startTime = Stopwatch.GetTimestamp();
    }
}
