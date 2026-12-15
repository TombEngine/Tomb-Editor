using System.Windows.Input;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// An onboarding tile (design R4: the three tiles of the start page, and the tiles of the empty lists of the Level Manager and the Plugin Manager): a picture, a title, one muted line and the
/// command that it runs.
/// </summary>
/// <param name="Title">The title, at 13 px semibold.</param>
/// <param name="Text">The muted line under the title.</param>
/// <param name="IconKey">The key of the icon of <c>TombLib.Icons</c> that the tile shows at 32 px (<c>General/plus_math</c>).</param>
/// <param name="Command">What the tile does.</param>
/// <param name="AutomationId">The automation id of the tile, for the tests of the real application.</param>
/// <param name="IsOnLowPane">Whether the tile sits in a Low pane (the empty list of the Level Manager): it takes the normal tone then, so that it shows against the pane (design V12). The tiles of the
/// start page sit on the page and have the Low tone.</param>
public sealed record ShellTileViewModel(string Title, string Text, string IconKey, ICommand Command, string AutomationId, bool IsOnLowPane = false);
