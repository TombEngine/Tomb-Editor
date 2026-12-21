using System.IO;
using System.Xml.Serialization;
using TombLib.Utils;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// The part of the old XML configuration of the editor that the tests of the hotkeys read and write: the root element <c>Configuration</c>, one plain setting and the
/// element <c>UI_Hotkeys</c>, which <see cref="HotkeySets"/> reads and writes as the configuration did.
/// </summary>
[XmlRoot("Configuration")]
public sealed class HotkeyConfigurationXml
{
    public bool Editor_AllowMultipleInstances { get; set; }

    public HotkeySets UI_Hotkeys { get; set; } = new HotkeySets();

    /// <summary>Reads the configuration from a stream.</summary>
    /// <param name="stream">The stream.</param>
    /// <returns>The configuration.</returns>
    public static HotkeyConfigurationXml Load(Stream stream)
        => XmlUtils.ReadXmlFile<HotkeyConfigurationXml>(stream);

    /// <summary>Writes the configuration into a stream.</summary>
    /// <param name="stream">The stream.</param>
    public void Save(Stream stream)
        => XmlUtils.WriteXmlFile(stream, this);
}
