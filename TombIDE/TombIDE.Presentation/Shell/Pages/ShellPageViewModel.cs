using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using TombIDE.Presentation.Shell.Notices;

namespace TombIDE.Presentation.Shell.Pages;

/// <summary>
/// The view model of a page of the shell: what the main region shows for a session (a mode page of the sidebar, a sub-page of the Level Manager). A page is one view model; the
/// WPF layer maps its type to a view with a <c>DataTemplate</c>.
/// </summary>
public abstract class ShellPageViewModel : ObservableObject, IDisposable
{
	private string _title = string.Empty;

	/// <summary>Gets or sets the heading of the page.</summary>
	public string Title
	{
		get => _title;
		set => SetProperty(ref _title, value);
	}

	/// <summary>
	/// Gets the notices that the page adds to the notice region of the shell (the notice that the open converted the project file, the state of the engine), in the order that they show. A page
	/// raises <c>PropertyChanged</c> for this property when the list changes; it never shows a notice on its own surface.
	/// </summary>
	public virtual IReadOnlyList<NoticeViewModel> Notices => [];

	/// <summary>
	/// Gets a value indicating whether the session can go to another page, or close, now. A page whose operation runs (an engine update, an archive, a level that is made) keeps the session on
	/// it until the operation ends or is canceled, so that the operation is never left without its page or started a second time from a new one.
	/// </summary>
	public virtual bool CanLeave => true;

	/// <summary>
	/// Lets go of what the page registered outside itself (the messages of the session). The session calls it once for each page: when it ends, for the pages that its factory kept, and when it
	/// moves away from a page that its factory does not keep (that page is made again for each visit). A page that registers nothing has nothing to do.
	/// </summary>
	public virtual void Dispose()
		=> GC.SuppressFinalize(this);
}
