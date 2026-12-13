using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.Dialogs;
using System.Reflection;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Undo;

/// <summary>
/// Gives the view models of the editor dialogs the services they resolve through the service locator, without any window,
/// and puts the previous provider back afterwards, also when there was none.
/// </summary>
internal sealed class DialogServiceScope : IDisposable
{
    private readonly IServiceProvider? _previous = ServiceLocator.Current;

    public DialogServiceScope()
    {
        ServiceLocator.Configure(new ServiceCollection()
            .AddSingleton<ILocalizationService>(_ => new LocalizationService())
            .AddSingleton(new Mock<IMessageService>().Object)
            .AddSingleton(new Mock<IDialogService>().Object)
            .AddSingleton(new Mock<IColorPickerService>().Object)
            .BuildServiceProvider());
    }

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
