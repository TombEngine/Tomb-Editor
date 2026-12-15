using Nickelony.CodeKit.Documents;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Languages;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// What a custom editor factory is given to create the editor of one file (phase 5 review #5).
/// </summary>
/// <param name="Session">The documents of the project: the factory binds its editor to the coordinator and the document.</param>
/// <param name="Snapshot">The document, already open in the store.</param>
/// <param name="Binding">The binding that owns the file, or <see langword="null"/> for none.</param>
internal sealed record EditorCreationContext(DocumentSession Session, DocumentSnapshot Snapshot, ActiveBinding? Binding);

/// <summary>
/// Creates the editor of a custom editor contribution (<c>CustomEditorContribution.EditorId</c>) of a language.
/// </summary>
internal interface IStudioEditorFactory
{
	/// <summary>
	/// Gets the id of the contribution this factory serves.
	/// </summary>
	string EditorId { get; }

	/// <summary>
	/// Creates the editor of a file.
	/// </summary>
	/// <param name="context">The file and its document.</param>
	/// <param name="cancellationToken">A token that cancels the creation.</param>
	/// <returns>The editor, bound to its document, or <see langword="null"/> when it cannot show the file (the text editor opens it instead).</returns>
	Task<IStudioEditor?> CreateAsync(EditorCreationContext context, CancellationToken cancellationToken);
}

/// <summary>
/// The custom editors that the language modules offer, by id (phase 5 review #5; plan 2.2).
/// </summary>
/// <remarks>
/// A language names its custom editors (file pattern, content check, default); a module registers the factory that builds one. The session picks the
/// editor of a file: an explicit editor id first, then the default contribution of the language of the file that has a factory and whose pattern and
/// content match, else the text editor. A contribution without a factory (a module that is not loaded) falls back to the text editor.
/// </remarks>
internal sealed class StudioEditorRegistry
{
	private readonly Dictionary<string, IStudioEditorFactory> _factories = new(StringComparer.Ordinal);

	/// <summary>
	/// Registers a factory.
	/// </summary>
	/// <param name="factory">The factory.</param>
	/// <returns>The registration.</returns>
	/// <exception cref="InvalidOperationException">A factory of this editor id is registered already.</exception>
	public IDisposable Register(IStudioEditorFactory factory)
	{
		ArgumentNullException.ThrowIfNull(factory);

		if (!_factories.TryAdd(factory.EditorId, factory))
			throw new InvalidOperationException($"A factory for the editor '{factory.EditorId}' is registered already.");

		return new Handle(this, factory.EditorId);
	}

	/// <summary>
	/// Finds the factory of an editor id.
	/// </summary>
	/// <param name="editorId">The id.</param>
	/// <returns>The factory, or <see langword="null"/> when none is registered (the text editor id has none).</returns>
	public IStudioEditorFactory? Find(string? editorId)
		=> editorId is not null && _factories.TryGetValue(editorId, out IStudioEditorFactory? factory) ? factory : null;

	/// <summary>
	/// Picks the factory that opens a file by default.
	/// </summary>
	/// <param name="binding">The binding that owns the file, or <see langword="null"/>.</param>
	/// <param name="fileName">The name of the file.</param>
	/// <param name="content">The document of the file, for the content check of a contribution.</param>
	/// <returns>The factory of the first default contribution that matches and has a factory, or <see langword="null"/> for the text editor.</returns>
	public IStudioEditorFactory? FindDefault(ActiveBinding? binding, string fileName, Nickelony.CodeKit.Text.ITextSnapshot content)
	{
		if (binding is null)
			return null;

		foreach (TombLib.Scripting.Languages.CustomEditorContribution contribution in binding.Language.CustomEditors)
		{
			if (contribution.IsDefault && Find(contribution.EditorId) is { } factory && contribution.Matches(fileName, content))
				return factory;
		}

		return null;
	}

	private sealed class Handle(StudioEditorRegistry owner, string editorId) : IDisposable
	{
		public void Dispose()
			=> _ = owner._factories.Remove(editorId);
	}
}
