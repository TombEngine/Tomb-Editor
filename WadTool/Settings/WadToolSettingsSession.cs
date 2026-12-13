#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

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
    private WadToolSettings _baseline;

    /// <summary>Initializes a new instance of the <see cref="WadToolSettingsSession"/> class over a store, with a configuration that it fills from the store.</summary>
    /// <param name="store">The store of the settings.</param>
    public WadToolSettingsSession(IWadToolSettingsStore store)
        : this(store, new Configuration(), fillConfiguration: true)
    {
    }

    private WadToolSettingsSession(IWadToolSettingsStore store, Configuration configuration, bool fillConfiguration)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(configuration);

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

    /// <summary>Gets the recent wads, the newest first (the settings keep them the other way round, see <see cref="WadToolSettings.RecentFiles"/>).</summary>
    public IReadOnlyList<string> RecentFiles
        => [.. Store.Current.RecentFiles.Reverse()];

    /// <summary>
    /// Makes a session over a configuration and a store that lives in memory only, with the configuration as it is. A call of <see cref="Save"/> writes no file.
    /// </summary>
    /// <param name="configuration">The configuration of the session.</param>
    /// <returns>The session.</returns>
    public static WadToolSettingsSession CreateDetached(Configuration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return new WadToolSettingsSession(new InMemoryWadToolSettingsStore(WadToolSettingsMapper.FromConfiguration(configuration)), configuration, fillConfiguration: false);
    }

    /// <summary>
    /// Writes what the configuration changed since the last call, and takes back what the store holds, which may include values of another instance.
    /// </summary>
    /// <remarks>It replaces the <c>SaveTry</c> of the XML configuration. A write that fails is logged by the store and does not throw.</remarks>
    public void Save()
    {
        var baseline = _baseline;
        var edited = WadToolSettingsMapper.FromConfiguration(Configuration);

        if (!WadToolSettingsChanges.HasChanges(baseline, edited))
            return;

        Store.Update(current => WadToolSettingsChanges.Apply(baseline, edited, current));

        WadToolSettingsMapper.ToConfiguration(Store.Current, Configuration);
        _baseline = WadToolSettingsMapper.FromConfiguration(Configuration);
    }

    /// <summary>Puts a wad at the top of the list of the recent wads and writes the list.</summary>
    /// <param name="fileName">The path of the wad. A path that is in the list already moves to the top; paths are compared without regard to case, as the file system does.</param>
    /// <remarks>
    /// Between two instances the list is a set, so the move to the top of a wad that another instance has in its list as well is not seen by the file: the file keeps the place
    /// that the wad had when it came in.
    /// </remarks>
    public void AddRecentFile(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        Store.Update(current => current with
        {
            RecentFiles = [.. current.RecentFiles.Where(file => !string.Equals(file, fileName, StringComparison.OrdinalIgnoreCase)).Append(fileName).TakeLast(WadToolSettings.MaxRecentFiles)]
        });
    }

    /// <summary>Empties the list of the recent wads and writes the list.</summary>
    public void ClearRecentFiles()
        => Store.Update(static current => current with { RecentFiles = [] });
}
