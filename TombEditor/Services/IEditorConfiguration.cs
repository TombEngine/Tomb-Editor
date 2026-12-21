#nullable enable

namespace TombEditor.Services;

/// <summary>
/// The configuration of the editor: an object that <c>ConfigurationSettingsBridge</c> fills from the settings (<see cref="TombLib.Workbench.Settings.ISettings"/>) and
/// saves back into them.
/// </summary>
public interface IEditorConfiguration
{
    /// <summary>Gets or sets the configuration; a new one raises the change of the configuration.</summary>
    Configuration Configuration { get; set; }
}
