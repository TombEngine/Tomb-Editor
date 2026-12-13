#nullable enable

using System;
using System.IO;
using TombIDE.Core.Hosting;
using TombIDE.Core.Settings;
using TombIDE.Shared;
using TombLib.Theming.Wpf;

namespace TombIDE.Hosting
{
	/// <summary>
	/// Opens the store of the choice "Text rendering" for this shell. The choice lives in <c>IdeSettings.json</c> of the configuration folder of the new shell, which both shells read and write, so Classic
	/// looks the same in both (decision 171). The field of the old configuration (<c>TombIDEConfiguration.xml</c>) is read only to move a value that only this shell had, once.
	/// </summary>
	internal static class SharedTextRendering
	{
		/// <summary>
		/// Opens the store, moving the choice of the old configuration into it when the settings hold none, and clears the old field once the settings hold the choice.
		/// </summary>
		/// <param name="configuration">The configuration of this shell; its field <see cref="IDEConfiguration.TextRendering"/> is cleared when the choice has moved.</param>
		/// <returns>The store of the application.</returns>
		public static ITextRenderingStore Open(IDEConfiguration configuration)
		{
			var settings = new IdeSettingsStore(ResolveConfigDirectory());
			string? legacyName = ReadLegacyName(configuration);
			var setting = TextRenderingSetting.ReadAtStartup(settings, legacyName);

			// A choice that moved, or that was never more than the default, is not read from the old field again.
			if (!string.IsNullOrEmpty(configuration.TextRendering) && (setting.SettledLegacy || legacyName is null))
				ClearLegacy(configuration);

			return TextRenderingStore.FromDelegates(
				() => TextRenderingStore.Parse(setting.Name),
				async (choice, cancellationToken) => await setting.SaveAsync(choice.ToString(), cancellationToken).ConfigureAwait(true));
		}

		// The old field names a choice only when it is one that differs from the default, which the settings hold implicitly.
		private static string? ReadLegacyName(IDEConfiguration configuration)
		{
			TextRenderingChoice choice = TextRenderingStore.Parse(configuration.TextRendering);

			return choice == TextRenderingChoice.Aliased ? null : choice.ToString();
		}

		private static void ClearLegacy(IDEConfiguration configuration)
		{
			configuration.TextRendering = string.Empty;

			try
			{
				configuration.Save();
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				// The field is empty in memory, and the configuration is saved again at exit.
			}
		}

		// The folder is the one of the new shell (the variable TOMBIDE_WPF_CONFIG_DIR names another one for both); a variable that names the folder of this shell is not honored.
		private static string ResolveConfigDirectory()
		{
			string folder;

			try
			{
				folder = ConfigFolder.Resolve(null, AppContext.BaseDirectory);
			}
			catch (ConfigFolderException)
			{
				folder = ConfigFolder.DefaultFolder();
			}

			try
			{
				_ = Directory.CreateDirectory(folder);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				// The settings are then read as defaults, and a choice that is made later reports that it cannot be stored.
			}

			return folder;
		}
	}
}
