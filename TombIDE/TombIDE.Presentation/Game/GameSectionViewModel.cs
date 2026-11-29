using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.Toolkit.Localization;
using System;
using System.Collections.Generic;
using System.Windows.Input;

namespace TombIDE.Presentation.Game;

/// <summary>
/// A section of the Game page (design U01): a 16 px title, one or two sentences that say what it is for, and "Show the details" with the rules. It is also an item of the jump bar, which
/// marks the section in view and shows the number of its problems.
/// </summary>
public abstract class GameSectionViewModel : ObservableObject
{
	private bool _isCurrent;
	private bool _isDetailsOpen;

	/// <summary>
	/// Creates the section.
	/// </summary>
	/// <param name="id">The id of the section (<see cref="GameSectionIds"/>).</param>
	/// <param name="text">The texts.</param>
	/// <param name="textKey">The key that the texts of the section start with: <c>Title</c>, <c>Guide</c> and <c>Details</c> follow it, so it ends with a dot.</param>
	protected GameSectionViewModel(string id, Localizer text, string textKey)
	{
		Id = id;
		Title = text[textKey + "Title"];
		Guide = text[textKey + "Guide"];
		Details = text[textKey + "Details"];
	}

	/// <summary>Gets the id of the section.</summary>
	public string Id { get; }

	/// <summary>Gets the title of the section, which is also the text of its item of the jump bar.</summary>
	public string Title { get; }

	/// <summary>Gets the sentences that say what the section is for.</summary>
	public string Guide { get; }

	/// <summary>Gets the rules of the section: the sizes, the formats and the transparency that the game accepts.</summary>
	public string Details { get; }

	/// <summary>Gets or sets a value indicating whether the details are shown.</summary>
	public bool IsDetailsOpen
	{
		get => _isDetailsOpen;
		set => SetProperty(ref _isDetailsOpen, value);
	}

	/// <summary>Gets or sets a value indicating whether the section is the one in view, whose item the jump bar underlines (the scroll spy of the view sets it).</summary>
	public bool IsCurrent
	{
		get => _isCurrent;
		set => SetProperty(ref _isCurrent, value);
	}

	/// <summary>Gets a value indicating whether the section is shown: the section of the images has nothing to show for an engine that has no slot, and then it is not in the jump bar either.</summary>
	public virtual bool IsVisible => true;

	/// <summary>Gets the problems of the section that count.</summary>
	public virtual IReadOnlyList<GameProblem> Problems => [];

	/// <summary>Gets the number of problems of the section, which the jump bar shows next to its title.</summary>
	public int ProblemCount => Problems.Count;

	/// <summary>Gets a value indicating whether the section has a problem.</summary>
	public bool HasProblems => ProblemCount > 0;

	/// <summary>Gets what an item of the jump bar does: it scrolls the page to the section.</summary>
	public ICommand? JumpCommand { get; internal set; }

	/// <summary>Raised when the problems of the section changed.</summary>
	public event EventHandler? ProblemsChanged;

	/// <summary>
	/// Tells the page and the jump bar that the problems of the section may have changed.
	/// </summary>
	protected void NotifyProblemsChanged()
	{
		OnPropertyChanged(nameof(Problems));
		OnPropertyChanged(nameof(ProblemCount));
		OnPropertyChanged(nameof(HasProblems));
		ProblemsChanged?.Invoke(this, EventArgs.Empty);
	}
}
