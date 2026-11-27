using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace TombIDE.Presentation.Shell.Loading;

/// <summary>
/// The loading surface of a project that is being opened (design V08, [SHELL-STARTUP-LOAD]): the shell frame is there at once, and the content area shows what the project is doing before it can be
/// used: the game executable and the name of the project, the progress, the step that runs, the steps that are done and the ones that wait, Cancel, and the notice that the project file was converted.
/// </summary>
public sealed class LoadingViewModel : ObservableObject
{
	private double _progress;
	private string _currentText;

	/// <summary>
	/// Creates the view model.
	/// </summary>
	/// <param name="title">The heading, such as "Opening Sunken Archive".</param>
	/// <param name="subtitle">The path of the project and its engine.</param>
	/// <param name="executablePath">The game executable whose icon the surface shows, or <see langword="null"/> when the project has none.</param>
	/// <param name="steps">The steps, in the order that they run.</param>
	/// <param name="initialText">What the line under the progress says before the first step.</param>
	/// <param name="notice">The notice that the project file was converted, or <see langword="null"/>.</param>
	/// <param name="cancel">What Cancel does: the shell stops the start and closes the project.</param>
	public LoadingViewModel(
		string title,
		string subtitle,
		string? executablePath,
		IReadOnlyList<StartupStepViewModel> steps,
		string initialText,
		ConversionNoticeViewModel? notice,
		Action cancel)
	{
		Title = title;
		Subtitle = subtitle;
		ExecutablePath = executablePath;
		Steps = steps;
		Notice = notice;
		_currentText = initialText;

		CancelCommand = new RelayCommand(cancel);
	}

	/// <summary>Gets the heading, such as "Opening Sunken Archive".</summary>
	public string Title { get; }

	/// <summary>Gets the path of the project and its engine.</summary>
	public string Subtitle { get; }

	/// <summary>Gets the game executable whose icon the surface shows, or <see langword="null"/> when the project has none.</summary>
	public string? ExecutablePath { get; }

	/// <summary>Gets the steps, in the order that they run.</summary>
	public IReadOnlyList<StartupStepViewModel> Steps { get; }

	/// <summary>Gets the notice that the project file was converted, or <see langword="null"/> when it was not.</summary>
	public ConversionNoticeViewModel? Notice { get; }

	/// <summary>Gets a value indicating whether there is a notice to show.</summary>
	public bool HasNotice => Notice is not null;

	/// <summary>Gets how far the start is, from 0 to 100.</summary>
	public double Progress
	{
		get => _progress;
		private set => SetProperty(ref _progress, value);
	}

	/// <summary>Gets the line under the progress: what the step that runs is doing.</summary>
	public string CurrentText
	{
		get => _currentText;
		private set => SetProperty(ref _currentText, value);
	}

	/// <summary>Cancels the start: the shell stops it, closes the project and goes back to the start page.</summary>
	public ICommand CancelCommand { get; }

	/// <summary>
	/// Marks a step as the one that runs.
	/// </summary>
	/// <param name="step">The step.</param>
	/// <param name="currentText">What the line under the progress says now.</param>
	internal void Begin(StartupStepViewModel step, string currentText)
	{
		step.State = StartupStepState.Current;
		CurrentText = currentText;
	}

	/// <summary>
	/// Marks a step as done.
	/// </summary>
	/// <param name="step">The step.</param>
	/// <param name="detail">What the step found, which the list shows after its text, or <see langword="null"/>.</param>
	internal void Complete(StartupStepViewModel step, string? detail = null)
	{
		step.Detail = detail;
		step.State = StartupStepState.Done;

		Progress = 100.0 * Steps.Count(static candidate => candidate.State == StartupStepState.Done) / Steps.Count;
	}
}
