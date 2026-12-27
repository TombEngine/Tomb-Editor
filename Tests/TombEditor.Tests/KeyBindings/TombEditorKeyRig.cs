using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using System.IO;
using System.Windows;
using TombEditor.Commands;
using TombEditor.ExtensionHosting;
using TombEditor.Features.Extensions;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The key bindings of the editor over a command host whose commands count their runs, for the tests of the router and of the gate: no editor, no dialog and no file of the user.
/// </summary>
/// <remarks>
/// The declarations are those of the contributor of the editor for one keyboard layout, so a key that the test presses resolves exactly as it does in the editor. The focus probe is the
/// real one of the editor over an element that the test sets.
/// </remarks>
internal sealed class TombEditorKeyRig : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "te-key-rig-" + Guid.NewGuid().ToString("N"));

    private TombEditorKeyRig(KeyboardLayout layout, string? initialFile, bool shared, ExtensionCommands? extensions)
    {
        Host = new CommandHost();
        Focus = new TombEditorEditingFocus(() => FocusedElement);

        var editorKeys = new TombEditorKeyContributor(() => layout);
        WorkbenchKeyBinding[] declarations =
        [
            .. editorKeys.CreateKeyBindings(PrimaryModifierProfile.Windows),
            .. new ExtensionKeyContributor(extensions ?? new([]), editorKeys).CreateKeyBindings(PrimaryModifierProfile.Windows)
        ];

        string file = Path.Combine(_folder, "TombEditorKeyBindings.json");

        KeyFile = file;

        if (initialFile is not null)
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(file, initialFile);
        }

        Host.Register("test", [.. declarations.Select(CreateCommand)]);
        Keys = shared
            ? Task.Run(() => WorkbenchKeyBindings.CreateAsync(Host, declarations, new SharedKeyBindingOverrideStore(file), Focus)).GetAwaiter().GetResult()
            : Task.Run(() => WorkbenchKeyBindings.CreateAsync(Host, declarations, file, Focus)).GetAwaiter().GetResult();
    }

    /// <summary>Gets the command host, whose commands count their runs.</summary>
    public CommandHost Host { get; }

    /// <summary>Gets the full path of the file of the keys.</summary>
    public string KeyFile { get; }

    /// <summary>Gets the key bindings.</summary>
    public WorkbenchKeyBindings Keys { get; }

    /// <summary>Gets the focus probe of the editor over <see cref="FocusedElement"/>.</summary>
    public TombEditorEditingFocus Focus { get; }

    /// <summary>Gets or sets the element that has the keyboard focus for the probe and for the gate, or <see langword="null"/> for none.</summary>
    public IInputElement? FocusedElement { get; set; }

    /// <summary>Gets the commands in the order in which they ran.</summary>
    public List<string> Ran { get; } = [];

    /// <summary>Makes the rig for the defaults of a keyboard layout.</summary>
    /// <param name="layout">The layout whose default keys are declared.</param>
    /// <param name="initialFile">The text of the file of the keys that the key bindings read, or <see langword="null"/> for no file.</param>
    /// <param name="shared"><see langword="true"/> for the store that several instances share (the store of the editor), <see langword="false"/> for the plain store of the Toolkit.</param>
    /// <param name="extensions">The commands of extensions that have keys besides, or <see langword="null"/> for none.</param>
    /// <returns>The rig.</returns>
    public static TombEditorKeyRig Create(KeyboardLayout layout = KeyboardLayout.Qwerty, string? initialFile = null, bool shared = false, ExtensionCommands? extensions = null)
        => new(layout, initialFile, shared, extensions);

    /// <summary>Counts the runs of a command.</summary>
    /// <param name="commandName">The command.</param>
    /// <returns>The number of runs.</returns>
    public int RunsOf(string commandName)
        => Ran.Count(name => name == commandName);

    public void Dispose()
    {
        Host.Dispose();

        if (Directory.Exists(_folder))
            Directory.Delete(_folder, true);
    }

    private CommandDescriptor CreateCommand(WorkbenchKeyBinding binding)
        => CommandDescriptor.CreateWithoutResult(binding.CommandId, CommandKind.Action, (_, _) =>
        {
            Ran.Add(binding.CommandId);

            return Task.CompletedTask;
        }).WithTitle(binding.CommandId);
}
