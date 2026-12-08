using Nickelony.Toolkit.TreeList;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using TombLib.Icons;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// The icons of the File Explorer rows (plan D4): the vector icons of <c>TombLib.Icons</c> by kind of file, not a glyph of a font.
/// </summary>
/// <remarks>
/// The tree asks for the icon of every visible row each time it draws, so the images are looked up by kind in a table and are the cached, frozen images of
/// <see cref="IconSources"/>: the same instance comes back for the same kind, and nothing is built per call.
/// </remarks>
internal static class ExplorerIcons
{
	private static readonly IconId s_folder = new("General", "folder");
	private static readonly IconId s_file = new("Misc", "file");
	private static readonly IconId s_text = new("Actions", "generic_text");
	private static readonly IconId s_lua = new("Actions", "TEN_lua");
	private static readonly IconId s_data = new("Misc", "xml");
	private static readonly IconId s_image = new("Misc", "image_file");
	private static readonly IconId s_archive = new("Misc", "archive-folder");

	private static readonly Dictionary<string, IconId> s_byExtension = new(StringComparer.OrdinalIgnoreCase)
	{
		[".txt"] = s_text,
		[".lua"] = s_lua,
		[".json"] = s_data,
		[".json5"] = s_data,
		[".xml"] = s_data,
		[".luarc"] = s_data,
		[".png"] = s_image,
		[".jpg"] = s_image,
		[".bmp"] = s_image,
		[".zip"] = s_archive
	};

	/// <summary>
	/// Gets the icon of a row of the tree.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <returns>The image, or <see langword="null"/> for a row with no icon; the row of a new item shows the default icon of a file or a folder.</returns>
	public static object? Create(TreeListRow row)
	{
		if (row.Kind == TreeListRowKind.Placeholder)
			return IconSources.Load(row.Descriptor.IsContainer ? s_folder : s_file);

		return row.Descriptor.IconKey is null ? null : IconSources.Load(Pick(row.Descriptor.IconKey, row.Key as string));
	}

	/// <summary>
	/// Makes the icon factory of the tree: <see cref="Create"/>, except that the row of a new item shows the icon of the name that is typed so far.
	/// </summary>
	/// <param name="getEdit">Gets the inline edit in progress, or <see langword="null"/> when there is none.</param>
	/// <returns>The factory, which the tree asks for the icon of a row.</returns>
	public static Func<TreeListRow, object?> CreateFactory(Func<TreeListEditState?> getEdit)
		=> row => row.Kind == TreeListRowKind.Placeholder ? IconSources.Load(PickNewItem(getEdit())) : Create(row);

	/// <summary>
	/// Picks the icon of the item that an inline edit names: a folder, or a file by the extension of the text that is typed (a file with none yet has the default icon).
	/// </summary>
	/// <param name="edit">The inline edit in progress, or <see langword="null"/>.</param>
	/// <returns>The id of the icon.</returns>
	public static IconId PickNewItem(TreeListEditState? edit)
		=> edit is { IsContainer: true } ? s_folder : Pick("file", edit?.Text);

	/// <summary>
	/// Gets the icon of a file by its name: the one of the Explorer row, so a tab, a breadcrumb and a row show the same picture for the same file.
	/// </summary>
	/// <param name="path">The full path or the name of the file.</param>
	/// <returns>The cached, frozen image.</returns>
	public static DrawingImage GetFileIcon(string path)
		=> IconSources.Load(Pick("file", path));

	/// <summary>
	/// Picks the icon of a kind of row.
	/// </summary>
	/// <param name="iconKey">The key of the library: <c>folder</c> or <c>file</c>.</param>
	/// <param name="path">The full path of the item, or <see langword="null"/>.</param>
	/// <returns>The id of the icon.</returns>
	public static IconId Pick(string iconKey, string? path)
	{
		if (iconKey == "folder")
			return s_folder;

		return path is not null && s_byExtension.TryGetValue(Path.GetExtension(path), out IconId id) ? id : s_file;
	}
}
