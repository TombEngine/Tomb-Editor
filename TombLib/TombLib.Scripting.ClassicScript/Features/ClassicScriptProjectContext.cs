using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Scripting.ClassicScript.ReferenceData;
using TRNGScriptCompiler;
using TRNGScriptCompiler.LanguageService;
using NgDialect = TRNGScriptCompiler.LanguageService.ClassicScriptDialect;

namespace TombLib.Scripting.ClassicScript.Features;

/// <summary>
/// What the editor features of one ClassicScript binding share: the language service of its dialect, the reference source with its
/// cached environment, the files of the project and the parsed version of each open document.
/// </summary>
/// <remarks>
/// <para>
/// A feature asks for a document with <see cref="GetDocument"/>: the text is parsed once for each version, as the kind the
/// project gives its file (a script or include file, or a language file), so the folding, the outline, the links and the semantic
/// tokens of one edit share one parse. A file that the project does not reach has no kind and no document.
/// </para>
/// <para>
/// The project files are read when they are first needed and again after <see cref="InvalidateProjectFiles"/> (a document opened,
/// saved or renamed) or when an edit changes the <c>#INCLUDE</c> or <c>File=</c> lines of a script; never for an edit of any other
/// line, because the read opens every file of the project.
/// </para>
/// <para>
/// The context is safe to use from any thread.
/// </para>
/// </remarks>
internal sealed class ClassicScriptProjectContext
{
	private readonly object _gate = new();
	private readonly Func<TRNGCompilerOptions> _createOptions;
	private readonly ClassicScriptLanguageHost? _host;
	private readonly Dictionary<string, CachedDocument> _documents = new(StringComparer.OrdinalIgnoreCase);

	private ClassicScriptProjectFiles? _files;
	private int _filesVersion;

	public ClassicScriptProjectContext(NgDialect dialect, Func<TRNGCompilerOptions> createOptions, ClassicScriptLanguageHost? host)
	{
		_createOptions = createOptions;
		_host = host;

		Service = new ClassicScriptLanguageService(dialect);
		Reference = new ClassicScriptReferenceSource(createOptions, CreateOverlay);
	}

	/// <summary>
	/// Gets the language service of the dialect.
	/// </summary>
	public ClassicScriptLanguageService Service { get; }

	/// <summary>
	/// Gets the reference source, whose environment the semantic tokens and the regex providers read.
	/// </summary>
	public ClassicScriptReferenceSource Reference { get; }

	/// <summary>
	/// Creates the overlay of the unsaved buffers of the application.
	/// </summary>
	/// <returns>The overlay, or <see langword="null"/> when the application has none or reports paths that cannot form one.</returns>
	public VirtualFileSystem? CreateOverlay()
	{
		if (_host is null)
			return null;

		// The buffers are read on the thread of the application, whatever thread asks.
		IReadOnlyDictionary<string, string> buffers = _host.Dispatcher.CheckAccess() ? _host.GetOpenBuffers() : _host.Dispatcher.Invoke(_host.GetOpenBuffers);

		return CreateOverlay(buffers);
	}

	/// <summary>
	/// Creates the overlay of some buffers.
	/// </summary>
	/// <param name="buffers">The unsaved text, keyed by full path.</param>
	/// <returns>The overlay, or <see langword="null"/> when there is no buffer or a path cannot be part of an overlay.</returns>
	public static VirtualFileSystem? CreateOverlay(IReadOnlyDictionary<string, string> buffers)
	{
		if (buffers.Count == 0)
			return null;

		try
		{
			return new VirtualFileSystem(buffers.GroupBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase).ToDictionary(group => group.Key, group => group.First().Value));
		}
		catch (ArgumentException)
		{
			// A path no file can have is no part of the project; the files are read from the disk instead.
			return null;
		}
	}

	/// <summary>
	/// Makes the next request read the files of the project again.
	/// </summary>
	public void InvalidateProjectFiles()
	{
		lock (_gate)
			_files = null;
	}

	/// <summary>
	/// Gets the parsed version of the text of a document.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="text">The text of the document.</param>
	/// <returns>The parsed document, or <see langword="null"/> when the document is not a file of the project.</returns>
	public ClassicScriptParsedDocument? GetDocument(DocumentUri documentUri, string text)
	{
		if (documentUri.LocalPath is not { } path)
			return null;

		lock (_gate)
		{
			if (_documents.TryGetValue(path, out CachedDocument? cached) && cached.FilesVersion == _filesVersion && IsSameText(cached.Parsed.Text, text))
				return cached.Parsed;

			bool hadFiles = _files is not null;
			ClassicScriptDocumentKind? kind = GetProjectFiles().KindOf(path);

			if (kind is not { } documentKind)
			{
				_documents.Remove(path);

				return null;
			}

			var parsed = new ClassicScriptParsedDocument(text, documentKind, ClassicScriptDocument.Parse(text, documentKind));

			// An edit of the include or language lines can change which files belong to the project and what kind they are. A script seen
			// for the first time may differ from what the last read of the project saw, so it counts as an edit too.
			if (documentKind == ClassicScriptDocumentKind.Script && (cached is null ? hadFiles : GetStructure(cached.Parsed) != GetStructure(parsed)))
				_files = null;

			_documents[path] = new CachedDocument(parsed, _filesVersion);

			return parsed;
		}
	}

	/// <summary>
	/// Forgets a document that was closed.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	public void Forget(DocumentUri documentUri)
	{
		if (documentUri.LocalPath is not { } path)
			return;

		lock (_gate)
			_documents.Remove(path);
	}

	/// <summary>
	/// Gets the links of a parsed document.
	/// </summary>
	/// <param name="parsed">The parsed document.</param>
	/// <param name="documentPath">The full path of the file.</param>
	/// <returns>The links, with their targets resolved against the project and the overlay.</returns>
	public IReadOnlyList<ClassicScriptDocumentLink> GetLinks(ClassicScriptParsedDocument parsed, string documentPath)
		=> Service.GetDocumentLinks(parsed.Document, documentPath, _createOptions().ScriptDirectory, CreateOverlay());

	// Runs under the lock.
	private ClassicScriptProjectFiles GetProjectFiles()
	{
		if (_files is null)
		{
			_files = ClassicScriptProjectFiles.Read(_createOptions(), CreateOverlay());
			_filesVersion++;
		}

		return _files;
	}

	private static bool IsSameText(string first, string second)
		=> ReferenceEquals(first, second) || string.Equals(first, second, StringComparison.Ordinal);

	// The lines that decide which files the project has: the includes, and the File= lines of the language section.
	private static string GetStructure(ClassicScriptParsedDocument parsed)
	{
		IEnumerable<string> lines = parsed.Document.Lines
			.Where(line => line.Kind == SyntaxLineKind.Include || (line.Kind == SyntaxLineKind.Command && line.Name.Equals("File=", StringComparison.OrdinalIgnoreCase)))
			.Select(line => line.Name + string.Join(',', line.Arguments.Select(argument => argument.Text)));

		return string.Join('\n', lines);
	}

	private sealed record CachedDocument(ClassicScriptParsedDocument Parsed, int FilesVersion);
}
