using Nickelony.CodeKit.Editor.AutoClosing;
using Nickelony.CodeKit.Editor.Languages;
using System;
using System.Collections.Generic;
using System.Linq;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting.TRX;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Languages.Trx;

/// <summary>
/// Gives the TRX editors the comma closers while the setting is on (plan phase 6, TRX <c>AutoAddCommas</c>): the pairs <c>{}</c> and <c>[]</c> of the language
/// configuration become <c>},</c> and <c>],</c>.
/// </summary>
/// <remarks>
/// <para>
/// It is a behaviour of one language, so it is not in <c>ScriptEditorSettings</c>: the module replaces the pairs of the configuration of each TRX view through
/// <c>ScriptEditingBehaviors.Apply</c>, and puts the configuration of the language back when the setting goes off. A view keeps the configuration it had before, so a
/// change of the setting works on the views that are open.
/// </para>
/// </remarks>
internal sealed class TrxAutoAddCommas : IDisposable
{
	private readonly DocumentSession _documents;
	private readonly ISettings _settings;
	private readonly Dictionary<ScriptEditorView, LanguageConfiguration> _originals = [];
	private readonly IDisposable _subscription;

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="TrxAutoAddCommas"/> class, and gives the TRX views that are open already their closers.
	/// </summary>
	/// <param name="documents">The documents of the project.</param>
	/// <param name="settings">The settings.</param>
	public TrxAutoAddCommas(DocumentSession documents, ISettings settings)
	{
		_documents = documents;
		_settings = settings;

		_subscription = settings.Subscribe(TrxSettings.AutoAddCommas, enabled => Apply(enabled));

		documents.ViewOpened += HandleViewOpened;
		documents.ViewClosing += HandleViewClosing;

		foreach (ScriptEditorView view in documents.Views)
			Attach(view);
	}

	/// <summary>
	/// Makes the configuration of a language with the closers of the pairs <c>{</c> and <c>[</c> followed by a comma.
	/// </summary>
	/// <param name="configuration">The configuration of the language.</param>
	/// <returns>The configuration with the comma closers.</returns>
	public static LanguageConfiguration WithCommaClosers(LanguageConfiguration configuration)
		=> configuration with
		{
			AutoClosingPairs = [.. configuration.AutoClosingPairs.Select(static pair => pair.Open is "{" or "[" ? pair with { Close = pair.Close + "," } : pair)]
		};

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_documents.ViewOpened -= HandleViewOpened;
		_documents.ViewClosing -= HandleViewClosing;
		_subscription.Dispose();

		// The views that are still open get their own configuration back.
		foreach ((ScriptEditorView view, LanguageConfiguration original) in _originals)
			view.Behaviors.Apply(original);

		_originals.Clear();
	}

	private void Apply(bool enabled)
	{
		foreach ((ScriptEditorView view, LanguageConfiguration original) in _originals)
			view.Behaviors.Apply(enabled ? WithCommaClosers(original) : original);
	}

	private void HandleViewOpened(object? sender, DocumentViewEventArgs e)
		=> Attach(e.View);

	private void HandleViewClosing(object? sender, DocumentViewEventArgs e)
		=> _ = _originals.Remove(e.View);

	private void Attach(ScriptEditorView view)
	{
		if (view.ScriptLanguage.Id != TrxLanguage.LanguageId || _originals.ContainsKey(view))
			return;

		LanguageConfiguration original = view.Behaviors.Configuration;

		_originals[view] = original;

		if (_settings.Get(TrxSettings.AutoAddCommas))
			view.Behaviors.Apply(WithCommaClosers(original));
	}
}
