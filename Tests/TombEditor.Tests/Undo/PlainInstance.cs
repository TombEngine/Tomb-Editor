using TombLib.Utils;

namespace TombEditor.Tests.Undo;

/// <summary>An undo instance that a test fills in as it needs, for the cases that the cell does not make: a redo instance that throws, or that has no way back.</summary>
internal sealed class PlainInstance : UndoRedoInstance;
