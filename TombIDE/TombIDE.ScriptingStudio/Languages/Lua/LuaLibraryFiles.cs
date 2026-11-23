using System;
using System.Collections.Generic;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting.Lua.Server;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Languages.Lua;

/// <summary>
/// Keeps the library files of a Lua binding read-only (plan phase 6, Lua module): the API stubs that the <c>.luarc.json</c> of the project lists under
/// <c>workspace.library</c> are read, never edited, by a person or by a workspace edit.
/// </summary>
/// <remarks>
/// <para>
/// The editors of the files are marked read-only, and the session refuses every workspace edit that changes, creates, renames or deletes one (a rename or a code
/// action of the server can name a stub). A library folder outside the root of the binding counts too: its files open without a binding, and are read-only
/// all the same. The folders are cached with the stamp of the <c>.luarc.json</c> (its time and length), so an edit of the file applies to the next file that
/// opens without the file being parsed again on every open. The module names no folder of its own and no engine: the stub folder of an engine is whatever its project
/// configuration says.
/// </para>
/// </remarks>
internal sealed class LuaLibraryFiles : IDisposable
{
	private readonly ActiveBinding _binding;
	private readonly DocumentSession _documents;
	private readonly IDisposable _policy;

	private IReadOnlyList<string> _folders = [];
	private (DateTime LastWriteUtc, long Length)? _stamp;
	private bool _isStamped;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="LuaLibraryFiles"/> class, and marks the views of the binding that are open already.
	/// </summary>
	/// <param name="binding">The binding.</param>
	/// <param name="documents">The documents of the project.</param>
	public LuaLibraryFiles(ActiveBinding binding, DocumentSession documents)
	{
		_binding = binding;
		_documents = documents;

		_policy = documents.AddReadOnlyPolicy(IsLibraryFile);
		documents.ViewOpened += HandleViewOpened;

		foreach (ScriptEditorView view in documents.Views)
			Apply(view);
	}

	/// <summary>
	/// Gets the library folders of the binding, read again only when the <c>.luarc.json</c> changed.
	/// </summary>
	/// <returns>The full paths of the folders.</returns>
	public IReadOnlyList<string> GetFolders()
	{
		string path = Path.Combine(_binding.Root, LuaProjectConfiguration.FileName);
		(DateTime, long)? stamp = null;

		try
		{
			var info = new FileInfo(path);

			if (info.Exists)
				stamp = (info.LastWriteTimeUtc, info.Length);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The read below reports nothing either; the folders are then the empty list.
		}

		if (_isStamped && _stamp == stamp)
			return _folders;

		_folders = LuaProjectConfiguration.ReadLibraryFolders(_binding.Root);
		_stamp = stamp;
		_isStamped = true;

		return _folders;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_documents.ViewOpened -= HandleViewOpened;
		_policy.Dispose();
	}

	private void HandleViewOpened(object? sender, DocumentViewEventArgs e)
		=> Apply(e.View);

	private bool IsLibraryFile(string path)
		=> LuaProjectConfiguration.IsInLibrary(path, GetFolders());

	// A view of a file outside every binding opens with no binding, so the folders of this binding decide for it too.
	private void Apply(ScriptEditorView view)
	{
		if (view.DocumentUri?.LocalPath is { } path && IsLibraryFile(path))
			view.Editor.IsReadOnly = true;
	}
}
