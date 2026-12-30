using TombEditor.LevelProblems;
using TombLib.LevelData.Analysis.Checks;

namespace TestSupport;

// Checks that go on until the test ends them, whatever the list asks of them.
internal sealed class HeldChecks(params string[] ids) : ILevelCheckSource
{
    public IReadOnlyList<LevelCheckEntry> Checks { get; } = [.. ids.Select(static id => new LevelCheckEntry(id, "Name of " + id, "Looks for " + id))];

    /// <summary>Gets the checks that were started, in their order.</summary>
    public List<Call> Calls { get; } = [];

    public Call Last => Calls[^1];

    public Task<IReadOnlyList<LevelFinding>> RunAsync(LevelCheckEntry check, IProgress<string> progress, CancellationToken cancellationToken)
    {
        var call = new Call(check, progress, cancellationToken);
        Calls.Add(call);

        return call.Task;
    }

    /// <summary>One started check.</summary>
    internal sealed class Call(LevelCheckEntry check, IProgress<string> progress, CancellationToken cancellationToken)
    {
        private readonly TaskCompletionSource<IReadOnlyList<LevelFinding>> _end = new();

        public string Id => check.Id;

        public IProgress<string> Progress => progress;

        public CancellationToken Token => cancellationToken;

        public Task<IReadOnlyList<LevelFinding>> Task => _end.Task;

        /// <summary>Ends the check with one finding that has the text.</summary>
        public void Find(string text)
            => _end.SetResult([new LevelFinding(Id, LevelFindingSeverity.Warning, null, null, text, null)]);

        public void Throw(Exception exception)
            => _end.SetException(exception);
    }
}

// A clock that stands still until the test moves it.
internal sealed class HeldClock : TimeProvider
{
    public TimeSpan Now { get; set; }

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => Now.Ticks;
}
