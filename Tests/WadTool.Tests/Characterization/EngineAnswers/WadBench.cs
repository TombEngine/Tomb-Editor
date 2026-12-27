using System.ComponentModel;
using System.ComponentModel.Design;
using System.IO;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;
using WadTool.Operations;

namespace WadTool.Tests.Characterization.EngineAnswers;

/// <summary>
/// WadTool without its window, for the questions of the engine table: a wad of each engine as the destination, and the editors over a session of the wad.
/// </summary>
internal sealed class WadBench : IDisposable
{
    private readonly LicenseContext _previousLicense = LicenseManager.CurrentContext;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "wadtool-engine-answers-" + Guid.NewGuid().ToString("N"));

    public WadBench()
    {
        Directory.CreateDirectory(_folder);

        ReferenceWadPath = Path.Combine(_folder, "reference.wad2");

        Wad2 wad = WadFixture.Create();

        wad.Add(WadMoveableId.Lara, wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)]);
        Wad2Writer.SaveToFile(wad, ReferenceWadPath);

        Host = new WadToolTestHost(referenceWad: new TombEngineReferenceWad(ReferenceWadPath));

        // The panels of the editors make no graphics device at design time.
        LicenseManager.CurrentContext = new DesigntimeLicenseContext();
    }

    /// <summary>Gets the program.</summary>
    public WadToolTestHost Host { get; }

    /// <summary>Gets the file of the reference wad, which has the moveable of the fixture in the slot of Lara too.</summary>
    public string ReferenceWadPath { get; }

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

    /// <inheritdoc/>
    public void Dispose()
    {
        LicenseManager.CurrentContext = _previousLicense;
        Host.Dispose();
        Directory.Delete(_folder, true);
    }
}
