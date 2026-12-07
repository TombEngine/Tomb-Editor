using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Dialogs.Wpf;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using TombLib.WPF;
using TombLib.WPF.Controls.Rendering;
using TombLib.WPF.Dialogs;
using TombLib.WPF.ViewModels;
using TombLib.WPF.Views;

namespace TombLib.Test;

[TestClass]
public class DialogServiceTests
{
    [TestMethod]
    public void TheHostGivesADialogWithNoOwnerAndNoRegisteredNativeOwnerNoNativeOwnerAtAll()
    {
        StaTest.Run(() =>
        {
            IntPtr previous = DialogOwner.Handle;
            DialogOwner.Register(IntPtr.Zero);

            try
            {
                var host = new DialogHost(new DialogCatalog(), CreateService(_ => { }));

                (_, DialogOptions options) = host.Prepare(new TestDialog(), owner: null, placement: null);

                Assert.IsNull(options.NativeOwner, "A zero handle names no window: a native owner of it would win over the owner that the service finds, and the dialog would open unowned.");
            }
            finally
            {
                DialogOwner.Register(previous);
            }
        });
    }

    [TestMethod]
    public void ADialogWithNoRegisteredOwnerGetsNoNativeOwnerSoTheServiceFindsAWindowOfTheApplication()
    {
        Assert.IsNull(DialogOwner.NativeOwnerOf(IntPtr.Zero), "A zero handle names no window: a native owner of it would win over the owner that the service finds.");

        Assert.IsNotNull(DialogOwner.NativeOwnerOf(new IntPtr(0x1234)));
    }

    [TestMethod]
    public void CatalogLocatesSharedAndApplicationViews()
    {
        StaTest.Run(() => {
            var catalog = new DialogCatalog();
            var applicationView = new TestView();

            _ = catalog.Locator.Register<TestDialog>(() => applicationView, framed: false);

            Assert.IsInstanceOfType(catalog.Locator.Locate(CreateUninitialized<InputBoxWindowViewModel>()), typeof(InputBoxWindow));
            Assert.IsInstanceOfType(catalog.Locator.Locate(CreateUninitialized<GeometryIOSettingsWindowViewModel>()), typeof(GeometryIOSettingsWindow));
            Assert.AreSame(applicationView, catalog.Locator.Locate(new TestDialog()));
            Assert.IsFalse(catalog.Locator.IsFramed(typeof(TestDialog)));
        });
    }

    [TestMethod]
    public void CatalogGivesTheRegisteredOptionsAndTheDefaultsToTheOthers()
    {
        StaTest.Run(() => {
            var catalog = new DialogCatalog();
            var options = new DialogOptions { CanResize = true, MinWidth = 300.0, MinHeight = 200.0 };

            _ = catalog.Add<TestDialog, TestView>(options);

            Assert.AreSame(options, catalog.OptionsFor(new TestDialog()));
            Assert.AreSame(DialogOptions.Default, catalog.OptionsFor(new OtherDialog()));

            // The preset dialog could only be minimized, never resized, and the material editor kept its opening size as the smallest one.
            Assert.IsFalse(catalog.OptionsFor(CreateUninitialized<GeometryIOSettingsWindowViewModel>()).CanResize);

            DialogOptions material = catalog.OptionsFor(CreateUninitialized<MaterialEditorWindowViewModel>());

            Assert.IsTrue(material.CanResize);
            Assert.AreEqual(537.0, material.MinWidth);
            Assert.AreEqual(724.0, material.MinHeight);
        });
    }

    [TestMethod]
    public void ModalResultClosesOnceAndTellsTheViewModel()
    {
        StaTest.Run(() => {
            var model = new TestDialog();
            var service = CreateService(view => view.Loaded += (_, _) => view.Dispatcher.BeginInvoke(new Action(model.Complete)));

            Assert.IsTrue(service.ShowDialog(null, model));
            Assert.AreEqual(true, model.DialogResult);
            Assert.AreEqual(1, model.ClosedCount);
        });
    }

    [TestMethod]
    public void ClosingTheWindowOfADialogThatRefusesKeepsItOpenUntilItAllows()
    {
        StaTest.Run(() => {
            var model = new TestDialog { AllowClose = false };
            var wasOpenAfterRefusal = false;
            var service = CreateService(view => view.Loaded += (_, _) => view.Dispatcher.BeginInvoke(new Action(() => {
                var window = Window.GetWindow(view)!;

                window.Close();
                wasOpenAfterRefusal = window.IsVisible;
                model.AllowClose = true;
                window.Close();
            })));

            Assert.IsFalse(service.ShowDialog(null, model));
            Assert.IsTrue(wasOpenAfterRefusal);
            Assert.IsNull(model.DialogResult);
            Assert.AreEqual(2, model.CanCloseCount);
        });
    }

    [TestMethod]
    public void ViewReportsTheEndOfItsWindow()
    {
        StaTest.Run(() => {
            var model = new TestDialog();
            var closedCount = 0;
            var service = CreateService(view => {
                view.Closed += (_, _) => closedCount++;
                view.Loaded += (_, _) => view.Dispatcher.BeginInvoke(new Action(model.Complete));
            });

            _ = service.ShowDialog(null, model);

            Assert.AreEqual(1, closedCount);
        });
    }

    [TestMethod]
    public void ViewGivesItsWindowTheSizeThatTheWindowOfTheDialogHad()
    {
        StaTest.Run(() => {
            var model = new TestDialog();
            Size size = default;
            SizeToContent sizeToContent = SizeToContent.WidthAndHeight;
            double maxHeight = 0.0;
            var service = CreateService(view => {
                view.WindowWidth = 300.0;
                view.WindowHeight = 200.0;
                view.WindowMaxHeight = 250.0;
                view.Loaded += (_, _) => view.Dispatcher.BeginInvoke(new Action(() => {
                    var window = Window.GetWindow(view)!;

                    size = new Size(window.ActualWidth, window.ActualHeight);
                    sizeToContent = window.SizeToContent;
                    maxHeight = window.MaxHeight;
                    model.Complete();
                }));
            });

            Assert.IsTrue(service.ShowDialog(null, model));
            Assert.AreEqual(new Size(300.0, 200.0), size);
            Assert.AreEqual(SizeToContent.Manual, sizeToContent);
            Assert.AreEqual(250.0, maxHeight);
        });
    }

    [TestMethod]
    public void DialogThatNothingOwnsHasATaskbarButtonAndNoIcon()
    {
        StaTest.Run(() => {
            var model = new TestDialog();
            bool? showInTaskbar = null;
            bool hasIcon = true;
            nint parkingOwner = -1;
            var service = CreateService(view => view.Loaded += (_, _) => view.Dispatcher.BeginInvoke(new Action(() => {
                var window = Window.GetWindow(view)!;

                showInTaskbar = window.ShowInTaskbar;
                hasIcon = window.Icon is not null;
                parkingOwner = new System.Windows.Interop.WindowInteropHelper(window).Owner;
                model.Complete();
            })));

            Assert.IsTrue(service.ShowDialog(null, model));
            Assert.AreEqual(true, showInTaskbar);
            Assert.AreEqual((nint)0, parkingOwner, "The window left the hidden owner that keeps a window off the taskbar.");
            Assert.IsFalse(hasIcon);
        });
    }

    [TestMethod]
    public void ViewWithNoFocusedElementTakesTheFocusSoItsKeyBindingsAnswer()
    {
        StaTest.Run(() => {
            var model = new TestDialog();
            object? focused = null;
            TestView? shownView = null;
            var service = CreateService(view => {
                shownView = view;
                view.Loaded += (_, _) => view.Dispatcher.BeginInvoke(new Action(() => {
                    focused = System.Windows.Input.FocusManager.GetFocusedElement(Window.GetWindow(view)!);
                    model.Complete();
                }));
            });

            Assert.IsTrue(service.ShowDialog(null, model));
            Assert.AreSame(shownView, focused);
        });
    }

    [TestMethod]
    public void ModalOwnerIsTheWindowThatTheResolverFindsForTheOwnerViewModel()
    {
        StaTest.Run(() => {
            var ownerModel = new TestDialog();
            var owner = CreateWindow();
            owner.Content = new Grid { Children = { new UserControl { DataContext = ownerModel } } };
            owner.Show();

            try
            {
                var model = new TestDialog();
                Window? observedOwner = null;
                var service = CreateService(
                    view => view.Loaded += (_, _) => view.Dispatcher.BeginInvoke(new Action(() => {
                        observedOwner = Window.GetWindow(view)!.Owner;
                        model.Complete();
                    })),
                    new FixedOwnerResolver(ownerModel, owner));

                Assert.IsTrue(service.ShowDialog(ownerModel, model));
                Assert.AreSame(owner, observedOwner);
            }
            finally
            {
                owner.Close();
            }
        });
    }

    [TestMethod]
    public void ServiceCloseEndsItsDialogWithTheDismissedResult()
    {
        StaTest.Run(() => {
            var model = new TestDialog();
            DialogService? service = null;

            service = CreateService(view => view.Loaded += (_, _) => view.Dispatcher.BeginInvoke(new Action(() => Assert.IsTrue(service!.Close(model)))));

            Assert.IsFalse(service.ShowDialog(null, model));
            Assert.IsNull(model.DialogResult);
            Assert.AreEqual(1, model.ClosedCount);
        });
    }

    [TestMethod]
    public void ClosingAnUnknownModelPreservesOtherWindows()
    {
        StaTest.Run(() => {
            var owner = CreateWindow();
            owner.DataContext = new TestDialog();
            owner.Show();

            try
            {
                Assert.IsFalse(new DialogService(new DialogViewLocator()).Close(new TestDialog()));
                Assert.IsTrue(owner.IsVisible);
            }
            finally
            {
                owner.Close();
            }
        });
    }

    [TestMethod]
    public void NativeViewportHandleResolvesItsOwningWpfWindow()
    {
        StaTest.Run(() => {
            using var viewport = new RenderingPanel();
            var owner = CreateWindow();
            owner.Content = viewport;
            owner.Show();

            try
            {
                Assert.AreSame(owner, WPFUtils.GetOwnerWindow(viewport.Handle));
            }
            finally
            {
                owner.Close();
            }
        });
    }

    private static DialogService CreateService(Action<TestView> configure, IDialogOwnerResolver<Window>? ownerResolver = null)
    {
        var view = new TestView();

        configure(view);

        var locator = new DialogViewLocator().Register<TestDialog>(() => view, framed: false);

        return new DialogService(locator, ownerResolver, DialogHost.ServiceOptions);
    }

    // The view models of the shared dialogs resolve services in their constructors, which a unit test has not registered.
    private static T CreateUninitialized<T>()
        where T : class
        => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private static Window CreateWindow() => ConfigureOffscreen(new Window { Width = 100.0, Height = 80.0 });

    private static Window ConfigureOffscreen(Window window)
    {
        window.Left = -30000.0;
        window.Top = -30000.0;
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        return window;
    }

    private sealed class TestView : DialogView
    {
        public TestView()
            => Width = 120.0;
    }

    private sealed class TestDialog : DialogViewModel
    {
        public bool AllowClose { get; set; } = true;

        public int CanCloseCount { get; private set; }

        public int ClosedCount { get; private set; }

        public void Complete()
            => RequestClose(true);

        public override bool CanClose()
        {
            CanCloseCount++;

            return AllowClose;
        }

        public override void OnClosed()
            => ClosedCount++;
    }

    private sealed class OtherDialog : DialogViewModel;

    // The application of a unit test has no windows to search, so the resolver answers for one view model.
    private sealed class FixedOwnerResolver(INotifyPropertyChanged viewModel, Window window) : IDialogOwnerResolver<Window>
    {
        public Window? Resolve(INotifyPropertyChanged candidate)
            => ReferenceEquals(candidate, viewModel) ? window : null;
    }
}
