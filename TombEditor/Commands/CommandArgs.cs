using Keys = TombLib.Input.EditorKey;
using TombLib.Services;

namespace TombEditor.Commands;

public class CommandArgs
{
    public Editor Editor;
    public IWindowOwner Window;
    public Keys KeyData = Keys.None;

    public CommandArgs() { }

    public CommandArgs(IWindowOwner window, Editor editor)
    {
        Window = window;
        Editor = editor;
    }
}
