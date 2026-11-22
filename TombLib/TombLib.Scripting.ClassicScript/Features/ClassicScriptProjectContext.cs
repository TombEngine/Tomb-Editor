using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Scripting.ClassicScript.Documents;
using TombLib.Scripting.ClassicScript.ReferenceData;
using TombLib.Scripting.ClassicScript.Services;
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
/// tokens of one edit share one parse. A file that the project does not reach is parsed as a script, or as a language file when it
/// opens with a string section, so a draft that no <c>#INCLUDE</c> names yet still has its features.
/// </para>
/// <para>
/// The project files are read when they are first needed and again after <see cref="InvalidateProjectFiles"/> (a document opened or
/// saved), after <see cref="Refresh"/> (a file changed on disk) or when an edit changes the <c>#INCLUDE</c> or <c>File=</c> lines of a
/// script; never for an edit of any other line, because the read opens every file of the project. <see cref="ProjectChanged"/> is
/// raised when such a read finds another set of files, or <see cref="Refresh"/> finds another environment, so the owner can compute
/// the documents that depend on them again.
/// </para>
/// <para>
/// The context is safe to use from any thread, and never asks the application anything: the unsaved texts come from
/// <see cref="ClassicScriptOpenBuffers"/>, which the document synchronization fills, so no thread waits for another through it.
/// </para>
/// </remarks>
internal class ClassicScriptProjectContext
{
	private readonly object _gate = new();
	private readonly Func<TRNGCompilerOptions> _createOptions;
	private readonly ClassicScriptFileClassificationService _classifier = new(new ClassicScriptLineService());
	private readonly Dictionary<string, CachedDocument> _documents = new(StringComparer.OrdinalIgnoreCase);

	private ClassicScriptProjectFiles? _files;
	private string? _filesFingerprint;
	private bool _projectChanged;
	private int _filesVersion;

	public ClassicScriptProjectContext(NgDialect dialect, Func<TRNGCompilerOptions> createOptions, ClassicScriptOpenBuffers buffers)
	{
		_createOptions = createOptions;

		Buffers = buffers;
		Service = new ClassicScriptLanguageService(dialect);
		Reference = new ClassicScriptReferenceSource(createOptions, buffers.GetOverlay);
	}

	/// <summary>
	/// Occurs, on the thread that found it and outside every lock of the context, when the files of the project or its environment
	/// changed.
	/// </summary>
	public event EventHandler? ProjectChanged;

	/// <summary>
	/// Gets the texts of the open documents, which the project files and the links read through.
	/// </summary>
	public ClassicScriptOpenBuffers Buffers { get; }

	/// <summary>
	/// Gets the language service of the dialect.
	/// </summary>
	public ClassicScriptLanguageService Service { get; }

	/// <summary>
	/// Gets the reference source, whose environment the semantic tokens and the regex providers read.
	/// </summary>
	public ClassicScriptReferenceSource Reference { get; }

	/// <summary>
	/// Makes the next request read the files of the project again.
	/// </summary>
	public void InvalidateProjectFiles()
	{
		lock (_gate)
			_files = null;
	}

	/// <summary>
	/// Reads the files of the project and the environment again now, as after a change on disk, and raises
	/// <see cref="ProjectChanged"/> when either differs from what was read before.
	/// </summary>
	/// <remarks>
	/// It reads files, so call it on a pool thread.
	/// </remarks>
	public void Refresh()
	{
		int environmentVersion = Reference.Version;

		Reference.Refresh();

		bool changed;

		lock (_gate)
		{
			_files = null;

			GetProjectFiles();

			changed = TakeProjectChanged();
		}

		if (changed || Reference.Version != environmentVersion)
			ProjectChanged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Gets the parsed version of the text of a document.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="text">The text of the document.</param>
	/// <returns>The parsed document, or <see langword="null"/> when the document is not a local file.</returns>
	public virtual ClassicScriptParsedDocument? GetDocument(DocumentUri documentUri, string text)
	{
		if (documentUri.LocalPath is not { } path)
			return null;

		ClassicScriptParsedDocument parsed;
		bool changed;

		lock (_gate)
		{
			parsed = GetParsedDocument(path, text);
			changed = TakeProjectChanged();
		}

		if (changed)
			ProjectChanged?.Invoke(this, EventArgs.Empty);

		return parsed;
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
	/// Tells whether the parsed version of a document is cached.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <returns><see langword="true"/> when the context holds a parse of the document.</returns>
	public bool IsCached(DocumentUri documentUri)
	{
		if (documentUri.LocalPath is not { } path)
			return false;

		lock (_gate)
			return _documents.ContainsKey(path);
	}

	/// <summary>
	/// Gets the links of a parsed document.
	/// </summary>
	/// <param name="parsed">The parsed document.</param>
	/// <param name="documentPath">The full path of the file.</param>
	/// <returns>The links, with their targets resolved against the project and the open buffers.</returns>
	public IReadOnlyList<ClassicScriptDocumentLink> GetLinks(ClassicScriptParsedDocument parsed, string documentPath)
		=> Service.GetDocumentLinks(parsed.Document, documentPath, _createOptions().ScriptDirectory, Buffers.GetOverlay());

	// Runs under the lock.
	private ClassicScriptParsedDocument GetParsedDocument(string path, string text)
	{
		if (_documents.TryGetValue(path, out CachedDocument? cached) && cached.FilesVersion == _filesVersion && IsSameText(cached.Parsed.Text, text))
			return cached.Parsed;

		bool hadFiles = _files is not null;
		ClassicScriptDocumentKind kind = GetKind(path, text);
		var parsed = new ClassicScriptParsedDocument(text, kind, ClassicScriptDocument.Parse(text, kind));

		if (kind == ClassicScriptDocumentKind.Script)
		{
			if (cached is null)
			{
				// A script seen for the first time may differ from what the last read of the project saw.
				if (hadFiles)
					_files = null;
			}
			else if (GetStructure(cached.Parsed) != GetStructure(parsed))
			{
				// An edit of the include or language lines can change which files belong to the project and what kind they are. The
				// read is made now, with the text of this edit, so the owner learns of it without waiting for the next request.
				_files = null;

				GetProjectFiles(path, text);
			}
		}

		_documents[path] = new CachedDocument(parsed, _filesVersion);

		return parsed;
	}

	// A file the project does not reach is a script, as the Content Explorer of the previous studio treated any open file, unless it
	// opens with a string section.
	private ClassicScriptDocumentKind GetKind(string path, string text)
	{
		if (GetProjectFiles().KindOf(path) is { } kind)
			return kind;

		return _classifier.GetFileKind(new StringTextSnapshot(text)) == ClassicScriptFileKind.Strings
			? ClassicScriptDocumentKind.Language
			: ClassicScriptDocumentKind.Script;
	}

	// Runs under the lock. The text of a document is given when that text is newer than what the buffers hold.
	private ClassicScriptProjectFiles GetProjectFiles(string? path = null, string? text = null)
	{
		if (_files is null)
		{
			VirtualFileSystem? overlay = path is null || text is null ? Buffers.GetOverlay() : Buffers.GetOverlay(path, text);

			_files = ClassicScriptProjectFiles.Read(_createOptions(), overlay);
			_filesVersion++;

			string fingerprint = GetFingerprint(_files);

			if (_filesFingerprint is not null && !string.Equals(_filesFingerprint, fingerprint, StringComparison.Ordinal))
				_projectChanged = true;

			_filesFingerprint = fingerprint;
		}

		return _files;
	}

	// Runs under the lock.
	private bool TakeProjectChanged()
	{
		bool changed = _projectChanged;

		_projectChanged = false;

		return changed;
	}

	private static bool IsSameText(string first, string second)
		=> ReferenceEquals(first, second) || string.Equals(first, second, StringComparison.Ordinal);

	// The set of files that decides what kind each file has: the script, the includes that exist and the language files.
	private static string GetFingerprint(ClassicScriptProjectFiles files)
	{
		IEnumerable<string> includes = files.Includes.Where(include => include.TargetExists).Select(include => include.TargetPath).Order(StringComparer.OrdinalIgnoreCase);

		string[] parts = [files.ScriptFile, .. includes, string.Empty, .. files.LanguageFiles];

		return string.Join('\n', parts);
	}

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
