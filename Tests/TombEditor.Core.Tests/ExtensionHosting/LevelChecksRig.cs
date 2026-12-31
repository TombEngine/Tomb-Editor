using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using TestSupport;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.LevelProblems;
using TombEditor.Lighting;
using TombEditor.Sessions;
using TombEditor.Tests.LevelProblems;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The level checks as extensions get them, over a level of two rooms. The test thread is the UI thread, and what stands for the command "Check level" runs the list.
/// </summary>
internal sealed class LevelChecksRig : IDisposable
{
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(30);

    private readonly QueuedSynchronizationContext _context = new();
    private readonly SynchronizationContext? _previousContext = SynchronizationContext.Current;
    private readonly LevelProblemsRig _rig;

    public LevelChecksRig(TimeSpan? patience = null, ILevelCheckSource? before = null)
    {
        SynchronizationContext.SetSynchronizationContext(_context);

        _rig = new LevelProblemsRig(services =>
        {
            services.RemoveAll<ILevelCheckSource>();

            if (before is not null)
                services.AddSingleton(before);

            services.AddSingleton<IUiDispatcher>(new SynchronizationContextDispatcher()).AddSingleton<ExtensionRuns>().AddSingleton<ExtensionLogs>().AddSingleton<AddedLevelChecks>().AddSingleton<LevelIds>();
            services.AddScoped<ILevelCheckSource>(provider => new ExtensionCheckSource(provider.GetRequiredService<LevelSession>(), provider.GetRequiredService<AddedLevelChecks>(),
                provider.GetRequiredService<LevelIds>(), provider.GetRequiredService<IUiDispatcher>(), provider.GetRequiredService<ExtensionRuns>(), provider.GetRequiredService<ExtensionLogs>())
            {
                Patience = patience ?? TimeSpan.FromMinutes(2),
                Grace = TimeSpan.FromMilliseconds(50)
            });
        });

        var notices = new ExtensionNotices(new SilentMessages());
        Info = new OpenLevelInfo(_rig.GetService<ILevelSessionHost>(), _rig.GetService<ICurrent<ILevelDocument>>(), new LevelReader(Ids), new SectorReader(Ids), new DrawnRoomReader(Ids),
            _rig.GetService<ICurrent<ILevelLighting>>(), Messenger, Ids, notices, _rig.GetService<IUiDispatcher>());
        Access = new LevelCheckAccess(_rig.GetService<AddedLevelChecks>(), new LevelProblemReader(Ids), _rig.GetService<ILevelSessionHost>(), _rig.GetService<ICurrent<ILevelProblemList>>(), Info, notices,
            Messenger, Runs, () => Commands, _rig.GetService<IUiDispatcher>());
        Commands = new CheckCommand(this);
        First = Access.For(ExtensionServiceAccess.Describe("First"));
        Second = Access.For(ExtensionServiceAccess.Describe("Second"));
    }

    public LevelCheckAccess Access { get; }

    public OpenLevelInfo Info { get; }

    /// <summary>Gets the checks as one extension has them, whose id is <c>test.first</c>.</summary>
    public ILevelChecks First { get; }

    /// <summary>Gets the checks as another one has them, whose id is <c>test.second</c>.</summary>
    public ILevelChecks Second { get; }

    public CheckCommand Commands { get; }

    public LevelIds Ids => _rig.GetService<LevelIds>();

    public ExtensionRuns Runs => _rig.GetService<ExtensionRuns>();

    public ExtensionLogs Logs => _rig.GetService<ExtensionLogs>();

    public IMessenger Messenger => _rig.Messenger;

    public ILevelProblemList Problems => _rig.Problems;

    public ILevelDocument Document => _rig.Document;

    public Room Room => _rig.Room;

    public Room Other => _rig.Other;

    /// <summary>Gets the ids of what was found, in the order of the list.</summary>
    public string Found => string.Join(' ', Problems.Findings!.Select(static finding => finding.Id));

    public void Open(Level level)
        => _rig.Open(level);

    /// <summary>Runs all checks to the end.</summary>
    public LevelCheckEnd Check()
        => WaitFor(Problems.CheckAsync());

    public void Pump()
        => _ = _context.RunPending(TimeSpan.Zero);

    public void PumpUntil(Func<bool> isReached)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();

        while (!isReached())
        {
            Assert.IsTrue(watch.Elapsed < s_patience, "It never comes.");
            _ = _context.RunPending(TimeSpan.FromMilliseconds(10));
        }
    }

    public T WaitFor<T>(Task<T> task)
    {
        PumpUntil(() => task.IsCompleted);

        return task.GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        Access.Dispose();
        Info.Dispose();
        _rig.Dispose();
        SynchronizationContext.SetSynchronizationContext(_previousContext);
    }

    // Answers as the command of the editor does, which its own tests cover.
    internal sealed class CheckCommand(LevelChecksRig rig) : IProgramCommands
    {
        public IReadOnlyList<ProgramCommand> GetAll()
            => [];

        public async Task<CommandOutcome> RunAsync(string id, IReadOnlyDictionary<string, object>? values = null, CancellationToken cancellationToken = default)
        {
            Assert.AreEqual("CheckLevel", id);

            return await rig.Problems.CheckAsync(cancellationToken) switch
            {
                LevelCheckEnd.Done => new CommandOutcome(CommandOutcomeKind.Done),
                LevelCheckEnd.Stopped => new CommandOutcome(CommandOutcomeKind.Cancelled),
                LevelCheckEnd end => new CommandOutcome(CommandOutcomeKind.Unavailable) { Reason = end.ToString() }
            };
        }
    }

    private sealed class SilentMessages : IExtensionMessages
    {
        public void Show(string text, MessageKind kind = MessageKind.Information)
        { }
    }
}
