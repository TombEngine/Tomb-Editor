using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.Dialogs;
using System.Numerics;
using TombEditor.Features.Dialogs;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests;

/// <summary>
/// Gives the view models of the editor dialogs the services they resolve through the service locator, without any window unless a test asks for them,
/// and puts the previous provider back afterwards, also when there was none.
/// </summary>
/// <remarks>
/// A strict scope gives fakes that count every call and throw on it, so code that must show nothing fails at the first box and <see cref="Calls"/> says whether anything asked.
/// </remarks>
internal sealed class DialogServiceScope : IDisposable
{
    private readonly IServiceProvider? _previous = ServiceLocator.Current;
    private readonly Mock<IMessageService> _messages;
    private readonly Mock<IDialogService> _dialogs;
    private readonly Mock<IColorPickerService> _pickers;

    /// <summary>Starts the scope.</summary>
    /// <param name="strict">Whether each call of a fake throws.</param>
    /// <param name="withWindows">Whether the dialogs of the editor open as windows, for a test on the UI thread that answers them.</param>
    public DialogServiceScope(bool strict = false, bool withWindows = false)
    {
        // The titles and labels of the view models come from the language files, whichever test runs first.
        if (AppLocalization.Instance.LanguageTag is null)
            _ = AppLocalization.Instance.LoadLanguage("en");

        MockBehavior behavior = strict ? MockBehavior.Strict : MockBehavior.Default;

        _messages = new(behavior);
        _dialogs = new(behavior);
        _pickers = new(behavior);

        if (!strict)
        {
            _pickers.Setup(static service => service.PickColor(It.IsAny<Vector3>(), It.IsAny<Action<Vector3>?>())).Returns<Vector3, Action<Vector3>?>((_, tryOut) =>
            {
                if ((PickedColor ?? TriedColor) is { } color)
                    tryOut?.Invoke(color);

                return PickedColor;
            });
        }

        IServiceCollection services = new ServiceCollection()
            .AddSingleton<ILocalizationService>(_ => new LocalizationService())
            .AddSingleton(_messages.Object)
            .AddSingleton(_dialogs.Object)
            .AddSingleton(_pickers.Object);

        if (withWindows)
            services.AddDialogHost(EditorDialogCatalog.Register);

        ServiceLocator.Configure(services.BuildServiceProvider());
    }

    /// <summary>Gets the message service of the scope, which a container can register too.</summary>
    public IMessageService Messages => _messages.Object;

    /// <summary>Gets or sets the color that the color picker answers after it tried it out, or <see langword="null"/> when the user cancels it; a strict scope has no picker.</summary>
    public Vector3? PickedColor { get; set; }

    /// <summary>Gets or sets the color that the user tries out before a cancel.</summary>
    public Vector3? TriedColor { get; set; }

    /// <summary>Gets the number of calls that the three fakes received.</summary>
    public int Calls
        => _messages.Invocations.Count + _dialogs.Invocations.Count + _pickers.Invocations.Count;

    public void Dispose()
    {
        if (_previous is not null)
        {
            ServiceLocator.Configure(_previous);
            return;
        }

        // Configure takes no null, so the setter of the provider is the only way back to no provider.
        typeof(ServiceLocator).GetProperty(nameof(ServiceLocator.Current))?.SetValue(null, null);
    }
}
