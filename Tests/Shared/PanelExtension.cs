#nullable enable

namespace TestSupport;

/// <summary>
/// The source of an extension with a panel and windows of its own, whose content fails when a test asks for it.
/// </summary>
internal static class PanelExtension
{
    /// <summary>
    /// The source. The content of the panel is a <c>Canvas</c> whose <c>Tag</c> says what to fail with; its first child is a text box and its second one a button that does what its own <c>Tag</c> says.
    /// The content of the panel <c>tips</c> is one that the extension keeps, and it also gives it to the window <c>tip</c>.
    /// The extension shows a message for each content that it makes and that ends.
    /// </summary>
    public const string Code = """
        using System.Windows;
        using System.Windows.Controls;
        using System.Windows.Markup;
        using System.Windows.Media;
        using TombLib.Extensions.Wpf;
        #pragma warning disable TESUITE005

        public sealed class Entry(IExtensionPanels panels, IExtensionWindows windows, IExtensionMessages messages, IExtensionQuestions questions, IProgram program) : IExtension
        {
            private readonly Lazy<TextBlock> _tip = new(() => new TextBlock { Text = "A tip" });

            public void Register(IExtensionRegistration registration)
            {
                panels.Add(new ExtensionPanel("notes", "My_Notes", Create));
                panels.Add(new ExtensionPanel("tips", "Tips", _ => _tip.Value) { Side = PanelSide.Left, IsShownAtFirst = true });
                panels.Add(new ExtensionPanel("broken", "Broken", _ => throw new FormatException("No content.")) { Side = PanelSide.Bottom });
                Add("Early", () => panels.Add(new ExtensionPanel("late", "Late", Create)));
                Add("ShowPanel", async () => messages.Show((await panels.ShowAsync("notes")).Kind + " " + panels.IsShown("notes")));
                Add("HidePanel", async () => messages.Show((await panels.HideAsync("notes")).Kind + " " + panels.IsShown("notes")));
                Add("Window", async () => Tell(await windows.ShowAsync(MakeWindow())));
                Add("BrokenWindow", async () => Tell(await windows.ShowAsync(MakeWindow() with { Name = "other", Create = _ => null! })));
                Add("SharedWindow", async () => Tell(await windows.ShowAsync(new ExtensionWindow("tip", "Tip", _ => _tip.Value))));
                Add("XamlWindow", async () => Tell(await windows.ShowAsync(new ExtensionWindow("xaml", "From XAML", _ => ReadXaml()))));
                Add("Dialog", async () => Tell(await windows.ShowDialogAsync(MakeWindow())));
                Add("Cancelled", async () =>
                {
                    using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

                    try
                    {
                        Tell(await windows.ShowDialogAsync(MakeWindow(), cancellation.Token));
                    }
                    catch (OperationCanceledException)
                    {
                        messages.Show("cancelled");
                    }
                });
                program.Ending += _ => { messages.Show("ending"); return Task.CompletedTask; };

                void Add(string name, Action action)
                    => registration.Add(new ExtensionCommand(name, name, _ => { action(); return Task.CompletedTask; }));
            }

            private void Tell(ShowOutcome outcome)
                => messages.Show(outcome.Kind + " " + outcome.Refusal);

            private FrameworkElement Create(PanelPlace place)
            {
                var content = new Content(messages, panels);

                messages.Show("made");
                place.CancellationToken.Register(() => messages.Show("cancelled"));

                return content;
            }

            // With a type of the extension, a binding to it, and a color of the program.
            private static FrameworkElement ReadXaml()
                => (FrameworkElement)XamlReader.Parse(
                    "<StackPanel xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'"
                    + " xmlns:own='clr-namespace:Own;assembly=" + typeof(Own.Meter).Assembly.GetName().Name + "'>"
                    + "<own:Meter x:Name='meter' Value='5' /><TextBlock Text='{Binding Value, ElementName=meter}' Foreground='{DynamicResource " + ProgramResources.Text + "}' /></StackPanel>");

            private ExtensionWindow MakeWindow()
            {
                bool canClose = false;

                return new("window", "My window", opened =>
                {
                    var accept = new Button { Name = "accept" };
                    var ask = new Button { Name = "ask" };
                    var free = new Button { Name = "free" };

                    accept.Click += (_, _) => opened.Close(isAccepted: true);
                    free.Click += (_, _) => canClose = true;
                    ask.Click += async (_, _) => messages.Show("asked " + (await questions.AskAsync(new MessageQuestion("Sure?"))).Kind);
                    opened.CancellationToken.Register(() => messages.Show("window ended"));

                    return new StackPanel { Children = { accept, ask, free } };
                })
                {
                    Size = new Size(300, 200),
                    CanClose = () => { messages.Show("may close: " + canClose); return canClose; }
                };
            }
        }

        public sealed class Content : Canvas, IDisposable
        {
            private readonly IExtensionMessages _messages;

            public Content(IExtensionMessages messages, IExtensionPanels panels)
            {
                _messages = messages;

                var button = new Button();

                button.Click += async (_, _) =>
                {
                    switch (button.Tag)
                    {
                        case "throw": throw new FormatException("In a click.");
                        case "later": await Task.Delay(20); throw new FormatException("After an await.");
                        case "misuse": await panels.ShowAsync("absent"); break;
                        case Action action: action(); break;
                    }
                };

                IsVisibleChanged += (_, _) =>
                {
                    if (Tag as string == (IsVisible ? "show" : "hide"))
                        throw new FormatException("In IsVisibleChanged.");
                };

                Background = Brushes.Transparent;
                Children.Add(new TextBox { Width = 100 });
                Children.Add(button);
            }

            public void Dispose()
            {
                _messages.Show("disposed");

                if (Tag as string == "dispose")
                    throw new FormatException("In Dispose.");
            }

            protected override Size MeasureOverride(Size size)
                => Tag as string == "measure" ? throw new FormatException("In Measure.") : base.MeasureOverride(size);

            protected override void OnRender(DrawingContext context)
            {
                if (Tag as string == "render")
                    throw new FormatException("In OnRender.");

                base.OnRender(context);
            }
        }

        namespace Own
        {
            public sealed class Meter : FrameworkElement
            {
                public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(int), typeof(Meter));

                public int Value
                {
                    get => (int)GetValue(ValueProperty);
                    set => SetValue(ValueProperty, value);
                }
            }
        }
        """;
}
