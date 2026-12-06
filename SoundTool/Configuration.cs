#nullable enable

using System.Drawing;
using TombLib;

namespace SoundTool
{
    public class Configuration : ConfigurationBase
    {
        public override string ConfigName { get { return "SoundToolConfiguration.xml"; } }

        public string SoundTool_ReferenceProject { get; set; } = string.Empty;
        public string SoundTool_LastCatalogPath { get; set; } = string.Empty;
        public string SoundTool_LastMainSFXSamplePath { get; set; } = string.Empty;
        public string SoundTool_LastMainSFXPath { get; set; } = "MAIN";
        public bool SoundTool_AllowMultipleInstances { get; set; } = false;

        public float UI_FormColor_Brightness { get; set; } = 100.0f;

        /// <summary>The id of the colour theme (<c>darkui.dark</c>, a bundled theme or a file of the user themes folder); <see langword="null"/> until a theme is chosen, which means Dark.</summary>
        public string? UI_ColorTheme { get; set; }

        public Point Window_FormMain_Position { get; set; } = new Point(-1);
        public Size Window_FormMain_Size { get; set; } = new Size(810, 520);
        public bool Window_FormMain_Maximized { get; set; } = false;
    }
}
