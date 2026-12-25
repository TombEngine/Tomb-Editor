using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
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
	/// Gets a value indicating whether the page holds something of the user that is in no file yet, so that a program that ends without asking would lose it.
	/// </summary>
	public virtual bool HasUnsavedWork => false;

	/// <summary>
	/// Settles what the page holds of the user before the project closes, or before something takes the user to another page to ask there. The page saves what it can, and asks about the rest.
	/// </summary>
	/// <param name="isClosing"><see langword="true"/> when the project closes, so that what the page still holds afterwards is lost.</param>
	/// <returns><see langword="true"/> to go on; <see langword="false"/> when the user wants to stay on the page, which then is in front of its project and holds everything as it was.</returns>
	public virtual Task<bool> RequestLeaveAsync(bool isClosing)
		=> Task.FromResult(true);

	/// <summary>
	/// Lets go of what the page registered outside itself (the messages of the session). The session calls it once for each page: when it ends, for the pages that its factory kept, and when it
	/// moves away from a page that its factory does not keep (that page is made again for each visit). A page that registers nothing has nothing to do.
	/// </summary>
	public virtual void Dispose()
		=> GC.SuppressFinalize(this);
}
