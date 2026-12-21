#nullable enable

namespace TombEditor.Services;

/// <summary>
/// The configuration of the editor: an object that <c>ConfigurationSettingsBridge</c> fills from the settings (<see cref="TombLib.Workbench.Settings.ISettings"/>) and
/// saves back into them.
/// </summary>
public interface IEditorConfiguration
{
    /// <summary>Gets the configuration. It stays the same object for the whole run: a change is applied to its properties.</summary>
    Configuration Configuration { get; }
}
