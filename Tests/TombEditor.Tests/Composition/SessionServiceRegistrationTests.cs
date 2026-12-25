using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.CodeAnalysis;
using TombEditor.Composition;
using TombEditor.Sessions;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The services of a level session hear messages on the channel of their session only (<see cref="LevelSessionChannel"/>). One that registered without a channel would free its place
/// among the views when its level closes, and the next tool window that opens would take that place and hear a change before the views do.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SessionServiceRegistrationTests
{
    [TestMethod]
    public void NoServiceOfALevelSessionHearsAMessageOutsideTheChannelOfItsSession()
    {
        var services = new ServiceCollection();
        var messenger = new RegistrationLog();
        ISettings settings = TestSettings.Quiet();

        services.AddSingleton<IMessenger>(messenger);
        services.AddSingleton(settings);
        services.AddTombEditorState();

        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        Editor? previousEditor = Editor.Instance;
        var editor = new Editor(new ImmediateSynchronizationContext(), settings, Level.CreateSimpleLevel(), EditorServices.From(provider));

        try
        {
            LevelSession session = provider.GetRequiredService<ILevelSessionHost>().Current!;

            object[] sessionServices = [.. services
                .Where(static service => service.Lifetime == ServiceLifetime.Scoped)
                .Select(service => session.Services.GetRequiredService(service.ServiceType))];

            string[] outside = [.. messenger.Registrations
                .Where(registration => registration.Channel != session.Id && sessionServices.Contains(registration.Recipient))
                .Select(static registration => $"{registration.Recipient.GetType().Name} hears {registration.Message.Name}")];

            Assert.IsTrue(messenger.Registrations.Any(registration => registration.Channel == session.Id && sessionServices.Contains(registration.Recipient)),
                "The registrations on the channel are found.");
            Assert.AreEqual(string.Empty, string.Join(", ", outside), "These services take a place among the views; register them with RegisterInSession.");
        }
        finally
        {
            editor.Dispose();
            Editor.Instance = previousEditor;
        }
    }

    // The messenger of the program, which also notes who registers for what, and on which session channel, if any.
    private sealed class RegistrationLog : IMessenger
    {
        private readonly IMessenger _messenger = new StrongReferenceMessenger();

        public List<(object Recipient, Type Message, Guid? Channel)> Registrations { get; } = [];

        public void Register<TRecipient, TMessage, TToken>(TRecipient recipient, TToken token, MessageHandler<TRecipient, TMessage> handler)
            where TRecipient : class
            where TMessage : class
            where TToken : IEquatable<TToken>
        {
            Registrations.Add((recipient, typeof(TMessage), token is Guid channel ? channel : null));
            _messenger.Register(recipient, token, handler);
        }

        public bool IsRegistered<TMessage, TToken>(object recipient, TToken token)
            where TMessage : class
            where TToken : IEquatable<TToken>
            => _messenger.IsRegistered<TMessage, TToken>(recipient, token);

        [return: NotNull]
        public TMessage Send<TMessage, TToken>([DisallowNull] TMessage message, TToken token)
            where TMessage : class
            where TToken : IEquatable<TToken>
            => _messenger.Send(message, token);

        public void Unregister<TMessage, TToken>(object recipient, TToken token)
            where TMessage : class
            where TToken : IEquatable<TToken>
            => _messenger.Unregister<TMessage, TToken>(recipient, token);

        public void UnregisterAll(object recipient)
            => _messenger.UnregisterAll(recipient);

        public void UnregisterAll<TToken>(object recipient, TToken token)
            where TToken : IEquatable<TToken>
            => _messenger.UnregisterAll(recipient, token);

        public void Cleanup()
            => _messenger.Cleanup();

        public void Reset()
            => _messenger.Reset();
    }
}
