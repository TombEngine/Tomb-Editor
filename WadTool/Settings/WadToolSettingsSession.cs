#nullable enable

using System;
using System.Collections.Generic;
using TombLib.Utils;

namespace WadTool.Settings;

/// <summary>
/// Joins the settings store to the mutable <see cref="WadTool.Configuration"/> that the windows, the renderers and the dialog of the options read and write in place.
/// </summary>
/// <remarks>
/// <para>
/// The session fills the configuration from the store when it starts. <see cref="Save"/> then finds what the configuration changed since the last sync, puts only that onto
/// the document of the store (<see cref="WadToolSettingsChanges"/>), and copies what the store holds back into the configuration, so a value that another instance wrote
/// and that this instance did not change is neither lost nor undone.
/// </para>
/// <para>The class is for the thread of the user interface: it is not safe to call it from several threads at once.</para>
/// </remarks>
public sealed class WadToolSettingsSession
{
    private readonly TimeProvider _time;
    private WadToolSettings _baseline;

    /// <summary>Initializes a new instance of the <see cref="WadToolSettingsSession"/> class over a store, with a configuration that it fills from the store.</summary>
    /// <param name="store">The store of the settings.</param>
    /// <param name="timeProvider">The clock that stamps the recent files, or <see langword="null"/> for the system clock.</param>
    public WadToolSettingsSession(IWadToolSettingsStore store, TimeProvider? timeProvider = null)
        : this(store, new Configuration(), fillConfiguration: true, timeProvider)
    { }

    private WadToolSettingsSession(IWadToolSettingsStore store, Configuration configuration, bool fillConfiguration, TimeProvider? timeProvider)
    {
        _time = timeProvider ?? TimeProvider.System;
        Store = store;
        Configuration = configuration;

        if (fillConfiguration)
            WadToolSettingsMapper.ToConfiguration(store.Current, configuration);

        _baseline = WadToolSettingsMapper.FromConfiguration(configuration);
    }

    /// <summary>Gets the store of the settings.</summary>
    public IWadToolSettingsStore Store { get; }

    /// <summary>Gets the live configuration of the session.</summary>
    public Configuration Configuration { get; }

    /// <summary>Gets the paths of the recent wads, the newest first.</summary>
    public IReadOnlyList<string> RecentFiles
        => RecentFileList.NewestFirst(Store.Current.RecentFiles);

    /// <summary>
    /// Makes a session over a configuration and a store that lives in memory only, with the configuration as it is. A call of <see cref="Save"/> writes no file.
    /// </summary>
    /// <param name="configuration">The configuration of the session.</param>
    /// <returns>The session.</returns>
    public static WadToolSettingsSession CreateDetached(Configuration configuration)
        => new(new InMemoryWadToolSettingsStore(WadToolSettingsMapper.FromConfiguration(configuration)), configuration, fillConfiguration: false, timeProvider: null);

    /// <summary>
    /// Writes what the configuration changed since the last call, and takes back what the store holds, which may include values of another instance.
    /// </summary>
    /// <remarks>
    /// It replaces the <c>SaveTry</c> of the XML configuration. A write that fails is logged by the store and does not throw. When the configuration changed nothing, the call still asks the
    /// store to write what an earlier failed write left, so the call at the close of the window saves a change that was made while the file was locked.
    /// </remarks>
    public void Save()
    {
        var baseline = _baseline;
        var edited = WadToolSettingsMapper.FromConfiguration(Configuration);

        if (WadToolSettingsChanges.HasChanges(baseline, edited))
            Store.Update(current => WadToolSettingsChanges.Apply(baseline, edited, current));
        else
            Store.Flush();

        TakeFromStore();
    }

    /// <summary>
    /// Writes what the configuration changed and takes back everything that the store holds now, so the configuration shows the values that another instance wrote (for one, whether
    /// the agent bridge is on). It is <see cref="Save"/> under the name that says what the caller wants.
    /// </summary>
    public void Sync()
        => Save();

    /// <summary>Puts a wad at the top of the list of the recent wads and writes the list.</summary>
    /// <param name="fileName">The path of the wad. A path that is in the list already moves to the top; paths are compared without regard to case, as the file system does.</param>
    /// <remarks>The entry of the wad gets the time now, so the order is kept by the times and survives a restart and the merge with another instance (see <see cref="RecentFileList"/>).</remarks>
    public void AddRecentFile(string fileName)
    {
        // The change may run again on a file that another instance changed, and then it must stamp the same time.
        var opened = _time.GetUtcNow().UtcDateTime;

        // The changes of the configuration go first, so what the store gives back cannot take them away.
        Save();

        Store.Update(current => current with { RecentFiles = RecentFileList.Open(current.RecentFiles, fileName, opened, WadToolSettings.MaxRecentFiles) });
        TakeFromStore();
    }

    /// <summary>Empties the list of the recent wads and writes the list.</summary>
    public void ClearRecentFiles()
    {
        Save();

        Store.Update(static current => current with { RecentFiles = [] });
        TakeFromStore();
    }

    // The store may have merged values of another instance into its document; the configuration takes them, and they are not a change of the session.
    private void TakeFromStore()
    {
        WadToolSettingsMapper.ToConfiguration(Store.Current, Configuration);
        _baseline = WadToolSettingsMapper.FromConfiguration(Configuration);
    }
}
