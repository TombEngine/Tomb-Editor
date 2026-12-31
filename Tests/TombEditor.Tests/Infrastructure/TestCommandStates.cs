using Microsoft.Extensions.DependencyInjection;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Tests.Surfaces;

namespace TombEditor.Tests.Infrastructure;

/// <summary>The rules of the commands for the tests that read which commands have a rule and not what it answers.</summary>
internal static class TestCommandStates
{
    /// <summary>Creates the rules over the services of a program in which no level is open.</summary>
    /// <returns>The rules.</returns>
    public static InteractiveCommandStates CreateWithoutLevel()
    {
        var services = new ServiceCollection();

        services.AddSingleton(TestSettings.Create());
        services.AddSingleton<IClipboardQuery>(new SurfaceRig.FakeClipboard());
        services.AddLocatedDialogServices().AddTombEditorState();

        return ActivatorUtilities.CreateInstance<InteractiveCommandStates>(services.BuildServiceProvider());
    }
}
