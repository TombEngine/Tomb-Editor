using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Rendering;
using TombLib.Workbench.Settings;

namespace TombEditor.Settings;

/// <summary>
/// What a save of the configuration into the settings did.
/// </summary>
/// <param name="Result">How the write ended; <see cref="SettingsWriteOutcome.Saved"/> when nothing had to be written.</param>
/// <param name="Written">How many settings were written or reset.</param>
/// <param name="Skipped">One sentence for each value of the configuration that the validation of its setting refuses, which was not written.</param>
public sealed record ConfigurationSaveResult(SettingsWriteResult Result, int Written, IReadOnlyList<string> Skipped);

/// <summary>
/// Forwards between the settings and the configuration object that the editor reads while it runs (its properties have the names of the elements of the old
/// configuration file): it fills the object from <see cref="ISettings"/> and writes what changed in the object back.
/// </summary>
/// <remarks>
/// <para>
/// The object is reached by reflection, by the names of <see cref="LegacyConfigurationMap"/> and of the structured values (the colors of <c>UI_ColorScheme</c>, the
/// last tools, the toolbar, the layouts and the <c>Window_Form*</c> places), so the forwarder needs no reference to the program that defines the object.
/// A property that the object does not have is listed in <see cref="MissingProperties"/> and left out.
/// </para>
/// <para>
/// A setting is written only when its value differs from what the file holds, and a value that equals the default is removed from the file, so the file holds
/// what the user changed.
/// </para>
/// </remarks>
public sealed partial class ConfigurationForwarder
{
    private readonly List<Binding> _bindings = [];
    private readonly Dictionary<string, Binding> _byId = new(StringComparer.Ordinal);
    private readonly List<string> _missing = [];
    private readonly List<Action<object>> _prepare = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigurationForwarder"/> class for a type of configuration.
    /// </summary>
    /// <param name="configurationType">The type of the configuration object.</param>
    public ConfigurationForwarder(Type configurationType)
    {
        foreach (LegacySetting setting in LegacyConfigurationMap.PlainSettings)
            BindPlain(configurationType, setting);

        BindPlain(configurationType, new LegacySetting("UI_ColorTheme", ThemeSettings.ColorTheme, NullWhenEmpty: true));
        BindColors(configurationType);
        BindTools(configurationType);
        BindToolbar(configurationType);
        BindLayouts(configurationType);
        BindWindowPlacements(configurationType);
    }

    /// <summary>
    /// Gets the settings that the forwarder fills and saves.
    /// </summary>
    public IEnumerable<SettingDescriptor> Descriptors => _bindings.Select(static binding => binding.Descriptor);

    /// <summary>
    /// Gets the properties that a setting needs and the type of the configuration does not have.
    /// </summary>
    public IReadOnlyList<string> MissingProperties => _missing;

    /// <summary>
    /// Reads every setting from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration object.</param>
    /// <returns>The value of each setting, as the settings hold it; a value can be one that the validation of its setting refuses.</returns>
    public IReadOnlyList<SettingValue> Capture(object configuration)
        => [.. _bindings.Select(binding => new SettingValue(binding.Descriptor, binding.Read(configuration)))];

    /// <summary>
    /// Fills the configuration from the effective values of the settings. A configuration that holds the shared default color scheme gets a copy of its own first.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="configuration">The configuration object.</param>
    /// <param name="ids">The ids of the settings to fill, or <see langword="null"/> for every setting.</param>
    /// <returns>The settings whose value in the configuration changed.</returns>
    public IReadOnlyList<SettingDescriptor> Apply(ISettings settings, object configuration, IEnumerable<string>? ids = null)
    {
        IEnumerable<Binding> bindings = ids is null ? _bindings : ids.Distinct(StringComparer.Ordinal).Select(id => _byId.GetValueOrDefault(id)).OfType<Binding>();
        List<SettingDescriptor> changed = [];

        foreach (Action<object> prepare in _prepare)
            prepare(configuration);

        foreach (Binding binding in bindings)
        {
            object? value = settings.GetValue(binding.Descriptor);

            if (!SettingValueComparer.AreEqual(binding.Read(configuration), value) && binding.Write(configuration, value))
                changed.Add(binding.Descriptor);
        }

        return changed;
    }

    /// <summary>
    /// Writes the values of the configuration that differ from the user file of the settings: a value that equals the default is removed from the file, and a value
    /// that the validation of its setting refuses is not written.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="configuration">The configuration object; it is read on the calling thread, before the write starts.</param>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>What was written.</returns>
    public Task<ConfigurationSaveResult> SaveAsync(ISettings settings, object configuration, CancellationToken cancellationToken = default)
        => SaveValuesAsync(settings, Capture(configuration), cancellationToken);

    /// <summary>
    /// Writes values that <see cref="Capture"/> read: a value that differs from the user file of the settings is written, a value that equals the default is removed
    /// from the file, and a value that the validation of its setting refuses is not written.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="values">The values.</param>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>What was written.</returns>
    public static async Task<ConfigurationSaveResult> SaveValuesAsync(ISettings settings, IReadOnlyList<SettingValue> values, CancellationToken cancellationToken = default)
    {
        List<SettingValue> changed = [];
        List<SettingDescriptor> reset = [];
        List<string> skipped = [];

        foreach ((SettingDescriptor descriptor, object? value) in values)
        {

            if (descriptor.ValidateValue(value) is { } reason)
            {
                skipped.Add(descriptor.Id + ": " + reason);
                continue;
            }

            bool isSet = settings.IsSet(descriptor, SettingScopes.User);

            if (SettingValueComparer.AreEqual(value, descriptor.DefaultValue))
            {
                if (isSet)
                    reset.Add(descriptor);

                continue;
            }

            if (!isSet || !SettingValueComparer.AreEqual(settings.GetStoredValue(descriptor, SettingScopes.User), value))
                changed.Add(new SettingValue(descriptor, value));
        }

        var result = new SettingsWriteResult(SettingsWriteOutcome.Saved);

        if (changed.Count > 0)
            result = await settings.SetValuesAsync(changed, SettingScopes.User, cancellationToken).ConfigureAwait(false);

        if (result.Succeeded && reset.Count > 0)
            result = await settings.ResetValuesAsync(reset, SettingScopes.User, cancellationToken).ConfigureAwait(false);

        return new ConfigurationSaveResult(result, changed.Count + reset.Count, skipped);
    }

    [GeneratedRegex(@"^Window_Form(?<window>\w+?)_Position$", RegexOptions.CultureInvariant)]
    private static partial Regex WindowPositionPattern();

    private void Add(Binding binding)
    {
        _bindings.Add(binding);
        _byId[binding.Descriptor.Id] = binding;
    }

    private PropertyInfo? Property(Type type, string name, Type? expectedType = null)
    {
        PropertyInfo? property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);

        if (property is null || !property.CanRead || !property.CanWrite || (expectedType is not null && !expectedType.IsAssignableFrom(property.PropertyType)))
        {
            _missing.Add(name);

            return null;
        }

        return property;
    }

    private void BindPlain(Type type, LegacySetting setting)
    {
        if (Property(type, setting.Property, setting.Descriptor.ValueType) is not { } property)
            return;

        Add(new Binding(
            setting.Descriptor,
            configuration => property.GetValue(configuration) is { } value ? value : setting.NullWhenEmpty ? string.Empty : null,
            (configuration, value) =>
            {
                property.SetValue(configuration, setting.NullWhenEmpty && value is "" ? null : value);

                return true;
            }));
    }

    private void BindColors(Type type)
    {
        if (Property(type, "UI_ColorScheme", typeof(ColorScheme)) is not { } property)
            return;

        // A new configuration holds the shared default scheme (ColorScheme.Default), which a change of a color must not reach, so the configuration gets a copy of its own.
        ColorScheme GetScheme(object configuration)
        {
            if (property.GetValue(configuration) is ColorScheme scheme && !ReferenceEquals(scheme, ColorScheme.Default))
                return scheme;

            ColorScheme own = ColorSchemeFields.Copy(property.GetValue(configuration) as ColorScheme ?? ColorScheme.Default);
            property.SetValue(configuration, own);

            return own;
        }

        _prepare.Add(configuration => GetScheme(configuration));

        foreach (ViewColor color in ThemeSettings.ViewColors)
        {
            Add(new Binding(
                color.Descriptor,
                configuration => ColorText.Format(property.GetValue(configuration) is ColorScheme scheme ? ColorSchemeFields.Get(scheme, color.FieldName) : ColorSchemeFields.Get(ColorScheme.Default, color.FieldName)),
                (configuration, value) =>
                {
                    if (!ColorText.TryParse(value as string, out Vector4 parsed))
                        return false;

                    ColorSchemeFields.Set(GetScheme(configuration), color.FieldName, parsed);

                    return true;
                }));
        }

        Add(new Binding(
            UiStateSettings.ColorPickerCustomColors,
            configuration => LegacyConfigurationReader.CustomColors(property.GetValue(configuration) is ColorScheme { CustomColors: { } slots } ? [.. slots.Select(LegacyConfigurationReader.CustomColorText)] : []),
            (configuration, value) =>
            {
                if (value is not IReadOnlyList<string> slots)
                    return false;

                // A new scheme has sixteen empty slots, which is what the empty list stands for.
                GetScheme(configuration).CustomColors = slots.Count == 0
                    ? new Vector4[16]
                    : [.. slots.Select(static slot => ColorText.TryParse(slot, out Vector4 color) ? color : Vector4.Zero)];

                return true;
            }));
    }

    private void BindTools(Type type)
    {
        foreach ((string name, SettingDescriptor<ToolState> descriptor) in new[]
        {
            ("UI_LastGeometryTool", UiStateSettings.LastGeometryTool),
            ("UI_LastTexturingTool", UiStateSettings.LastTexturingTool),
            ("UI_LastObjectPlacementTool", UiStateSettings.LastObjectPlacementTool)
        })
        {
            if (Property(type, name, typeof(EditorTool)) is not { } property)
                continue;

            Add(new Binding(
                descriptor,
                configuration => property.GetValue(configuration) is EditorTool tool ? ToolState.From(tool) : descriptor.Default,
                (configuration, value) =>
                {
                    if (value is not ToolState state)
                        return false;

                    property.SetValue(configuration, state.ToTool());

                    return true;
                }));
        }
    }

    private void BindToolbar(Type type)
    {
        if (Property(type, "UI_ToolbarButtons", typeof(string[])) is not { } property)
            return;

        Add(new Binding(
            UiStateSettings.ToolbarButtons,
            configuration => property.GetValue(configuration) is string[] buttons ? buttons : Array.Empty<string>(),
            (configuration, value) =>
            {
                if (value is not IReadOnlyList<string> buttons)
                    return false;

                property.SetValue(configuration, buttons.ToArray());

                return true;
            }));
    }

    private void BindLayouts(Type type)
    {
        if (Property(type, "Window_Layout") is { } current && LayoutAccess.TryCreate(current.PropertyType, _missing) is { } currentAccess)
        {
            Add(new Binding(
                UiStateSettings.CurrentLayout,
                configuration => current.GetValue(configuration) is { } layout ? currentAccess.Read(layout) : LayoutState.Default,
                (configuration, value) =>
                {
                    if (value is not LayoutState state)
                        return false;

                    current.SetValue(configuration, currentAccess.Create(state));

                    return true;
                }));
        }

        if (Property(type, "Window_CustomLayouts", typeof(IList)) is { } saved
            && saved.PropertyType.IsGenericType
            && LayoutAccess.TryCreate(saved.PropertyType.GetGenericArguments()[0], _missing) is { } savedAccess)
        {
            Add(new Binding(
                UiStateSettings.SavedLayouts,
                configuration => saved.GetValue(configuration) is IList layouts ? layouts.Cast<object>().Select(savedAccess.Read).ToArray() : Array.Empty<LayoutState>(),
                (configuration, value) =>
                {
                    if (value is not IReadOnlyList<LayoutState> states || Activator.CreateInstance(saved.PropertyType) is not IList layouts)
                        return false;

                    foreach (LayoutState state in states)
                        layouts.Add(savedAccess.Create(state));

                    saved.SetValue(configuration, layouts);

                    return true;
                }));
        }
    }

    private void BindWindowPlacements(Type type)
    {
        var windows = new SortedDictionary<string, (PropertyInfo Position, PropertyInfo Size, PropertyInfo Maximized)>(StringComparer.Ordinal);

        foreach (PropertyInfo position in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (WindowPositionPattern().Match(position.Name) is not { Success: true } match || position.PropertyType != typeof(Point))
                continue;

            string window = match.Groups["window"].Value;

            if (Property(type, "Window_Form" + window + "_Size", typeof(Size)) is { } size && Property(type, "Window_Form" + window + "_Maximized", typeof(bool)) is { } maximized)
                windows[window] = (position, size, maximized);
        }

        if (windows.Count == 0)
        {
            _missing.Add("Window_Form*_Position");

            return;
        }

        Add(new Binding(
            UiStateSettings.WindowPlacements,
            configuration =>
            {
                var placements = new Dictionary<string, WindowPlacement>(StringComparer.Ordinal);

                foreach ((string window, (PropertyInfo position, PropertyInfo size, PropertyInfo maximized)) in windows)
                {
                    Point point = position.GetValue(configuration) is Point stored ? stored : new Point(-1);
                    Size extent = size.GetValue(configuration) is Size storedSize ? storedSize : Size.Empty;
                    bool isNeverMoved = point is { X: -1, Y: -1 };

                    placements[window] = new WindowPlacement(isNeverMoved ? null : point.X, isNeverMoved ? null : point.Y, extent.Width, extent.Height, maximized.GetValue(configuration) is true);
                }

                return placements;
            },
            (configuration, value) =>
            {
                if (value is not IReadOnlyDictionary<string, WindowPlacement> placements)
                    return false;

                bool changed = false;

                foreach ((string window, WindowPlacement placement) in placements)
                {
                    if (!windows.TryGetValue(window, out var properties))
                        continue;

                    var point = new Point(placement.X ?? -1, placement.Y ?? -1);
                    var extent = new Size(placement.Width, placement.Height);

                    changed |= SetIfDifferent(properties.Position, configuration, point);
                    changed |= SetIfDifferent(properties.Size, configuration, extent);
                    changed |= SetIfDifferent(properties.Maximized, configuration, placement.IsMaximized);
                }

                return changed;
            }));

        static bool SetIfDifferent(PropertyInfo property, object configuration, object value)
        {
            if (Equals(property.GetValue(configuration), value))
                return false;

            property.SetValue(configuration, value);

            return true;
        }
    }

    // How a setting reads its value from the configuration and writes it back; the write tells whether it changed the configuration.
    private sealed record Binding(SettingDescriptor Descriptor, Func<object, object?> Read, Func<object, object?, bool> Write);

    // Reads and makes the layout objects of the configuration by the names of their properties.
    private sealed class LayoutAccess
    {
        private readonly Type _type;
        private readonly PropertyInfo _name;
        private readonly PropertyInfo _dockState;
        private readonly PropertyInfo _toolbox;
        private readonly PropertyInfo _objectBrushToolbox;
        private readonly PropertyInfo _showToolbox;
        private readonly PropertyInfo _showStats;
        private readonly PropertyInfo _showFlybyTimeline;

        private LayoutAccess(Type type, PropertyInfo[] properties)
        {
            _type = type;
            (_name, _dockState, _toolbox, _objectBrushToolbox, _showToolbox, _showStats, _showFlybyTimeline) =
                (properties[0], properties[1], properties[2], properties[3], properties[4], properties[5], properties[6]);
        }

        public static LayoutAccess? TryCreate(Type type, List<string> missing)
        {
            (string Name, Type Type)[] parts =
            [
                ("Name", typeof(string)), ("AvalonDockState", typeof(string)), ("ToolboxPosition", typeof(Point)), ("ObjectBrushToolboxPosition", typeof(Point)),
                ("ShowToolbox", typeof(bool)), ("ShowStats", typeof(bool)), ("ShowFlybyTimeline", typeof(bool))
            ];

            PropertyInfo?[] properties = [.. parts.Select(part => type.GetProperty(part.Name) is { CanRead: true, CanWrite: true } property && property.PropertyType == part.Type ? property : null)];
            string[] absent = [.. parts.Where((_, index) => properties[index] is null).Select(part => type.Name + "." + part.Name)];

            if (absent.Length > 0 || type.GetConstructor(Type.EmptyTypes) is null)
            {
                missing.AddRange(absent.Length > 0 ? absent : [type.Name + "()"]);

                return null;
            }

            return new LayoutAccess(type, [.. properties.OfType<PropertyInfo>()]);
        }

        public LayoutState Read(object layout)
            => new(
                _name.GetValue(layout) as string ?? string.Empty,
                _dockState.GetValue(layout) as string ?? string.Empty,
                ToPixelPoint(_toolbox.GetValue(layout)),
                ToPixelPoint(_objectBrushToolbox.GetValue(layout)),
                _showToolbox.GetValue(layout) is true,
                _showStats.GetValue(layout) is true,
                _showFlybyTimeline.GetValue(layout) is true);

        public object Create(LayoutState state)
        {
            object layout = Activator.CreateInstance(_type) ?? throw new InvalidOperationException("The layout type " + _type.Name + " cannot be made.");

            _name.SetValue(layout, state.Name);
            _dockState.SetValue(layout, state.DockState);
            _toolbox.SetValue(layout, new Point(state.ToolboxPosition.X, state.ToolboxPosition.Y));
            _objectBrushToolbox.SetValue(layout, new Point(state.ObjectBrushToolboxPosition.X, state.ObjectBrushToolboxPosition.Y));
            _showToolbox.SetValue(layout, state.ShowToolbox);
            _showStats.SetValue(layout, state.ShowStats);
            _showFlybyTimeline.SetValue(layout, state.ShowFlybyTimeline);

            return layout;
        }

        private static PixelPoint ToPixelPoint(object? value)
            => value is Point point ? new PixelPoint(point.X, point.Y) : default;
    }
}
