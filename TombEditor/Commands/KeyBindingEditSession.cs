#nullable enable

using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombLib.Workbench.Keys;

namespace TombEditor.Commands;

/// <summary>
/// The working copy of the keys of every command that the keyboard dialog edits, over the key bindings: it starts from the keys in force, takes the edits of the user, and writes the
/// result through the key binding service when the user presses OK.
/// </summary>
/// <remarks>
/// <para>
/// The old dialog edited a copy of the hotkey table and wrote it back whole. This one edits a copy of the chords of each command and applies only the commands that changed, with
/// <see cref="KeyBindingService.ApplyAsync(string, IReadOnlyList{KeyChord}, KeyBindingConflictPolicy, System.Threading.CancellationToken)"/>, so the file of the key bindings holds the override of
/// those commands alone. A command whose keys end up equal to its defaults is reset instead, so the file never holds an override that says what the defaults say.
/// </para>
/// <para>
/// The old table let two commands share a key and ran both. The key bindings cannot hold that, so the session reports every key that two commands share (<see cref="FindConflicts"/>), the
/// dialog marks them in red as it always did, and <see cref="ApplyAsync"/> refuses to write while one is left, naming the first. The user takes the key from one of the two commands and presses OK again.
/// </para>
/// </remarks>
public sealed class KeyBindingEditSession
{
    private readonly WorkbenchKeyBindings _keys;
    private readonly Func<string?>? _getRejectionReason;
    private readonly Dictionary<string, List<KeyChord>> _working = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="KeyBindingEditSession"/> class with the keys in force.
    /// </summary>
    /// <param name="keys">The key bindings whose keys are edited.</param>
    /// <param name="getRejectionReason">Returns why the file of the keys was refused, or <see langword="null"/> while it is in use; it says why a save failed.</param>
    public KeyBindingEditSession(WorkbenchKeyBindings keys, Func<string?>? getRejectionReason = null)
    {
        _keys = keys;
        _getRejectionReason = getRejectionReason;

        foreach (KeyBindingDescriptor descriptor in keys.Descriptors)
            _working[descriptor.CommandId] = [.. keys.Service.GetBindings(descriptor.CommandId)];
    }

    /// <summary>
    /// Gets the keys of a command in the working copy.
    /// </summary>
    /// <param name="commandName">The name of the command.</param>
    /// <returns>The chords, in the order in which they were given.</returns>
    public IReadOnlyList<KeyChord> GetChords(string commandName)
        => _working.TryGetValue(commandName, out List<KeyChord>? chords) ? chords : [];

    /// <summary>
    /// Gets the keys of a command as the text that the dialog shows.
    /// </summary>
    /// <param name="commandName">The name of the command.</param>
    /// <returns>The keys, separated by a comma, or an empty string for a command with no key.</returns>
    public string GetText(string commandName)
        => string.Join(", ", GetChords(commandName).Select(GetChordText));

    /// <summary>
    /// Gives a command one more key.
    /// </summary>
    /// <param name="commandName">The name of the command.</param>
    /// <param name="chord">The key.</param>
    /// <returns><see langword="false"/> when the command has the key already, or is not declared.</returns>
    public bool Add(string commandName, KeyChord chord)
    {
        if (!_working.TryGetValue(commandName, out List<KeyChord>? chords) || chords.Contains(chord))
            return false;

        chords.Add(chord);

        return true;
    }

    /// <summary>
    /// Gives a command one key and takes its other keys.
    /// </summary>
    /// <param name="commandName">The name of the command.</param>
    /// <param name="chord">The key.</param>
    public void Replace(string commandName, KeyChord chord)
    {
        if (_working.TryGetValue(commandName, out List<KeyChord>? chords))
            chords.Clear();

        Add(commandName, chord);
    }

    /// <summary>
    /// Takes every key of a command.
    /// </summary>
    /// <param name="commandName">The name of the command.</param>
    public void Clear(string commandName)
    {
        if (_working.TryGetValue(commandName, out List<KeyChord>? chords))
            chords.Clear();
    }

    /// <summary>
    /// Gives every command its default keys.
    /// </summary>
    public void RestoreDefaults()
    {
        foreach (KeyBindingDescriptor descriptor in _keys.Descriptors)
            _working[descriptor.CommandId] = [.. descriptor.DefaultBindings];
    }

    /// <summary>
    /// Finds the pairs of commands that hold one key in the working copy.
    /// </summary>
    /// <returns>The pairs, each with the key, in the order of the first command of the pair.</returns>
    public IReadOnlyList<KeyBindingConflict> FindConflicts()
    {
        var conflicts = new List<KeyBindingConflict>();
        var owners = new Dictionary<KeyChord, string>();

        foreach (KeyBindingDescriptor descriptor in _keys.Descriptors)
        {
            foreach (KeyChord chord in _working[descriptor.CommandId])
            {
                if (owners.TryGetValue(chord, out string? owner))
                    conflicts.Add(new KeyBindingConflict(owner, descriptor.CommandId, chord));
                else
                    owners[chord] = descriptor.CommandId;
            }
        }

        return conflicts;
    }

    /// <summary>
    /// Writes the working copy through the key binding service.
    /// </summary>
    /// <returns>
    /// The outcome: <see cref="KeyBindingEditResult.Conflicts"/> when two commands hold one key (nothing was written), a failed outcome when the service refused or could not save, or a success. A command
    /// whose keys did not change is not touched.
    /// </returns>
    public async Task<KeyBindingEditResult> ApplyAsync()
    {
        IReadOnlyList<KeyBindingConflict> conflicts = FindConflicts();

        if (conflicts.Count > 0)
            return new KeyBindingEditResult(KeyBindingOutcome.Conflict, conflicts);

        KeyBindingDescriptor[] changed = [.. _keys.Descriptors.Where(descriptor => !HasSameChords(_working[descriptor.CommandId], _keys.Service.GetBindings(descriptor.CommandId)))];

        if (changed.Length == 0)
            return new KeyBindingEditResult(KeyBindingOutcome.Succeeded, []);

        if (_keys.Descriptors.All(descriptor => HasSameChords(_working[descriptor.CommandId], descriptor.DefaultBindings)))
            return CreateResult(await _keys.Service.ResetAllAsync(), null);

        // The final state has no shared key, but the state in between can have one: a command that gives a key to another one is applied before or after it. Replace takes the key from
        // the other command's override for the moment, and that command is written with its own final keys in this same loop.
        foreach (KeyBindingDescriptor descriptor in changed)
        {
            KeyBindingOutcome outcome = await _keys.Service.ApplyAsync(descriptor.CommandId, _working[descriptor.CommandId], KeyBindingConflictPolicy.Replace);

            if (outcome is not KeyBindingOutcome.Succeeded)
                return CreateResult(outcome, descriptor.CommandId);
        }

        // A command that ends with its default keys carries no override.
        foreach (KeyBindingDescriptor descriptor in changed.Where(descriptor => HasSameChords(_working[descriptor.CommandId], descriptor.DefaultBindings)))
        {
            KeyBindingOutcome outcome = await _keys.Service.ResetAsync(descriptor.CommandId);

            if (outcome is not KeyBindingOutcome.Succeeded)
                return CreateResult(outcome, descriptor.CommandId);
        }

        return new KeyBindingEditResult(KeyBindingOutcome.Succeeded, []);
    }

    private KeyBindingEditResult CreateResult(KeyBindingOutcome outcome, string? failedCommand)
        => new(outcome, [], failedCommand, outcome is KeyBindingOutcome.Succeeded ? null : _getRejectionReason?.Invoke());

    private string GetChordText(KeyChord chord)
    {
        List<string> strokes = [];

        for (int index = 0; index < chord.StrokeCount; index++)
            strokes.Add(_keys.GetDisplayText(chord.Strokes[index]));

        return string.Join(" ", strokes);
    }

    private static bool HasSameChords(IReadOnlyCollection<KeyChord> left, IReadOnlyCollection<KeyChord> right)
        => left.Count == right.Count && new HashSet<KeyChord>(left).SetEquals(right);
}

/// <summary>
/// A key that two commands hold in the working copy of the keyboard dialog.
/// </summary>
/// <param name="First">The command that comes first in the table.</param>
/// <param name="Second">The command that holds the same key.</param>
/// <param name="Chord">The key.</param>
public readonly record struct KeyBindingConflict(string First, string Second, KeyChord Chord);

/// <summary>
/// What <see cref="KeyBindingEditSession.ApplyAsync"/> did.
/// </summary>
/// <param name="Outcome">The outcome of the key binding service, or <see cref="KeyBindingOutcome.Conflict"/> when the working copy holds a key twice.</param>
/// <param name="Conflicts">The keys that two commands hold, for that outcome.</param>
/// <param name="FailedCommand">The command whose keys the service refused, or <see langword="null"/> (also when the failure was no command's, as a reset of all keys).</param>
/// <param name="Reason">Why the file of the keys was refused, or <see langword="null"/>.</param>
public sealed record KeyBindingEditResult(KeyBindingOutcome Outcome, IReadOnlyList<KeyBindingConflict> Conflicts, string? FailedCommand = null, string? Reason = null)
{
    /// <summary>Gets a value that tells whether the keys were written.</summary>
    public bool Succeeded => Outcome is KeyBindingOutcome.Succeeded;

    /// <summary>Gets the failure in words for the user: the reason that the file was refused when there is one, else the outcome, with the command when one was refused.</summary>
    public string Description
    {
        get
        {
            if (Reason is not null)
                return Reason;

            string what = Outcome switch
            {
                KeyBindingOutcome.PersistenceFailed => "the file could not be written",
                KeyBindingOutcome.Conflict => "a key is used by another command",
                KeyBindingOutcome.PrefixConflict => "a key would hide a longer key of another command",
                KeyBindingOutcome.InvalidOverrides => "the file holds keys that cannot be applied",
                KeyBindingOutcome.Canceled => "the save was canceled",
                KeyBindingOutcome.UnknownCommand or KeyBindingOutcome.HostManagedCommand or KeyBindingOutcome.HostReservedCommand => "the keys of the command cannot be changed",
                _ => "the keys could not be applied"
            };

            return FailedCommand is null ? what : $"{what} (command {FailedCommand})";
        }
    }
}
