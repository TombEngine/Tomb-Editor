#nullable enable

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombLib.WPF.Dialogs;
using TombLib.WPF.ViewModels;

namespace TombLib.WPF.Features.AnimatedTextures
{
    public partial class AnimatedTexturesWindow : DialogView
    {
        private AnimatedTexturesWindowViewModel? _viewModel;

        public AnimatedTexturesWindow()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            Loaded += OnLoaded;
            Closed += OnClosed;
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            Detach();

            _viewModel = e.NewValue as AnimatedTexturesWindowViewModel;
            if (_viewModel == null)
                return;

            _viewModel.InputRequested += OnInputRequested;
            _viewModel.TextureMap.MouseDown += OnTextureMapMouseDown;
        }

        // Attach the externally-created texture map only once the window has its HwndSource, so the
        // hosted control (and the window) get the correct per-monitor DPI context. Attaching it earlier
        // (in DataContextChanged, before the window is shown) corrupted the popup coordinate transform.
        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null && !ReferenceEquals(textureMapContainer.Child, _viewModel.TextureMap))
                textureMapContainer.Child = _viewModel.TextureMap;

            Dispatcher.BeginInvoke(new Action(() => _viewModel?.ResetMapView()), System.Windows.Threading.DispatcherPriority.Loaded);

            // Make sure the first available set is selected on first show. The VM ctor already
            // does this, but binding evaluation order can leave the ComboBox with no selection
            // when ItemsSource resolves after SelectedItem.
            if (_viewModel != null && _viewModel.SelectedSet == null && _viewModel.Sets.Count > 0)
                _viewModel.SelectedSet = _viewModel.Sets[0];
        }

        // The VM cannot show windows itself, so it raises a request and the view answers it here.
        private void OnInputRequested(object? sender, TextInputRequest e)
        {
            var viewModel = new InputBoxWindowViewModel(e.Title, e.Label, e.Value, allowEmpty: true);
            if (DialogHost.Show(viewModel, HostWindow))
                e.Accept(viewModel.Value);
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);

            // N adds the selected texture area as a frame (WinForms ProcessCmdKey), unless text is being typed.
            if (e.Key != Key.N || Keyboard.Modifiers != ModifierKeys.None || Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase or System.Windows.Controls.ComboBox)
                return;

            if (_viewModel?.AddFrameCommand.CanExecute(null) == true)
                _viewModel.AddFrameCommand.Execute(null);

            e.Handled = true;
        }

        // The number reaches the frame when the cell is left, not when the whole row is, so a window that closes meanwhile does not lose it.
        private void FramesGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.EditAction == DataGridEditAction.Commit && e.EditingElement is TextBox textBox)
                textBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        }

        private void FramesGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject source && System.Windows.Media.VisualTreeHelper.GetParent(source) is not null)
                _viewModel?.ShowSelectedFrameCommand.Execute(null);
        }

        private void OnTextureMapMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2 &&
                _viewModel?.AddFrameCommand.CanExecute(null) == true)
            {
                _viewModel.AddFrameCommand.Execute(null);
            }
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            _viewModel?.OnWindowClosed();
            Detach();
            textureMapContainer.Child = null;
        }

        private void Detach()
        {
            if (_viewModel == null)
                return;

            _viewModel.InputRequested -= OnInputRequested;
            _viewModel.TextureMap.MouseDown -= OnTextureMapMouseDown;
        }
    }
}
