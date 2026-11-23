using System;
using System.Globalization;
using System.IO;
using System.Windows.Data;

namespace TombIDE.ScriptingStudio.Features.Problems;

/// <summary>
/// Splits the name of a group of problems, a file path, into the file name and the folder, for the header of the group.
/// </summary>
/// <remarks>
/// The converter parameter is <c>Name</c> or <c>Folder</c>. A name without a folder (a file of the project shown by its short name) has an empty folder.
/// </remarks>
internal sealed class FilePathPartConverter : IValueConverter
{
	/// <summary>
	/// Gets the one instance.
	/// </summary>
	public static FilePathPartConverter Instance { get; } = new();

	/// <inheritdoc/>
	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
	{
		string path = value as string ?? string.Empty;

		return string.Equals(parameter as string, "Folder", StringComparison.Ordinal) ? Path.GetDirectoryName(path) ?? string.Empty : Path.GetFileName(path) is { Length: > 0 } name ? name : path;
	}

	/// <inheritdoc/>
	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
		=> throw new NotSupportedException();
}
