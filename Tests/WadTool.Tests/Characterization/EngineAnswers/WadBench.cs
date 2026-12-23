using Nickelony.Toolkit.Commands;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.IO;
using System.Text.Json;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Wad;
using WadTool.Operations;

namespace WadTool.Tests.Characterization.EngineAnswers;

/// <summary>
/// WadTool without its window, for the questions of the engine table: a wad of each engine as the destination, the commands as an agent runs them, and the editors over a session of the wad.
/// </summary>
internal sealed class WadBench : IDisposable
{
    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web);

    private readonly LicenseContext _previousLicense = LicenseManager.CurrentContext;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "wadtool-engine-answers-" + Guid.NewGuid().ToString("N"));

    public WadBench()
    {
        Directory.CreateDirectory(_folder);

        string reference = Path.Combine(_folder, "reference.wad2");
        Wad2 wad = WadFixture.Create();

        wad.Add(WadMoveableId.Lara, wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)]);
        Wad2Writer.SaveToFile(wad, reference);

        Host = new WadToolTestHost(referenceWad: new TombEngineReferenceWad(reference));

        // The panels of the editors make no graphics device at design time.
        LicenseManager.CurrentContext = new DesigntimeLicenseContext();
    }

    /// <summary>Gets the program.</summary>
    public WadToolTestHost Host { get; }

    /// <summary>Gets the destination wad.</summary>
    public Wad2 Wad => Host.Wads.Destination;

    /// <summary>Makes the wad of an engine.</summary>
    /// <param name="engine">The engine.</param>
    /// <param name="change">Changes the wad before it is opened.</param>
    /// <returns>The wad.</returns>
    public static Wad2 NewWad(TRVersion.Game engine, Action<Wad2>? change = null)
    {
        Wad2 wad = WadFixture.Create();

        wad.GameVersion = engine;
        change?.Invoke(wad);

        return wad;
    }

    /// <summary>Opens a wad of an engine as the destination.</summary>
    /// <param name="engine">The engine.</param>
    /// <param name="change">Changes the wad before it is opened.</param>
    /// <returns>The bench.</returns>
    public WadBench Open(TRVersion.Game engine, Action<Wad2>? change = null)
    {
        Host.Wads.Destination = NewWad(engine, change);
        Host.Wads.MarkSaved();

        return this;
    }

    /// <summary>Runs a command as an agent does.</summary>
    /// <param name="id">The command.</param>
    /// <param name="arguments">The arguments.</param>
    /// <returns>Whether the command ran, was refused, or did not take its arguments, with its message.</returns>
    public EngineAnswer Command(string id, object arguments)
        => Answer(Run(id, arguments));

    /// <summary>Runs a command as an agent does and reads its result.</summary>
    /// <param name="id">The command.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="read">Reads the answer from the result.</param>
    /// <returns>The answer, or that the command was refused.</returns>
    public object? Result(string id, object arguments, Func<JsonElement, object?> read)
    {
        CommandRunResult run = Run(id, arguments);

        return run.Outcome == CommandRunOutcome.Completed ? read(JsonSerializer.SerializeToElement(run.Value, s_json)) : Answer(run);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        LicenseManager.CurrentContext = _previousLicense;
        Host.Dispose();
        Directory.Delete(_folder, true);
    }

    private CommandRunResult Run(string id, object arguments)
        => Host.Host.RunAsync(CommandRunRequest.Create(id, arguments)).GetAwaiter().GetResult();

    private static EngineAnswer Answer(CommandRunResult run)
        => run.Outcome switch
        {
            CommandRunOutcome.Completed => new EngineAnswer("accepted"),
            CommandRunOutcome.Unavailable => new EngineAnswer("refused", run.Message),
            CommandRunOutcome.InvalidArguments => new EngineAnswer("arguments", run.Message),
            _ => new EngineAnswer(run.Outcome.ToString(), run.Message ?? run.Exception?.Message)
        };
}
