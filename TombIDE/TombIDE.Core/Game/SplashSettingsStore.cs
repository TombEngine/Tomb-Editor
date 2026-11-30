using Nickelony.Toolkit.AtomicFiles;
using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Game;

/// <summary>
/// What the read of <c>splash.xml</c> found.
/// </summary>
public enum SplashFileStatus
{
	/// <summary>The file is there and is a settings file.</summary>
	Read,

	/// <summary>The project has no file (or an empty one), so the settings are the defaults and the first write makes the file.</summary>
	Missing,

	/// <summary>The file is there and cannot be read (another program holds it). The settings are the defaults, and nothing is written over the file.</summary>
	Unreadable,

	/// <summary>The file is there and is not a settings file (it is not XML, or its root is not <c>Configuration</c>). The settings are the defaults, and nothing is written over the file.</summary>
	Invalid
}

/// <summary>
/// The settings that were read from <c>splash.xml</c>, and what the file was like.
/// </summary>
/// <param name="Settings">The settings, in their ranges; the defaults when the file is not there or cannot be used.</param>
/// <param name="Status">What the file was like.</param>
public sealed record SplashSettingsRead(SplashSettings Settings, SplashFileStatus Status)
{
	/// <summary>Gets a value indicating whether the file can be written: it is a settings file, or it is not there. A file that cannot be read or is not a settings file is never replaced.</summary>
	public bool CanWrite => Status is SplashFileStatus.Read or SplashFileStatus.Missing;
}

/// <summary>
/// What a write of <c>splash.xml</c> came to.
/// </summary>
public enum SplashWriteResult
{
	/// <summary>The file was written.</summary>
	Written,

	/// <summary>Nothing was written, since there was nothing to change: the file says what the settings say already, or the project has no launcher to show a splash screen.</summary>
	Unchanged,

	/// <summary>The write was refused: the file cannot be read or is not a settings file, and a fresh file would replace what it holds. The settings are not saved.</summary>
	Refused
}

/// <summary>
/// Reads and writes <c>splash.xml</c>, the settings of the splash screen of the launcher (plan step 8.2c, decision Q8). The Game page saves on every change, so a write is cheap to ask
/// for: the changes of one project are written one after the other, atomically (the launcher never reads half a file), and a write that would not change the file is not made.
/// </summary>
public interface ISplashSettingsStore
{
	/// <summary>
	/// Finds the settings file of the project.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>The full path of <c>splash.xml</c>, or <see langword="null"/> when the project has no launcher to show a splash screen (the legacy project structure).</returns>
	string? FindFile(Project project);

	/// <summary>
	/// Reads the settings. A file that is not there, that cannot be read or that is not a settings file gives the defaults, and the status says which; a value that is missing or not a
	/// value of its kind is the default one, and a value out of its range is brought into it.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The settings, and what the file was like.</returns>
	Task<SplashSettingsRead> ReadAsync(Func<Project> currentProject, CancellationToken cancellationToken = default);

	/// <summary>
	/// Writes the settings. The values are brought into their ranges; the elements of a file that is there are changed in place, so what else the file has is kept. A file that cannot be
	/// read or is not a settings file is never replaced: the write is refused, since the first edit would otherwise throw away what the file holds.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now; it is asked again when the write has its turn, which follows a rename of the project.</param>
	/// <param name="settings">The settings.</param>
	/// <param name="cancellationToken">A token that cancels the write before the file is replaced.</param>
	/// <returns>What the write came to: the file was written, there was nothing to change, or the write was refused because the file cannot be replaced (see <see cref="SplashFileStatus"/>).</returns>
	/// <exception cref="IOException">The file cannot be written.</exception>
	Task<SplashWriteResult> WriteAsync(Func<Project> currentProject, SplashSettings settings, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="ISplashSettingsStore"/>
public sealed class SplashSettingsStore : ISplashSettingsStore
{
	private const string FileName = "splash.xml";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
	private static readonly UTF8Encoding s_utf8 = new(encoderShouldEmitUTF8Identifier: false);

	// The spellings of the accent in the file.
	private static readonly (SplashAccent Accent, string Text)[] s_accents =
	[
		(SplashAccent.None, "DISABLED"),
		(SplashAccent.Gradient, "ENABLE_GRADIENT"),
		(SplashAccent.TransparentGradient, "ENABLE_TRANSPARENTGRADIENT"),
		(SplashAccent.BlurBehind, "ENABLE_BLURBEHIND"),
		(SplashAccent.AcrylicBlur, "ENABLE_ACRYLICBLURBEHIND"),
		(SplashAccent.Invalid, "INVALID_STATE")
	];

	private readonly AtomicFileWriter _writer = new();
	private readonly SemaphoreSlim _gate = new(1, 1);

	/// <inheritdoc/>
	public string? FindFile(Project project)
		=> project.FindProjectLauncher() is null ? null : Path.Combine(project.EngineRoot, FileName);

	/// <inheritdoc/>
	public Task<SplashSettingsRead> ReadAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
	{
		return Task.Run(
			() =>
			{
				if (FindFile(currentProject()) is not { } file)
					return new SplashSettingsRead(SplashSettings.Default, SplashFileStatus.Missing);

				(string? text, SplashFileStatus status) = ReadFile(file);

				return status == SplashFileStatus.Read && text is not null ? new SplashSettingsRead(Parse(text), SplashFileStatus.Read) : new SplashSettingsRead(SplashSettings.Default, status);
			},
			cancellationToken);
	}

	/// <inheritdoc/>
	public async Task<SplashWriteResult> WriteAsync(Func<Project> currentProject, SplashSettings settings, CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			cancellationToken.ThrowIfCancellationRequested();

			// The project is asked for when the write has its turn, not when the caller decided, which follows a rename that came between.
			string? file = FindFile(currentProject());

			if (file is null)
				return SplashWriteResult.Unchanged;

			// A file that cannot be read, or is not a settings file, is left as it is: what it holds is not known, and a fresh file would replace it.
			(string? existing, SplashFileStatus status) = ReadFile(file);

			if (status is SplashFileStatus.Unreadable or SplashFileStatus.Invalid)
			{
				s_logger.Warn("The splash settings {0} were not written: the file is {1}.", file, status);

				return SplashWriteResult.Refused;
			}

			string text = Compose(existing, settings.Clamped());

			if (string.Equals(text, existing, StringComparison.Ordinal))
				return SplashWriteResult.Unchanged;

			_ = Directory.CreateDirectory(Path.GetDirectoryName(file) ?? string.Empty);

			(await _writer.WriteAsync(file, s_utf8.GetBytes(text), AtomicWriteOptions.Default, cancellationToken).ConfigureAwait(false)).ThrowIfNotWritten(file, cancellationToken);

			return SplashWriteResult.Written;
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	/// <summary>
	/// Reads the settings from the text of a file.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The settings, in their ranges; the defaults for text that is not a settings file.</returns>
	public static SplashSettings Parse(string text)
	{
		XElement? root = TryParseRoot(text);

		if (root is null)
			return SplashSettings.Default;

		SplashSettings defaults = SplashSettings.Default;

		return new SplashSettings(
			ReadAccent(root, defaults.WindowAccent),
			ReadBar(root, "TopBar_", defaults.TopBar),
			ReadBar(root, "BottomBar_", defaults.BottomBar),
			ReadColor(root, "FontColor", defaults.FontColor),
			ReadInt(root, "DisplayTimeMilliseconds", defaults.DisplayTimeMilliseconds)).Clamped();
	}

	/// <summary>
	/// Makes the text of the file from settings: the elements of a file that is there are changed in place, and a file that is not there, or is not a settings file, is made new.
	/// </summary>
	/// <param name="existing">The text of the file that is there, or <see langword="null"/>.</param>
	/// <param name="settings">The settings.</param>
	/// <returns>The text of the file.</returns>
	public static string Compose(string? existing, SplashSettings settings)
	{
		(string Name, string Value)[] values =
		[
			("WindowAccent", AccentText(settings.WindowAccent)),
			("TopBar_GradientFlow", settings.TopBar.Flow.ToString()),
			("TopBar_GradientStartColor", settings.TopBar.StartColor.ToHtml()),
			("TopBar_GradientStartAlpha", Number(settings.TopBar.StartAlpha)),
			("TopBar_GradientEndColor", settings.TopBar.EndColor.ToHtml()),
			("TopBar_GradientEndAlpha", Number(settings.TopBar.EndAlpha)),
			("BottomBar_GradientFlow", settings.BottomBar.Flow.ToString()),
			("BottomBar_GradientStartColor", settings.BottomBar.StartColor.ToHtml()),
			("BottomBar_GradientStartAlpha", Number(settings.BottomBar.StartAlpha)),
			("BottomBar_GradientEndColor", settings.BottomBar.EndColor.ToHtml()),
			("BottomBar_GradientEndAlpha", Number(settings.BottomBar.EndAlpha)),
			("FontColor", settings.FontColor.ToHtml()),
			("DisplayTimeMilliseconds", Number(settings.DisplayTimeMilliseconds))
		];

		if (existing is not null && TryLoadDocument(existing) is { Root: { } root } document)
		{
			foreach ((string name, string value) in values)
			{
				if (root.Element(name) is { } element)
				{
					// A value that means what it should is left as it is (the file may say White where this would write #FFFFFF).
					if (!Means(name, element.Value, value))
						element.Value = value;
				}
				else
					root.Add(new XText("\t"), new XElement(name, value), new XText("\r\n"));
			}

			string declaration = document.Declaration?.ToString() ?? "<?xml version=\"1.0\"?>";

			return declaration + "\r\n" + root.ToString() + "\r\n";
		}

		var builder = new StringBuilder();

		builder.Append("<?xml version=\"1.0\"?>\r\n");
		builder.Append("<Configuration xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">\r\n");

		foreach ((string name, string value) in values)
			builder.Append('\t').Append(new XElement(name, value)).Append("\r\n");

		builder.Append("</Configuration>\r\n");

		return builder.ToString();
	}

	private static bool Means(string name, string current, string value)
	{
		if (name.EndsWith("Color", StringComparison.Ordinal))
			return SplashColor.TryParse(current, out SplashColor currentColor) && SplashColor.TryParse(value, out SplashColor newColor) && currentColor == newColor;

		return string.Equals(current.Trim(), value, StringComparison.OrdinalIgnoreCase);
	}

	// Reads the text of the file and says what the file is. A file with nothing in it holds nothing to lose, so it is as good as none.
	private static (string? Text, SplashFileStatus Status) ReadFile(string file)
	{
		string text;

		try
		{
			if (!File.Exists(file))
				return (null, SplashFileStatus.Missing);

			text = File.ReadAllText(file);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The splash settings {0} cannot be read.", file);

			return (null, SplashFileStatus.Unreadable);
		}

		if (string.IsNullOrWhiteSpace(text))
			return (null, SplashFileStatus.Missing);

		return TryLoadDocument(text) is null ? (text, SplashFileStatus.Invalid) : (text, SplashFileStatus.Read);
	}

	private static XDocument? TryLoadDocument(string text)
	{
		try
		{
			XDocument document = XDocument.Parse(text, LoadOptions.PreserveWhitespace);

			return document.Root?.Name.LocalName == "Configuration" ? document : null;
		}
		catch (XmlException)
		{
			return null;
		}
	}

	private static XElement? TryParseRoot(string text)
		=> TryLoadDocument(text)?.Root;

	private static string AccentText(SplashAccent accent)
		=> s_accents.First(entry => entry.Accent == accent).Text;

	private static string Number(int value)
		=> value.ToString(CultureInfo.InvariantCulture);

	private static SplashAccent ReadAccent(XElement root, SplashAccent fallback)
	{
		string? text = root.Element("WindowAccent")?.Value.Trim();

		foreach ((SplashAccent accent, string spelling) in s_accents)
		{
			if (string.Equals(text, spelling, StringComparison.OrdinalIgnoreCase))
				return accent;
		}

		return fallback;
	}

	private static SplashBar ReadBar(XElement root, string prefix, SplashBar fallback)
	{
		SplashGradientFlow flow = Enum.TryParse(root.Element(prefix + "GradientFlow")?.Value.Trim(), ignoreCase: true, out SplashGradientFlow parsed) && Enum.IsDefined(parsed) ? parsed : fallback.Flow;

		return new SplashBar(
			flow,
			ReadColor(root, prefix + "GradientStartColor", fallback.StartColor),
			ReadInt(root, prefix + "GradientStartAlpha", fallback.StartAlpha),
			ReadColor(root, prefix + "GradientEndColor", fallback.EndColor),
			ReadInt(root, prefix + "GradientEndAlpha", fallback.EndAlpha));
	}

	private static SplashColor ReadColor(XElement root, string name, SplashColor fallback)
		=> SplashColor.TryParse(root.Element(name)?.Value, out SplashColor color) ? color : fallback;

	private static int ReadInt(XElement root, string name, int fallback)
		=> int.TryParse(root.Element(name)?.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : fallback;
}
