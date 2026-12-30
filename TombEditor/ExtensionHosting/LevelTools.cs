#nullable enable

using System;
using System.Collections.Concurrent;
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
    // More than the sectors of the largest room.
    private const int MaxPatchSize = 256;

    private readonly ILocalizationService _text = text ?? new LocalizationService();

    /// <summary>Gets the tools as an extension knows them.</summary>
    /// <param name="extensionId">The id of the extension.</param>
    /// <param name="extension">The name of the extension, which the user sees.</param>
    /// <returns>What makes the commands.</returns>
    public ILevelTools For(string extensionId, string extension)
        => new ExtensionTools(this, extensionId, extension);

    /// <summary>Tells whether a command of an extension chooses a tool.</summary>
    /// <param name="command">The command.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public static bool IsTool(ExtensionCommand command)
        => command.RunAsync.Target is Choice;

    private sealed class ExtensionTools(LevelTools tools, string extensionId, string extension) : ILevelTools
    {
        private readonly ConcurrentDictionary<string, ExtensionTool> _tools = new(StringComparer.Ordinal);

        public ExtensionCommand CreateCommand(LevelTool tool)
        {
            ArgumentNullException.ThrowIfNull(tool);
            ArgumentNullException.ThrowIfNull(tool.WorkAsync);

            if ((tool.Targets & (ToolTargets.Sectors | ToolTargets.Objects | ToolTargets.AddedFaces)) == ToolTargets.None)
                throw new ArgumentException($"The tool '{tool.Name}' works on nothing.", nameof(tool));

            CheckShape(tool, tool.Shape);

            var added = new ExtensionTool(extensionId, extension, tool);
            var choice = new Choice(tools, added);

            _tools[tool.Name] = added;

            return new ExtensionCommand(tool.Name, tool.Title, choice.ChooseAsync)
            {
                Description = tool.Description,
                Icon = tool.Icon,
                IsChecked = choice.IsChosen,
                Unavailable = tools.GetObstacle
            };
        }

        public void SetShape(string name, ToolShape? shape)
        {
            ArgumentNullException.ThrowIfNull(name);

            if (!_tools.TryGetValue(name, out ExtensionTool? tool))
                throw new ArgumentException($"There is no tool '{name}'.", nameof(name));

            CheckShape(tool.Tool, shape);
            tool.Shape = shape;
        }

        private static void CheckShape(LevelTool tool, ToolShape? shape)
        {
            if (shape is null)
                return;

            if (tool.Targets != ToolTargets.Sectors)
                throw new ArgumentException($"The tool '{tool.Name}' has a shape, so it can only work on sectors.", nameof(tool));

            switch (shape)
            {
                case SectorPatch when tool.AllRooms:
                    throw new ArgumentException($"The tool '{tool.Name}' has a patch of sectors, so it can only work in the selected room.", nameof(tool));

                case SectorPatch patch when patch.Width is < 1 or > MaxPatchSize || patch.Length is < 1 or > MaxPatchSize:
                    throw new ArgumentException($"A patch is 1 to {MaxPatchSize} sectors wide and long.", nameof(shape));

                case FloorBrush brush when !(brush.Radius > 0.0f && float.IsFinite(brush.Radius)):
                    throw new ArgumentException("The radius of a brush is above 0.", nameof(shape));
            }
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
