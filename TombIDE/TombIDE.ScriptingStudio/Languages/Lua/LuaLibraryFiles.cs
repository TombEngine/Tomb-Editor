using System;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting.Lua.Server;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Languages.Lua;

/// <summary>
/// Opens the library files of a Lua binding read-only (plan phase 6, Lua module): the API stubs that the <c>.luarc.json</c> of the project lists under
/// <c>workspace.library</c> are read, never edited.
/// </summary>
/// <remarks>
/// <para>
/// The folders are read from the file each time a view of the binding opens, so an edit of the <c>.luarc.json</c> applies to the next file that opens. The module
/// names no folder of its own and no engine: the stub folder of an engine is whatever its project configuration says.
/// </para>
/// </remarks>
internal sealed class LuaLibraryFiles : IDisposable
{
	private readonly ActiveBinding _binding;
	private readonly DocumentSession _documents;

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

		documents.ViewOpened += HandleViewOpened;

		foreach (ScriptEditorView view in documents.Views)
		{
			if (ReferenceEquals(documents.BindingOf(view), binding))
				Apply(view);
		}
	}

	/// <summary>
	/// Reads the library folders of the binding now.
	/// </summary>
	/// <returns>The full paths of the folders.</returns>
	public IReadOnlyList<string> GetFolders()
		=> LuaProjectConfiguration.ReadLibraryFolders(_binding.Root);

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_documents.ViewOpened -= HandleViewOpened;
	}

	private void HandleViewOpened(object? sender, DocumentViewEventArgs e)
	{
		if (ReferenceEquals(e.Binding, _binding))
			Apply(e.View);
	}

	private void Apply(ScriptEditorView view)
	{
		if (view.DocumentUri?.LocalPath is { } path && LuaProjectConfiguration.IsInLibrary(path, GetFolders()))
			view.Editor.IsReadOnly = true;
	}
}
