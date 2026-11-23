using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Documents;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The language item of the status bar (plan phase 7): the name of the language of the active editor ("ClassicScript", "Lua", "Plain Text"), which collapses when no
/// editor is active, so it follows the document the way the build and server items follow their module.
/// </summary>
internal sealed class LanguageStatusContributor : IStatusBarContributor, IDisposable
{
	private readonly DocumentSession _documents;
	private readonly ILocalizationService _localization;
	private readonly TextBlock _text = new() { VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="LanguageStatusContributor"/> class.
	/// </summary>
	/// <param name="documents">The documents whose active editor the item follows.</param>
	/// <param name="localization">The texts of the item.</param>
	public LanguageStatusContributor(DocumentSession documents, ILocalizationService localization)
	{
		_documents = documents;
		_localization = localization;

		documents.ActiveViewChanged += HandleActiveViewChanged;

		Update();
	}

	/// <summary>
	/// Gets the text of the item, for the tests.
	/// </summary>
	public TextBlock Text => _text;

	/// <inheritdoc/>
	public IEnumerable<StatusBarSegment> CreateSegments()
	{
		yield return new StatusBarSegment("language", StatusBarZone.Right, 40, _text);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_documents.ActiveViewChanged -= HandleActiveViewChanged;
	}

	private void HandleActiveViewChanged(object? sender, EventArgs e)
		=> Update();

	private void Update()
	{
		if (_documents.ActiveView is not { } view)
		{
			_text.Visibility = Visibility.Collapsed;

			return;
		}

		_text.Text = view.ScriptLanguage.DisplayName;
		_text.ToolTip = _localization.Format("~TombIDE.StatusBar.LanguageTip", view.ScriptLanguage.DisplayName);
		_text.Margin = new Thickness(6, 0, 6, 0);
		_text.Visibility = Visibility.Visible;
	}
}
