using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Threading;

namespace DarkUI.WPF;

/// <summary>
/// Class that provides the Watermark attached property.
/// </summary>
/// <remarks>
/// A control shows at most one watermark: the adorner is created once, added to the adorner layer when the control is empty and loaded, and taken out when the
/// control has content or leaves the tree. A control that is loaded again (a window that is restored, a tab that is shown again, a theme refresh of its root) finds its adorner
/// and does not add another, because a second adorner would draw the text over itself.
/// </remarks>
public static class WatermarkService
{
	/// <summary>
	/// Watermark Attached Dependency Property.
	/// </summary>
	public static readonly DependencyProperty WatermarkProperty = DependencyProperty.RegisterAttached(
	   "Watermark",
	   typeof(object),
	   typeof(WatermarkService),
	   new FrameworkPropertyMetadata(null, new PropertyChangedCallback(OnWatermarkChanged)));

	// The state of each control that has a watermark: its adorner and the subscriptions, which are made once.
	private static readonly ConditionalWeakTable<Control, WatermarkState> s_states = new();

	/// <summary>
	/// Gets the Watermark property. This dependency property indicates the watermark for the control.
	/// </summary>
	/// <param name="d"><see cref="DependencyObject"/> to get the property from.</param>
	/// <returns>The value of the Watermark property.</returns>
	public static object GetWatermark(DependencyObject d)
		=> d.GetValue(WatermarkProperty);

	/// <summary>
	/// Sets the Watermark property. This dependency property indicates the watermark for the control.
	/// </summary>
	/// <param name="d"><see cref="DependencyObject"/> to set the property on.</param>
	/// <param name="value">Value of the property.</param>
	public static void SetWatermark(DependencyObject d, object value)
		=> d.SetValue(WatermarkProperty, value);

	/// <summary>
	/// Gets how many watermark adorners a control has in its adorner layer, which is <c>1</c> while the watermark shows and <c>0</c> otherwise.
	/// </summary>
	/// <param name="control">The control.</param>
	/// <returns>The number of adorners.</returns>
	public static int GetAdornerCount(Control control)
	{
		Adorner[]? adorners = AdornerLayer.GetAdornerLayer(control)?.GetAdorners(control);

		return adorners?.OfType<WatermarkAdorner>().Count() ?? 0;
	}

	/// <summary>
	/// Handles changes to the Watermark property.
	/// </summary>
	/// <param name="d"><see cref="DependencyObject"/> that fired the event.</param>
	/// <param name="e">A <see cref="DependencyPropertyChangedEventArgs"/> that contains the event data.</param>
	private static void OnWatermarkChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		var control = (Control)d;

		WatermarkState state = s_states.GetValue(control, static key => new WatermarkState(key));

		state.Attach();
		state.Adorner?.SetContent(e.NewValue);
		state.Update();
	}

	private sealed class WatermarkState
	{
		private readonly WeakReference<Control> _control;

		private bool _isAttached;

		// The layer that the adorner was added to; a control that moves to another window has another layer, and the adorner must leave the old one first.
		private AdornerLayer? _layer;

		public WatermarkState(Control control)
			=> _control = new WeakReference<Control>(control);

		public WatermarkAdorner? Adorner { get; private set; }

		// Subscribes once, however often the watermark changes.
		public void Attach()
		{
			if (_isAttached || !_control.TryGetTarget(out Control? control))
				return;

			_isAttached = true;

			control.Loaded += HandleLoaded;
			control.Unloaded += HandleUnloaded;
			control.IsVisibleChanged += HandleVisibleChanged;

			switch (control)
			{
				case TextBox textBox:
					textBox.GotKeyboardFocus += HandleChanged;
					textBox.LostKeyboardFocus += HandleChanged;
					textBox.TextChanged += HandleChanged;
					break;

				case ComboBox comboBox:
					comboBox.GotKeyboardFocus += HandleChanged;
					comboBox.LostKeyboardFocus += HandleChanged;
					break;

				case ItemsControl itemsControl:
					itemsControl.ItemContainerGenerator.ItemsChanged += HandleItemsChanged;

					// The tracker of the descriptor holds the control strongly until the handler is removed, so it is subscribed while the control is in a tree only.
					if (itemsControl.IsLoaded)
						SubscribeItemsSource(itemsControl);

					break;
			}
		}

		// Shows the watermark when the control is empty and in a tree, and takes it out otherwise.
		public void Update()
		{
			if (!_control.TryGetTarget(out Control? control))
				return;

			if (control.IsLoaded && ShouldShow(control))
				Show(control);
			else
				Remove(control);
		}

		private void Show(Control control)
		{
			AdornerLayer? layer = AdornerLayer.GetAdornerLayer(control);

			if (layer is null)
				return;

			Adorner ??= new WatermarkAdorner(control, GetWatermark(control));

			if (_layer is not null && !ReferenceEquals(_layer, layer))
			{
				_layer.Remove(Adorner);
				_layer = null;
			}

			// Anything else of this kind in the layer would draw the text a second time, so only ours stays.
			Adorner[]? present = layer.GetAdorners(control);

			if (present is not null)
			{
				foreach (WatermarkAdorner other in present.OfType<WatermarkAdorner>().Where(candidate => !ReferenceEquals(candidate, Adorner)))
					layer.Remove(other);
			}

			if (present is null || !present.Contains(Adorner))
				layer.Add(Adorner);

			_layer = layer;
		}

		private void Remove(Control control)
		{
			if (Adorner is null)
				return;

			_layer?.Remove(Adorner);
			AdornerLayer.GetAdornerLayer(control)?.Remove(Adorner);
			_layer = null;
		}

		private void HandleVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
			=> Update();

		private void HandleChanged(object? sender, EventArgs e)
			=> Update();

		private void HandleLoaded(object sender, RoutedEventArgs e)
		{
			if (sender is ItemsControl itemsControl)
				SubscribeItemsSource(itemsControl);

			Update();
		}

		private void HandleUnloaded(object sender, RoutedEventArgs e)
		{
			if (sender is not Control control)
				return;

			if (control is ItemsControl itemsControl)
				DependencyPropertyDescriptor.FromProperty(ItemsControl.ItemsSourceProperty, itemsControl.GetType()).RemoveValueChanged(itemsControl, HandleItemsSourceChanged);

			// The layer is gone with the tree; the adorner is built again for the next tree.
			Remove(control);
			Adorner = null;

			// A move to another parent (a tab dragged in the dock) raises Unloaded after the Loaded of the new place, so the control looks again once the tree has settled. The
			// Unloaded took the subscription of the items source away, so a control that is in a tree again subscribes it again.
			_ = control.Dispatcher.BeginInvoke(() =>
			{
				if (control is ItemsControl { IsLoaded: true } itemsControl)
					SubscribeItemsSource(itemsControl);

				Update();
			}, DispatcherPriority.Loaded);
		}

		private void SubscribeItemsSource(ItemsControl itemsControl)
		{
			DependencyPropertyDescriptor descriptor = DependencyPropertyDescriptor.FromProperty(ItemsControl.ItemsSourceProperty, itemsControl.GetType());

			descriptor.RemoveValueChanged(itemsControl, HandleItemsSourceChanged);
			descriptor.AddValueChanged(itemsControl, HandleItemsSourceChanged);
		}

		private void HandleItemsChanged(object sender, ItemsChangedEventArgs e)
			=> Update();

		private void HandleItemsSourceChanged(object? sender, EventArgs e)
			=> Update();

		private static bool ShouldShow(Control control) => control switch
		{
			ComboBox comboBox => comboBox.Text == string.Empty,
			TextBox textBox => textBox.Text == string.Empty,
			ItemsControl itemsControl => itemsControl.Items.Count == 0,
			_ => false
		};
	}
}
