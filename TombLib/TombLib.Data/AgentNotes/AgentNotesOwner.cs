#nullable enable

namespace TombLib.AgentNotes;

/// <summary>What the notes for agents are about.</summary>
public enum AgentNotesOwner
{
    /// <summary>One level: the file is beside the level file.</summary>
    Level,

    /// <summary>A TombIDE project: the file is beside the project file.</summary>
    Project
}
