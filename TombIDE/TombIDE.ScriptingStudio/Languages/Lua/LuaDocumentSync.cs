using Nickelony.CodeKit.Documents.Views.Synchronization;
using System;
using TombIDE.ScriptingStudio.Documents;

namespace TombIDE.ScriptingStudio.Languages.Lua;

/// <summary>
/// Reports the open Lua documents of a binding to its language server provider, so the server knows the unsaved text: the diagnostics and the semantic tokens that a
/// server publishes for a document exist only for the documents it was given, and the files on disk are not what the editor shows (S4 of round 6).
/// </summary>
/// <remarks>
/// <para>
/// The provider exists only after the feature set of the binding was created, which is when the first Lua document opens (plan T35), so the synchronizer is made then
/// and not before: attaching it earlier would start the server for a project that has no Lua file open. When the feature set is disposed (the restart command) the
/// synchronizer closes its documents on the provider that ends, and the new feature set gets the open documents again.
/// </para>
/// <para>
/// A document that belongs to another binding, a Lua file of the other folder or an IrisScript file, is not reported to this provider.
/// </para>
/// </remarks>
internal sealed class LuaDocumentSync : IDisposable
{
	private readonly ActiveBinding _binding;
	private readonly DocumentSession _documents;
	private readonly LanguageBindingRegistry _bindings;

	private DocumentSynchronizer? _synchronizer;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="LuaDocumentSync"/> class.
	/// </summary>
	/// <param name="binding">The binding whose provider receives the documents.</param>
	/// <param name="documents">The session whose coordinator reports the open documents.</param>
	/// <param name="bindings">The bindings of the project, which tell the binding of a file.</param>
	public LuaDocumentSync(ActiveBinding binding, DocumentSession documents, LanguageBindingRegistry bindings)
	{
		_binding = binding;
		_documents = documents;
		_bindings = bindings;

		binding.FeaturesCreated += HandleFeaturesCreated;
		binding.FeaturesDisposing += HandleFeaturesDisposing;

		if (binding.HasFeatures)
			Attach();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_binding.FeaturesCreated -= HandleFeaturesCreated;
		_binding.FeaturesDisposing -= HandleFeaturesDisposing;

		Detach();
	}

	private void HandleFeaturesCreated(object? sender, EventArgs e)
		=> Attach();

	private void HandleFeaturesDisposing(object? sender, EventArgs e)
		=> Detach();

	private void Attach()
	{
		Detach();

		// The setting that turns the server off gives a feature set with no provider: nothing to report to.
		if (_binding.GetFeatures().Features.DocumentSynchronization is not { } target)
			return;

		_synchronizer = new DocumentSynchronizer(_documents.Coordinator, target, uri => uri.LocalPath is { } path && ReferenceEquals(_bindings.FindBinding(path), _binding));
	}

	private void Detach()
	{
		_synchronizer?.Dispose();
		_synchronizer = null;
	}
}
