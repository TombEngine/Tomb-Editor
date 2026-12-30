using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.Dialogs;
using System.ComponentModel;
using TombLib.GeometryIO;
using TombLib.Services.Abstract;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.ViewModels;

namespace TombLib.Tests.ViewModels;

/// <summary>The question for the settings of a 3D file: it starts on the preset used last and gives the one that was chosen, or nothing when the user cancels.</summary>
[TestClass]
public sealed class GeometrySettingsPromptTests
{
	private static readonly IReadOnlyList<IOGeometrySettingsPreset> s_presets =
	[
		new("Default", new IOGeometrySettings { Scale = 1.0f }),
		new("Large", new IOGeometrySettings { Scale = 2.0f }),
		new("Small", new IOGeometrySettings { Scale = 0.5f })
	];

	private readonly Mock<IDialogService> _dialogs = new();
	private readonly INotifyPropertyChanged _owner = Mock.Of<INotifyPropertyChanged>();
	private string? _startedOn;

	[TestInitialize]
	public void TestInitialize()
	{
		var presetFiles = new Mock<ICustomGeometrySettingsPresetIOService>();
		var texts = new Mock<ILocalizationService>();

		presetFiles.Setup(static files => files.LoadPresets(It.IsAny<string>())).Returns(new GeometryPresetsLoadResult([]));
		texts.Setup(static text => text.WithKeysFor(It.IsAny<INotifyPropertyChanged>())).Returns(texts.Object);
		texts.Setup(static text => text[It.IsAny<string>()]).Returns<string>(static key => key);

		ServiceLocator.Configure(new ServiceCollection()
			.AddSingleton(presetFiles.Object).AddSingleton(texts.Object).AddSingleton(_dialogs.Object).AddSingleton(Mock.Of<IMessageService>())
			.BuildServiceProvider());
	}

	[TestMethod]
	public async Task AnAcceptedWindow_GivesTheChosenPreset_AfterItStartedOnTheLastOne()
	{
		Answer(true);

		GeometrySettingsChoice? choice = await GeometrySettingsPrompt.AskAsync(s_presets, new IOGeometryInternalSettings { Export = true }, "Large", _dialogs.Object, _owner);

		Assert.AreEqual("Large", _startedOn);
		Assert.AreEqual("Small", choice?.Preset);
		Assert.AreEqual(0.5f, choice?.Settings.Scale);
	}

	[TestMethod]
	public async Task WithoutALastPreset_TheWindowStartsOnTheFirstOne()
	{
		Answer(true);

		await GeometrySettingsPrompt.AskAsync(s_presets, new IOGeometryInternalSettings(), null, _dialogs.Object, _owner);

		Assert.AreEqual("Default", _startedOn);
	}

	[TestMethod]
	public async Task ACancelledWindow_GivesNothing()
	{
		Answer(false);

		Assert.IsNull(await GeometrySettingsPrompt.AskAsync(s_presets, new IOGeometryInternalSettings(), "Large", _dialogs.Object, _owner));
	}

	// The user takes the last preset and then accepts the window or cancels it.
	private void Answer(bool accepted)
		=> _dialogs.Setup(dialogs => dialogs.ShowDialogAsync(_owner, It.IsAny<IDialogViewModel<bool>>(), It.IsAny<DialogOptions?>()))
			.Callback<INotifyPropertyChanged?, IDialogViewModel<bool>, DialogOptions?>((_, dialog, _) =>
			{
				var window = (GeometryIOSettingsWindowViewModel)dialog;

				_startedOn = window.SelectedPreset?.Name;
				window.SelectPreset("Small");
			})
			.ReturnsAsync(accepted);
}
