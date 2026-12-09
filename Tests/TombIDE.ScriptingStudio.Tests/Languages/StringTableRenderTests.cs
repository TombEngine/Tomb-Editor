using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.EditorGroups;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The string table editor and the code view of its file drawn in Dark, Light and Classic (owner feedback round 6, F83 and F84), for a person to look at. The folder is the one of the
/// <c>R6C_RENDER_DIR</c> environment variable, or the render folder of the theme tests.
/// </summary>
[TestClass]
public class StringTableRenderTests
{
	private const string English = "; header comment\r\n[Strings]\r\nOne\r\nTwo ; keep me\r\nThree\r\n\r\n[PSXStrings]\r\nFour\r\nFive\r\n[PCStrings]\r\nSix\r\n[ExtraNG]\r\n0: Zero\r\n1: One\r\n2: Two\r\n";

	private static Task<StudioHarness> StartAsync(bool show)
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), English);
			},
			show: show);

	[TestMethod]
	[DataRow(Theme.Dark, "Dark")]
	[DataRow(Theme.Light, "Light")]
	[DataRow(Theme.WinRoomEdit, "Classic")]
	public void TheStringTable_IsDrawnInEveryPalette(Theme theme, string name) => WpfTestHost.RunAsync(async () =>
	{
		try
		{
			ThemeManager.Apply(theme);

			await using StudioHarness studio = await StartAsync(show: false);

			var documents = studio.Services.GetRequiredService<DocumentSession>();
			EditorTab tab = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "English.txt")) ?? throw new InvalidOperationException("The file did not open.");
			var table = (StringTableEditor)(DocumentSession.EditorOf(tab) ?? throw new InvalidOperationException("The tab has no editor."));

			// A second view of the same model, in a window of its own, because the one of the tab belongs to the dock.
			var view = new StringTableEditorView(table.ViewModel);
			var window = new Window { Content = view, Width = 640, Height = 300, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			window.Show();

			try
			{
				table.ViewModel.SelectedSection = table.ViewModel.Sections[1];
				WpfTestHost.Flush();
				window.UpdateLayout();

				Save(Render(view, 640, 300), $"strings-editor-{name}");
			}
			finally
			{
				window.Close();
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});

	[TestMethod]
	[DataRow(Theme.Dark, "Dark")]
	[DataRow(Theme.Light, "Light")]
	[DataRow(Theme.WinRoomEdit, "Classic")]
	public void TheCodeViewOfALanguageFile_ShowsTheWayBackToTheDesigner(Theme theme, string name) => WpfTestHost.RunAsync(async () =>
	{
		try
		{
			ThemeManager.Apply(theme);

			await using StudioHarness studio = await StartAsync(show: true);

			var documents = studio.Services.GetRequiredService<DocumentSession>();
			EditorTab tab = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "English.txt"), editorId: TextStudioEditor.Id) ?? throw new InvalidOperationException("The file did not open.");
			var host = (FrameworkElement)(DocumentSession.EditorOf(tab) ?? throw new InvalidOperationException("The tab has no editor.")).Element;

			WpfTestHost.Flush();
			host.UpdateLayout();

			// The top of the editor in place: the strip, then the text.
			BitmapSource full = Render(host, host.ActualWidth, host.ActualHeight);

			Save(new CroppedBitmap(full, new Int32Rect(0, 0, full.PixelWidth, Math.Min(full.PixelHeight, 160))), $"code-view-{name}");
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});

	private static BitmapSource Render(FrameworkElement element, double width, double height)
	{
		var bitmap = new RenderTargetBitmap((int)width, (int)height, 96.0, 96.0, PixelFormats.Pbgra32);

		bitmap.Render(element);

		return bitmap;
	}

	private static void Save(BitmapSource bitmap, string name)
	{
		string folder = Environment.GetEnvironmentVariable("R6C_RENDER_DIR") ?? ThemeTestKit.RenderFolder;

		_ = Directory.CreateDirectory(folder);

		var encoder = new PngBitmapEncoder();

		encoder.Frames.Add(BitmapFrame.Create(bitmap));

		using FileStream stream = File.Create(Path.Combine(folder, name + ".png"));

		encoder.Save(stream);
	}
}
