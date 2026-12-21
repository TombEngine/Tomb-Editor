using System;

namespace TombEditor.Commands;

public class CommandObj
{
    public string Name { get; set; }
    public string FriendlyName { get; set; }
    public Action<CommandArgs> Execute { get; set; }
    public CommandType Type { get; set; }
}
