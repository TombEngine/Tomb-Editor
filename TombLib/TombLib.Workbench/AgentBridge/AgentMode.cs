namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// How much an agent may do in a tool without asking the user, once the master switch of the tool is on. Queries only read, so they never ask in any mode.
/// </summary>
public enum AgentMode
{
    /// <summary>
    /// The recommended mode, and the mode of a switch that was just turned on: queries and the edits that Auto allows run without a question, which by default are the edits
    /// the user reviews or can undo. Commands that save the user's work or cannot be undone ask, and the commands that the tool keeps for Full control, such as undo and redo
    /// of the user's steps, are out of reach.
    /// </summary>
    Auto = 0,

    /// <summary>Queries run without a question; every edit asks the user first. The commands that the tool keeps for Full control are out of reach.</summary>
    AskBeforeEveryEdit = 1,

    /// <summary>
    /// Nothing asks: every command of the tool runs, including the ones that Auto asks about, such as saving and deleting, and the ones that the tool keeps for Full control.
    /// Only Tomb Editor keeps commands for it (undo and redo of any step, the user's included); WadTool and SoundTool offer no undo or redo to an agent in any mode.
    /// </summary>
    FullControl = 2
}
