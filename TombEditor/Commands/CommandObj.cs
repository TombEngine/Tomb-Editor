#nullable enable

using System;

namespace TombEditor.Commands;

public class CommandObj
{
    public required string Name { get; set; }
    public required string FriendlyName { get; set; }
    public required Action<CommandArgs> Execute { get; set; }
    public CommandType Type { get; set; }
}
