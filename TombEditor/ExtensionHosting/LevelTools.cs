#nullable enable

using System;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.Modes;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Makes the commands that choose the tools of the extensions, and knows them again.
/// </summary>
/// <param name="modes">The mode and the tool of the editor.</param>
/// <param name="text">The texts of the program, or <see langword="null"/> for the ones of the current language.</param>
internal sealed class LevelTools(IModeService modes, ILocalizationService? text = null)
{
    private readonly ILocalizationService _text = text ?? new LocalizationService();

    /// <summary>Gets the tools as an extension knows them.</summary>
    /// <param name="extension">The name of the extension, which the user sees.</param>
    /// <returns>What makes the commands.</returns>
    public ILevelTools For(string extension)
        => new ExtensionTools(this, extension);

    /// <summary>Tells whether a command of an extension chooses a tool.</summary>
    /// <param name="command">The command.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public static bool IsTool(ExtensionCommand command)
        => command.RunAsync.Target is Choice;

    private sealed class ExtensionTools(LevelTools tools, string extension) : ILevelTools
    {
        public ExtensionCommand CreateCommand(LevelTool tool)
        {
            ArgumentNullException.ThrowIfNull(tool);
            ArgumentNullException.ThrowIfNull(tool.WorkAsync);

            if ((tool.Targets & (ToolTargets.Sectors | ToolTargets.Objects)) == ToolTargets.None)
                throw new ArgumentException($"The tool '{tool.Name}' works on nothing.", nameof(tool));

            var choice = new Choice(tools, new ExtensionTool(extension, tool));

            return new ExtensionCommand(tool.Name, tool.Title, choice.ChooseAsync)
            {
                Description = tool.Description,
                Icon = tool.Icon,
                IsChecked = choice.IsChosen,
                Unavailable = tools.GetObstacle
            };
        }
    }

    private string? GetObstacle()
        => modes.Mode == EditorMode.Map2D ? _text["~TombEditor.ExtensionTools.NotOnMap"] : null;

    private void Choose(ExtensionTool tool)
    {
        EditorTool current = modes.Tool;

        if (GetObstacle() is null)
            modes.SelectTool(new EditorTool { Tool = EditorToolType.Selection, TextureUVFixer = current.TextureUVFixer, GridSize = current.GridSize, ExtensionTool = tool });
    }

    private bool IsChosen(ExtensionTool tool)
        => modes.Tool.ExtensionTool == tool;

    // A command that the extension changes keeps its method, so it is known by the object of it.
    private sealed class Choice(LevelTools tools, ExtensionTool tool)
    {
        public Task ChooseAsync(CommandRun run)
        {
            tools.Choose(tool);

            return Task.CompletedTask;
        }

        public bool IsChosen()
            => tools.IsChosen(tool);
    }
}
