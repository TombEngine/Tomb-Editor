using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// The dialog, message and picker services that the code of the editor resolves through the service locator, as strict fakes: a call counts and throws, so a command that must show nothing
/// fails at the first box and the count says whether anything asked. The previous provider is put back afterwards.
/// </summary>
internal sealed class StrictDialogServices : IDisposable
{
    private readonly IServiceProvider? _previous = ServiceLocator.Current;
    private readonly Mock<IMessageService> _messages = new(MockBehavior.Strict);
    private readonly Mock<IDialogService> _dialogs = new(MockBehavior.Strict);
    private readonly Mock<IColorPickerService> _pickers = new(MockBehavior.Strict);

    /// <summary>Initializes a new instance of the <see cref="StrictDialogServices"/> class and makes the fakes the services of the locator.</summary>
    public StrictDialogServices()
    {
        ServiceLocator.Configure(new ServiceCollection()
            .AddSingleton<ILocalizationService>(_ => new LocalizationService())
            .AddSingleton(_messages.Object)
            .AddSingleton(_dialogs.Object)
            .AddSingleton(_pickers.Object)
            .BuildServiceProvider());
    }

    /// <summary>Gets the number of calls that the fakes received.</summary>
    public int Calls
        => _messages.Invocations.Count + _dialogs.Invocations.Count + _pickers.Invocations.Count;

    /// <inheritdoc/>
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
