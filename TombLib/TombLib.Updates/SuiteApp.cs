using System.Collections.Generic;
using System.Globalization;

namespace TombLib.Updates;

/// <summary>
/// A shipped executable of the suite: its file name and the names it answers a request to close under.
/// </summary>
/// <param name="ExecutableName">The file name of the executable in the install folder, such as <c>TombEditor.exe</c>.</param>
/// <param name="DisplayName">The name the user knows the tool by, such as <c>Tomb Editor</c>.</param>
/// <param name="CloseName">The first name of its request to close (<see cref="SuiteCloseSlot"/>); a second instance answers under <c>&lt;name&gt;-2</c>.</param>
/// <param name="AppUserModelId">
/// The taskbar identity of the tool, which its process and its shortcut carry so its windows group under its own taskbar button, or
/// <see langword="null"/> for the identity Velopack gives the main executable and its shortcuts.
/// </param>
public sealed record SuiteApp(string ExecutableName, string DisplayName, string CloseName, string? AppUserModelId)
{
    /// <summary>The most instances of one tool that answer a request to close; a further instance runs without answering.</summary>
    public const int MaxInstances = 8;

    /// <summary>Gets Tomb Editor, the main executable of the package.</summary>
    public static SuiteApp TombEditor { get; } = new("TombEditor.exe", "Tomb Editor", "suite-tombeditor", null);

    /// <summary>Gets WadTool.</summary>
    public static SuiteApp WadTool { get; } = new("WadTool.exe", "WadTool", "suite-wadtool", "TombEngine.TombEditor.WadTool");

    /// <summary>Gets SoundTool.</summary>
    public static SuiteApp SoundTool { get; } = new("SoundTool.exe", "SoundTool", "suite-soundtool", "TombEngine.TombEditor.SoundTool");

    /// <summary>Gets TombIDE, the WPF one that the suite ships.</summary>
    public static SuiteApp TombIDE { get; } = new("TombIDE.Wpf.exe", "TombIDE", "suite-tombide", "TombEngine.TombEditor.TombIDE");

    /// <summary>Gets every shipped executable that runs a window.</summary>
    public static IReadOnlyList<SuiteApp> All { get; } = [TombEditor, WadTool, SoundTool, TombIDE];

    /// <summary>
    /// Gets the names of the request to close of every instance of the tool, in the order instances take them.
    /// </summary>
    /// <returns><see cref="CloseName"/>, then <c>&lt;name&gt;-2</c> to <c>&lt;name&gt;-8</c>.</returns>
    public IEnumerable<string> GetCloseNames()
    {
        yield return CloseName;

        for (int instance = 2; instance <= MaxInstances; instance++)
            yield return CloseName + "-" + instance.ToString(CultureInfo.InvariantCulture);
    }
}
