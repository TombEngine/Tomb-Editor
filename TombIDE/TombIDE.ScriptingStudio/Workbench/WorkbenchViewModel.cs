using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// The presentation state of the workbench window: whether the toolbar row and the status bar show. The menu, the toolbar and the docked content are
/// controls that the workbench factory builds from the command surface, so they are not state of this model.
/// </summary>
internal sealed partial class WorkbenchViewModel : ObservableObject, IDisposable
{
	private readonly IDisposable _toolbarSubscription;
	private readonly IDisposable _statusBarSubscription;

	[ObservableProperty]
	private bool _isToolbarVisible;

	[ObservableProperty]
	private bool _isStatusBarVisible;

	/// <summary>
	/// Initializes a new instance of the <see cref="WorkbenchViewModel"/> class.
	/// </summary>
	/// <param name="settings">The settings, which hold the visibility of the toolbar.</param>
	/// <param name="dispatcher">The UI dispatcher; a setting can change on any thread.</param>
	public WorkbenchViewModel(ISettings settings, IUiDispatcher dispatcher)
	{
		_isToolbarVisible = settings.Get(StudioSettings.WorkbenchToolbarVisible);
		_toolbarSubscription = settings.Subscribe(StudioSettings.WorkbenchToolbarVisible, visible => dispatcher.Post(() => IsToolbarVisible = visible));
		_isStatusBarVisible = settings.Get(StudioSettings.WorkbenchStatusBarVisible);
		_statusBarSubscription = settings.Subscribe(StudioSettings.WorkbenchStatusBarVisible, visible => dispatcher.Post(() => IsStatusBarVisible = visible));
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_toolbarSubscription.Dispose();
		_statusBarSubscription.Dispose();
	}
}
