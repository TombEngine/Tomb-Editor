#nullable enable

namespace TombEditor.Services;

/// <summary>
/// The configuration of the editor. It is the XML configuration until the settings move to their own store.
/// </summary>
public interface IEditorConfiguration
{
    /// <summary>Gets or sets the configuration; a new one raises the change of the configuration.</summary>
    Configuration Configuration { get; set; }
}
