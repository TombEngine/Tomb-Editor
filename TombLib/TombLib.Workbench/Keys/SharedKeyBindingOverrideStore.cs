using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.OverrideEntries;
using Nickelony.Toolkit.Settings.KeyBindings;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.Keys;

/// <summary>
/// The store of the shortcut overrides of an application that more than one process can run (two TombIDE processes, or Tomb Editor with several instances). A save takes the turn on the file (<see cref="ProcessFileTurn"/>),
/// reads the file as it is then, applies only what this process changed since it last read or wrote the overrides to that content, and writes the result, so a shortcut that the other process
/// rebound meanwhile is not taken back. A load takes the turn as well. The service of the key bindings keeps its own picture of the overrides; it learns of the other process's change when it loads the file again (the shortcut table does so when it opens).
/// </summary>
/// <remarks>
/// <para>
/// A tool that has a migration of its own for the file overrides <see cref="OnLoadedAsync"/>, which runs under the turn on the file.
/// </para>
/// <para>
/// A file that the key service refuses (<see cref="Reject"/>) is left as it is: every save is refused until the service accepts a reload of it (<see cref="LiftRejection"/>), whatever loads happen
/// meanwhile. A reload is a load after the first one; saves are refused from the moment it starts until the service has judged the file (<see cref="Reject"/> or <see cref="LiftRejection"/>), so a save that
/// was queued behind it cannot write over a file that is refused. A file that cannot be read at all (not JSON, or of a version that is not read) is left as it is as well, and every save is refused until a later load reads it. Before the first good load
/// both leave the default shortcuts in force; after one, the keys in force stay in force, and a load that fails returns the overrides that this process last read or wrote, so a later save cannot
/// reassert what another process changed meanwhile.
/// </remarks>
public class SharedKeyBindingOverrideStore : IKeyBindingOverrideStore, IKeyBindingStoreRejection
{
    private readonly string _path;
    private readonly ILogger? _logger;

    private KeyBindingOverrides _baseline = new();
    private bool _hasLoaded;
    private string? _serviceRefusal;
    private string? _readFailure;
    private int _loads;
    private int _pendingReloads;

    /// <summary>
    /// Creates the store.
    /// </summary>
    /// <param name="path">The full path of the override file; it is created on the first save.</param>
    /// <param name="logger">Receives the warnings about a file that is refused or cannot be written, or <see langword="null"/> for none.</param>
    public SharedKeyBindingOverrideStore(string path, ILogger? logger = null)
    {
        _path = path;
        _logger = logger;
    }

    /// <summary>Gets the full path of the override file.</summary>
    protected string FilePath => _path;

    /// <inheritdoc/>
    public string? RejectionReason
        => _serviceRefusal ?? _readFailure;

    /// <inheritdoc/>
    public void Reject(string reason)
    {
        // The refusal is written before the reload ends, so a save that sees no reload under way sees the refusal.
        _serviceRefusal = reason;
        EndReload();
    }

    /// <inheritdoc/>
    public void LiftRejection()
    {
        _serviceRefusal = null;
        EndReload();
    }

    /// <inheritdoc/>
    public void AbandonReload()
        => EndReload();

    /// <inheritdoc/>
    public async Task<KeyBindingOverrides> LoadAsync(CancellationToken cancellationToken = default)
    {
        // The first load is the start of the key service. Every later one is a reload, which the key service judges after the load: until it says (Reject, LiftRejection or AbandonReload) a save would write
        // over a file that may be refused, with the file read by the load as the baseline. Each reload counts, so the verdict of one does not open the saves of another that is still under way.
        bool isReload = Interlocked.Increment(ref _loads) > 1;

        if (isReload)
            _ = Interlocked.Increment(ref _pendingReloads);

        try
        {
            return await ReadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // A load that ends in an exception (a canceled wait for the turn, a canceled migration) has no verdict to wait for, and it did not read anything: it counts as no load, so the baseline and the earlier
            // verdict stand, and a start that is tried again is still a start.
            if (isReload)
                EndReload();
            else
                _ = Interlocked.Decrement(ref _loads);

            throw;
        }
    }

    private async Task<KeyBindingOverrides> ReadAsync(CancellationToken cancellationToken)
    {
        try
        {
            // The read takes the turn on the file as a save does, so it never meets the file of another process half written.
            using IDisposable turn = await ProcessFileTurn.AcquireAsync(_path, cancellationToken: cancellationToken).ConfigureAwait(false);
            JsonKeyBindingOverrideStore store = JsonKeyBindingOverrideStore.Create(_path);
            KeyBindingOverrides loaded = await store.LoadAsync(cancellationToken).ConfigureAwait(false);

            await OnLoadedAsync(store, loaded, cancellationToken).ConfigureAwait(false);

            _baseline = loaded.Clone();
            _hasLoaded = true;
            _readFailure = null;

            return loaded;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            if (!_hasLoaded)
            {
                // The first read fails: the defaults apply, and the file stays as it is until a later load reads it.
                _logger?.LogWarning(exception, "The shortcut file {Path} was refused, so the default shortcuts apply.", _path);

                _readFailure = exception.Message;
                _baseline = new KeyBindingOverrides();

                return new KeyBindingOverrides();
            }

            // After a good read the keys in force stay in force, which is the baseline: the overrides that this process last read or wrote, and not what an older load saw. A file that cannot be
            // opened now (a backup tool holds it, another instance keeps the turn) is no refused file; a file that cannot be parsed is, and every save is refused until a load reads it.
            _logger?.LogWarning(exception, "The shortcut file {Path} cannot be read now, so the shortcuts in force stay.", _path);

            if (exception is InvalidDataException)
                _readFailure = exception.Message;

            return _baseline.Clone();
        }
    }

    /// <summary>
    /// Runs after the overrides were read, under the turn on the file, so a tool can migrate its file once. The overrides may be changed in place; the store of the Toolkit is the one that a
    /// migration saves them with. The default does nothing.
    /// </summary>
    /// <param name="store">The store of the Toolkit over the file.</param>
    /// <param name="loaded">The overrides that were read.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that ends when the migration did.</returns>
    protected virtual Task OnLoadedAsync(JsonKeyBindingOverrideStore store, KeyBindingOverrides loaded, CancellationToken cancellationToken)
        => Task.CompletedTask;

    /// <inheritdoc/>
    public async Task<bool> SaveAsync(KeyBindingOverrides snapshot, CancellationToken cancellationToken = default)
    {
        // A reload under way is checked first: its verdict (written in this order, refusal then end) is then in the refusal that is read next.
        if (Volatile.Read(ref _pendingReloads) > 0 || RejectionReason is not null)
            return false;

        try
        {
            using IDisposable turn = await ProcessFileTurn.AcquireAsync(_path, cancellationToken: cancellationToken).ConfigureAwait(false);

            // The file is read again when the turn is ours, and what this process changed is applied to that.
            JsonKeyBindingOverrideStore store = JsonKeyBindingOverrideStore.Create(_path);
            KeyBindingOverrides fresh = await store.LoadAsync(cancellationToken).ConfigureAwait(false);
            KeyBindingOverrides merged = Merge(_baseline, snapshot, fresh);

            if (!await store.SaveAsync(merged, cancellationToken).ConfigureAwait(false))
                return false;

            _baseline = snapshot.Clone();

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _logger?.LogWarning(exception, "The shortcut file {Path} could not be written now.", _path);

            return false;
        }
    }

    /// <summary>
    /// Applies the change that a process made to the overrides it had read (<paramref name="baseline"/> to <paramref name="snapshot"/>) to the overrides that the file holds now.
    /// </summary>
    /// <param name="baseline">The overrides as this process last read or wrote them.</param>
    /// <param name="snapshot">The overrides that this process saves.</param>
    /// <param name="fresh">The overrides that the file holds now.</param>
    /// <returns>
    /// The overrides to write: the file's, with every command that this process changed taken from the snapshot, and nothing else touched but one thing: a key that this process gave to a command
    /// is taken from any other command that the file gives it to (the key service refuses a file with one key on two commands, and that would cost the user every shortcut). The process that
    /// saves wins; the other command loses that key alone, and an entry that is left with no key is removed, so the command follows its defaults.
    /// </returns>
    public static KeyBindingOverrides Merge(KeyBindingOverrides baseline, KeyBindingOverrides snapshot, KeyBindingOverrides fresh)
    {
        KeyBindingOverrides merged = fresh.Clone();
        IEnumerable<string> commands = baseline.Entries.Select(static entry => entry.CommandId).Concat(snapshot.Entries.Select(static entry => entry.CommandId)).Distinct(StringComparer.Ordinal);
        HashSet<string> changed = new(StringComparer.Ordinal);

        foreach (string command in commands)
        {
            KeyBindingOverrideEntry? before = Find(baseline, command);
            KeyBindingOverrideEntry? after = Find(snapshot, command);

            if (string.Equals(Describe(before), Describe(after), StringComparison.Ordinal))
                continue;

            _ = changed.Add(command);
            _ = merged.Entries.RemoveAll(entry => string.Equals(entry.CommandId, command, StringComparison.Ordinal));

            if (after is not null)
                merged.Entries.Add(after.Clone());
        }

        TakeSharedKeysFromTheOthers(merged, changed);

        return merged;
    }

    private void EndReload()
    {
        int pending = Volatile.Read(ref _pendingReloads);

        while (pending > 0)
        {
            int seen = Interlocked.CompareExchange(ref _pendingReloads, pending - 1, pending);

            if (seen == pending)
                return;

            pending = seen;
        }
    }

    private static void TakeSharedKeysFromTheOthers(KeyBindingOverrides merged, HashSet<string> changed)
    {
        HashSet<string> given = new(StringComparer.Ordinal);

        foreach (KeyBindingOverrideEntry entry in merged.Entries.Where(entry => changed.Contains(entry.CommandId)))
            given.UnionWith(entry.Bindings.Select(static chord => JsonSerializer.Serialize(chord)));

        foreach (KeyBindingOverrideEntry entry in merged.Entries.Where(entry => !changed.Contains(entry.CommandId)).ToArray())
        {
            if (entry.Bindings.RemoveAll(chord => given.Contains(JsonSerializer.Serialize(chord))) > 0 && entry.Bindings.Count == 0)
                _ = merged.Entries.Remove(entry);
        }
    }

    private static KeyBindingOverrideEntry? Find(KeyBindingOverrides overrides, string command)
        => overrides.Entries.FirstOrDefault(entry => string.Equals(entry.CommandId, command, StringComparison.Ordinal));

    private static string Describe(KeyBindingOverrideEntry? entry)
        => entry is null ? string.Empty : JsonSerializer.Serialize(entry);
}
