#nullable enable

using System.Drawing;
using TombLib;
using TombLib.Theming.Wpf;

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

        /// <summary>The UI brightness of the earlier versions in percent, read once by <see cref="MigrateLegacyBrightness"/> and never written back.</summary>
        public string? UI_FormColor_Brightness { get; set; }

        /// <summary>The id of the colour theme (<c>darkui.dark</c>, a bundled theme or a file of the user themes folder); <see langword="null"/> until a theme is chosen, which means Dark.</summary>
        public string? UI_ColorTheme { get; set; }

        public Point Window_FormMain_Position { get; set; } = new Point(-1);
        public Size Window_FormMain_Size { get; set; } = new Size(810, 520);
        public bool Window_FormMain_Maximized { get; set; } = false;

        /// <summary>
        /// Turns the legacy <see cref="UI_FormColor_Brightness"/> into a theme (75 percent or less on Dark becomes Black) and clears it, so the next save drops the element.
        /// </summary>
        public void MigrateLegacyBrightness()
        {
            UI_ColorTheme = LegacyThemeMigration.FromDarkBrightness(UI_ColorTheme, UI_FormColor_Brightness);
            UI_FormColor_Brightness = null;
        }
    }
}
