#nullable enable

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using TombIDE.Shared.Docking;
using TombLib.Utils;

namespace TombIDE.Shared
{
	public class IDEConfiguration
	{
		/* TombIDE */

		public bool Start_OpenMaximized { get; set; } = false;
		public Size Start_WindowSize { get; set; } = new Size(512, 512);
		public bool IDE_OpenMaximized { get; set; } = false;
		public Size IDE_WindowSize { get; set; } = new Size(1070, 640);

		public string? RememberedProject { get; set; }

		public List<string> PinnedProgramPaths { get; set; } = new List<string>();

		/// <summary>
		/// The id of the color theme of the studio and the other WPF windows (<c>darkui.dark</c>, <c>darkui.light</c>, <c>user.&lt;file&gt;</c> and so on, the ids of the theme catalog). Empty means the built-in Dark theme.
		/// </summary>
		public string ColorTheme { get; set; } = string.Empty;

		/// <summary>
		/// The choice "Text rendering" of the Classic theme as this shell stored it before the choice had one store for both shells (<c>IdeSettings.json</c> of the new shell, decision 171). It is read
		/// only once, to move a value that only this shell had, and is empty afterwards; nothing writes it.
		/// </summary>
		public string TextRendering { get; set; } = string.Empty;

		/* ProjectMaster */

		public bool ViewFileNames { get; set; } = true;
		public bool ViewFullFolderPaths { get; set; } = false;
		public bool LightModePreviewEnabled { get; set; } = false;
		public bool StandardAspectRatioPreviewEnabled { get; set; } = false;
		public bool PluginsPanelHidden { get; set; } = false;

		/// <summary>
		/// This can only be changed by directly modifying the .xml file
		/// </summary>
		public string ExternalLevelPrefix { get; set; } = "(Ext.) ";

		/* ScriptEditor */

		public bool UseNewIncludeMethod { get; set; } = true;
		public bool ShowCompilerLogsAfterBuild { get; set; } = true;
		public bool ReindentOnSave { get; set; } = false;

		public bool InfoBox_AlwaysOnTop { get; set; } = true;
		public bool InfoBox_CloseTabsOnClose { get; set; } = false;

		public DockPanelState CS_DockPanelState { get; set; } = DefaultLayouts.IrisScriptLayout;
		public DockPanelState GFL_DockPanelState { get; set; } = DefaultLayouts.GameFlowScriptLayout;
		public DockPanelState TRX_DockPanelState { get; set; } = DefaultLayouts.TRXLayout;
		public DockPanelState Lua_DockPanelState { get; set; } = DefaultLayouts.LuaLayout;

		public string CS_AvalonDockLayoutXml { get; set; } = string.Empty;
		public string GFL_AvalonDockLayoutXml { get; set; } = string.Empty;
		public string TRX_AvalonDockLayoutXml { get; set; } = string.Empty;
		public string Lua_AvalonDockLayoutXml { get; set; } = string.Empty;

		public string VSCodePath { get; set; } = string.Empty;
		public bool DoNotAskToInstallLuaExtension { get; set; }

		public static string DefaultPath => Path.Combine(DefaultPaths.ConfigsDirectory, "TombIDEConfiguration.xml");

		public void Save(Stream stream)
			=> XmlUtils.WriteXmlFile(stream, this);

		public void Save(string path)
		{
			if (!Directory.Exists(DefaultPaths.ConfigsDirectory))
				Directory.CreateDirectory(DefaultPaths.ConfigsDirectory);

			XmlUtils.WriteXmlFile(path, this);
		}

		public void Save()
			=> Save(DefaultPath);

		public static IDEConfiguration Load(Stream stream)
		{
			try
			{
				return XmlUtils.ReadXmlFile<IDEConfiguration>(stream);
			}
			catch (Exception)
			{
				return new IDEConfiguration();
			}
		}

		public static IDEConfiguration Load(string filePath)
		{
			try
			{
				return XmlUtils.ReadXmlFile<IDEConfiguration>(filePath);
			}
			catch (Exception)
			{
				return new IDEConfiguration();
			}
		}

		public static IDEConfiguration Load()
			=> Load(DefaultPath);
	}
}
