using Nickelony.Toolkit.Settings;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using System.Threading;

namespace TombLib.Workbench.Settings;

/// <summary>
/// Keeps the settings of a program, one immutable record, in a JSON file over <see cref="JsonSettingsStore{T}"/> of the Toolkit (the parse, the defaults and the atomic write).
/// A program derives its store from this class and brings its <see cref="JsonRecordFormat{T}"/>.
/// </summary>
/// <typeparam name="T">The record of the settings.</typeparam>
/// <remarks>
/// <para>
/// The store holds the settings of the session itself, and the Toolkit store is only the file: a change is always in <see cref="Current"/>, and a write that fails
/// (the file is locked, another instance changed it and the merge failed, the disk is full) is reported and tried again with the next change, which writes the whole document, or with
/// <see cref="Flush"/>, which the program calls when the window closes.
/// </para>
/// <para>
/// A file that is not valid settings JSON is moved aside and the defaults apply. A file of a newer version is not touched: the defaults apply for the session, the file is never
/// written, and the changes of the session live in memory only. A file that cannot be read now (in use, access denied) is left as it is and treated the same way.
/// </para>
/// <para>
/// When the file does not exist, <see cref="Load"/> asks for the settings of the earlier versions once and writes them as the first file; if the write fails the session still uses them.
/// </para>
/// <para>
/// <see cref="WorkbenchSettingsStore"/> is for a program whose settings are single values that are declared by id; this one is for a program whose settings are one record.
/// </para>
/// </remarks>
public abstract class JsonRecordStore<T> where T : class
{
    private static readonly JsonSerializerOptions s_options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver()
    };

    private readonly object _gate = new();
    private readonly JsonRecordFormat<T> _format;
    private readonly JsonSettingsStore<T> _store;
    private readonly Action<Exception?, string, object?[]> _warn;
    private readonly List<Func<T, T>> _unwritten = [];

    private T _current;
    private bool _isReadOnly;

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonRecordStore{T}"/> class over a file that is not read until <see cref="Load"/>.
    /// </summary>
    /// <param name="filePath">The path of the settings file.</param>
    /// <param name="format">What the program knows about its file.</param>
    /// <param name="warn">Receives each warning: the exception or <see langword="null"/>, a message with numbered places, and the values of the places.</param>
    protected JsonRecordStore(string filePath, JsonRecordFormat<T> format, Action<Exception?, string, object?[]> warn)
    {
        _format = format;
        _warn = warn;
        _current = format.CreateDefaults();

        _store = new JsonSettingsStore<T>(
            filePath,
            (JsonTypeInfo<T>)s_options.GetTypeInfo(typeof(T)),
            format.CreateDefaults,
            format.Normalize,
            new JsonSettingsStoreOptions
            {
                Upgrades = format.Upgrades,
                ConflictPolicy = JsonSettingsConflictPolicy.Merge,
                SetValuedProperties = format.SetValuedProperties
            });
    }

    /// <summary>Raised after every change, on the thread that made it, once the new settings are in <see cref="Current"/>.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the settings as they are now, with every change that was made, whether or not it could be written.</summary>
    public T Current
    {
        get
        {
            lock (_gate)
                return _current;
        }
    }

    /// <summary>Gets the path of the settings file.</summary>
    public string FilePath => _store.FilePath;

    /// <summary>Gets a value indicating whether a change is in <see cref="Current"/> and not in the file, because the write of it failed.</summary>
    public bool HasUnwrittenChanges
    {
        get
        {
            lock (_gate)
                return _unwritten.Count > 0;
        }
    }

    /// <summary>Gets a value indicating whether the file is never written in this session, because it is of a newer version or cannot be read.</summary>
    public bool IsReadOnly
    {
        get
        {
            lock (_gate)
                return _isReadOnly;
        }
    }

    /// <summary>Gets a value indicating whether no code recovers from an exception; every other failure of a convenience, such as the migration, is reported and survived.</summary>
    /// <param name="exception">The exception.</param>
    /// <returns><see langword="true"/> when the exception must not be caught.</returns>
    public static bool IsCritical(Exception exception)
        => exception is OutOfMemoryException or StackOverflowException or AccessViolationException or ThreadAbortException;

    /// <summary>Changes the settings and writes them.</summary>
    /// <param name="change">Makes the new settings from the current ones.</param>
    /// <remarks>
    /// <paramref name="change"/> may run more than once (on the document of the session, and again on the file of another instance after a conflict), so it must make its
    /// new settings from its argument alone.
    /// </remarks>
    public void Update(Func<T, T> change)
    {
        lock (_gate)
            Commit(change);

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Writes the document again when an earlier write failed and no change has taken it along since. It does nothing when everything is written, or when the store never writes.
    /// It does not throw.
    /// </summary>
    public void Flush()
    {
        bool written = false;

        lock (_gate)
        {
            if (!_isReadOnly && _unwritten.Count > 0)
            {
                Write();
                written = _unwritten.Count == 0;
            }
        }

        // The write of a retry may have merged what another window wrote into the document of the session: whoever follows the settings has to hear of it, as after Update.
        if (written)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Reads the settings file, and makes it from the earlier settings when it does not exist yet. A store calls it once, before anyone uses it.
    /// </summary>
    /// <param name="readLegacy">Reads the settings of the earlier versions; it runs only when the file is missing, and a failure of it gives the defaults.</param>
    protected void Load(Func<T> readLegacy)
    {
        if (FileIsOfANewerVersion())
        {
            Warn(null, $"The settings file {{0}} was written by a newer version of {_format.ProgramName}. It is left as it is, the defaults apply and nothing is saved in this session.", FilePath);
            _isReadOnly = true;

            return;
        }

        var load = _store.Load();

        switch (load.Outcome)
        {
            case JsonSettingsLoadOutcome.Read:
                _current = _store.Current;
                break;

            case JsonSettingsLoadOutcome.Missing:
                WriteMigrated(readLegacy);
                break;

            case JsonSettingsLoadOutcome.Rejected:
                Warn(load.Exception, "The settings file {0} is not valid ({1}); it is set aside and the defaults apply.", FilePath, load.RejectionReason);
                SetAsideAndReload();
                break;

            default:
                Warn(load.Exception, "The settings file {0} cannot be read now ({1}); the defaults apply, and the file is left as it is and not saved in this session.", FilePath, load.Outcome);
                _isReadOnly = true;
                break;
        }
    }

    // The file is of a newer version when its "version" is more than the steps of this build. The Toolkit store reads such a file under the merge policy, which no program here wants.
    // A file that cannot be read or parsed is not told: the load that follows decides whether it is damaged.
    private bool FileIsOfANewerVersion()
    {
        try
        {
            if (!File.Exists(FilePath))
                return false;

            ReadOnlySpan<byte> bytes = File.ReadAllBytes(FilePath);

            return JsonNode.Parse(bytes.StartsWith(Encoding.UTF8.Preamble) ? bytes[Encoding.UTF8.Preamble.Length..] : bytes) is JsonObject root
                && root["version"] is JsonValue version
                && version.TryGetValue(out long number)
                && number > _format.Upgrades.Count;
        }
        catch (Exception exception) when (!IsCritical(exception))
        {
            return false;
        }
    }

    // The change is in the document of the session first, whatever happens to the write, and stays on the list of the changes that no write has taken yet. A save that finds the
    // file changed by another instance merges with it, and the document of the session then takes what the merge made, which holds our values and the values the other
    // instance changed. A conflict that the merge could not settle has reloaded the file; the unwritten changes are applied to what the file holds now and saved.
    private void Commit(Func<T, T> change)
    {
        _current = _format.Normalize(change(_current));

        // A session that never writes has nothing to remember for a retry.
        if (_isReadOnly)
            return;

        _unwritten.Add(change);
        Write();
    }

    // Writes the document of the session. A failure leaves the changes on the list, and the next write or Flush tries again.
    private void Write()
    {
        try
        {
            var result = _store.Save(_current);

            if (result.Outcome is JsonSettingsSaveOutcome.Conflict)
                result = _store.Update(document => _unwritten.Aggregate(document, static (settings, pending) => pending(settings)));

            if (result.Outcome is JsonSettingsSaveOutcome.Saved or JsonSettingsSaveOutcome.Merged)
            {
                _current = _store.Current;
                _unwritten.Clear();
            }
            else
            {
                Warn(result.Exception, "The settings file {0} could not be written ({1}); the change stays in effect until the program ends.", FilePath, result.Outcome);
            }
        }
        catch (Exception exception) when (!IsCritical(exception))
        {
            Warn(exception, "The settings file {0} could not be written; the change stays in effect until the program ends.", FilePath);
        }
    }

    // The settings of the earlier versions are a convenience: a failure to read them gives the defaults for this session, and the file is not written, so the next start tries again.
    private void WriteMigrated(Func<T> readLegacy)
    {
        T migrated;

        try
        {
            migrated = readLegacy();
        }
        catch (Exception exception) when (!IsCritical(exception))
        {
            Warn(exception, "The settings of the earlier versions cannot be read; the defaults apply.");

            return;
        }

        lock (_gate)
            Commit(_ => migrated);
    }

    private void SetAsideAndReload()
    {
        try
        {
            _format.SetAside(FilePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Warn(exception, "The unreadable settings file {0} could not be set aside; it is left as it is and not saved in this session.", FilePath);
            _isReadOnly = true;

            return;
        }

        _ = _store.Load();
        _current = _store.Current;
    }

    private void Warn(Exception? exception, string message, params object?[] arguments)
        => _warn(exception, message, arguments);
}
