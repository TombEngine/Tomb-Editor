#nullable enable

using System.ComponentModel;
using System.Text.Json.Serialization;
using WadTool.Documents;
using WadTool.Sessions;

namespace WadTool.Commands;

/// <summary>
/// The answer of a command that changes the destination wad. Tomb Editor and the level compiler read the file of the wad, so the answer says when the change is not in the file yet.
/// </summary>
public abstract record WadEditAnswer
{
    private const string NotSavedText = "Not in the file yet, which Tomb Editor reads: run wad.save when you are done.";

    /// <summary>Gets what to do before another program sees the change, or <see langword="null"/> (then left out of the answer) when the file holds it.</summary>
    [Description("Says that the file of the wad does not hold the change yet; left out when it does, and by the commands that only read.")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NotSaved { get; init; }

    /// <summary>Adds to the answer of a command whether the destination wad has to be saved. An answer of another kind stays as it is.</summary>
    /// <typeparam name="TResult">The answer.</typeparam>
    /// <param name="answer">The answer of the command, which has run.</param>
    /// <param name="workspace">The open wads.</param>
    /// <returns>The answer to give.</returns>
    public static TResult Complete<TResult>(TResult answer, IWadWorkspace workspace)
        => answer is WadEditAnswer edit && workspace.Destination is { } destination && WadDocumentState.Of(destination).HasUnsavedChanges
            && edit with { NotSaved = NotSavedText } is TResult completed
            ? completed
            : answer;
}
