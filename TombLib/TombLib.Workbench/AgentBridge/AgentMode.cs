namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// How much an agent may do in a tool without asking the user, once the master switch of the tool is on. Queries only read, so they never ask in any mode.
/// </summary>
public enum AgentMode
{
    /// <summary>
    /// The recommended mode, and the mode of a switch that was just turned on: queries and the edits that Auto allows run without a question, which by default are the edits
    /// the user reviews or can undo. Commands that write files or cannot be undone, and anything that touches the user's own steps, ask.
    /// </summary>
    Auto = 0,

    /// <summary>Queries run without a question; every edit asks the user first.</summary>
    AskBeforeEveryEdit = 1,

    /// <summary>Nothing asks: every listed command runs, including the ones that Auto asks about, such as undo and redo of the user's steps, saving and deleting.</summary>
    FullControl = 2
}
