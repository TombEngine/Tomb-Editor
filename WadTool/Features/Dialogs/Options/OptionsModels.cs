#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Controls.FileTypes;
using TombLib.WPF.Theming;

namespace WadTool.Features.Dialogs.Options
{
    /// <summary>
    /// The kind of editor an <see cref="OptionItem"/> is rendered with (checkbox / numeric / text /
    /// combo / color / theme picker).
    /// </summary>
    public enum OptionKind
    {
        Bool,
        Number,
        Text,
        Combo,
        Color,

        /// <summary>The shared color theme picker; it is not read from or written to a <see cref="Configuration"/> property by reflection.</summary>
        ThemePicker,

        /// <summary>The page of the file types of the suite; it is not read from or written to a <see cref="Configuration"/> property by reflection.</summary>
        FileTypes,
        /// <summary>The AI agents of WadTool, which live in the agent settings of the suite and not in a <see cref="Configuration"/> property.</summary>
        Agents
    }

    /// <summary>
    /// A single configurable option. <see cref="ConfigName"/> is the <see cref="Configuration"/>
    /// property name the value is read from / written to by reflection.
    /// </summary>
    public partial class OptionItem : ObservableObject
    {
        public string ConfigName { get; init; } = string.Empty;
        public OptionKind Kind { get; init; }
        public string Label { get; init; } = string.Empty;
        public string? Suffix { get; init; }

        /// <summary>The picker that a <see cref="OptionKind.ThemePicker"/> row shows.</summary>
        public ThemePickerViewModel? Picker { get; init; }

        /// <summary>The page that a <see cref="OptionKind.FileTypes"/> row shows.</summary>
        public FileTypesViewModel? FileTypes { get; init; }

        /// <summary>The agent settings that a <see cref="OptionKind.Agents"/> row shows.</summary>
        public AgentToolOptionsViewModel? Agents { get; init; }

        // Numeric metadata.
        public double Minimum { get; init; }
        public double Maximum { get; init; } = 1_000_000;
        public double Increment { get; init; } = 1;
        public int DecimalPlaces { get; init; }

        // Combo items.
        public IReadOnlyList<object>? Items { get; init; }

        /// <summary>The live value bound to the editor control (bool, double, string, combo item or Color).</summary>
        [ObservableProperty] private object? _value;

        [ObservableProperty] private bool _isVisible = true;

        /// <summary>Whether the editor of the row can be changed; the brightness row is disabled while the shown theme is not Dark.</summary>
        [ObservableProperty] private bool _isEnabled = true;
    }

    public partial class OptionGroup : ObservableObject
    {
        public string Header { get; init; } = string.Empty;
        public List<OptionItem> Items { get; } = new();

        [ObservableProperty] private bool _isVisible = true;
    }

    public partial class OptionTab : ObservableObject
    {
        public string Header { get; init; } = string.Empty;
        public List<OptionGroup> Groups { get; } = new();

        public IEnumerable<OptionItem> AllItems => Groups.SelectMany(g => g.Items);

        [ObservableProperty] private bool _isVisible = true;
    }
}
