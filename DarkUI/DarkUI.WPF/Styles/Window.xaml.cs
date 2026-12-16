using DarkUI.WPF.Extensions;
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace DarkUI.WPF.Styles
{
	public partial class CustomWindow : ResourceDictionary
	{
		private void CloseWindow_Event(object sender, RoutedEventArgs e)
		{
			if (e.Source is not FrameworkElement element || Window.GetWindow(element) is not Window window)
				return;

			try
			{
				CloseWindow(window);
			}
			catch (InvalidOperationException)
			{
				// The window is already closing, for example when the button is clicked again while a Closing handler is running.
			}
		}

		private void AutoMinimize_Event(object sender, RoutedEventArgs e)
		{
			if (e.Source is FrameworkElement element && Window.GetWindow(element) is Window window)
				MaximizeRestore(window);
		}

		private void Minimize_Event(object sender, RoutedEventArgs e)
		{
			if (e.Source is FrameworkElement element && Window.GetWindow(element) is Window window)
				MinimizeWindow(window);
		}

		public static void CloseWindow(Window window) => window.Close();

		public static void MaximizeRestore(Window window)
		{
			if (window.WindowState == WindowState.Maximized)
				window.WindowState = WindowState.Normal;
			else if (window.WindowState == WindowState.Normal)
				window.WindowState = WindowState.Maximized;
		}

		public static void MinimizeWindow(Window window) => window.WindowState = WindowState.Minimized;

		private static readonly DependencyProperty OwnerFocusHookedProperty = DependencyProperty.RegisterAttached(
			"OwnerFocusHooked", typeof(bool), typeof(CustomWindow));

		[DllImport("user32.dll")]
		private static extern IntPtr GetForegroundWindow();

		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool IsWindow(IntPtr window);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool SetForegroundWindow(IntPtr window);

		// When the active window closes, Windows hands the focus to the next window in z-order, which can be another application
		// if the owner is still disabled at that moment. Give the focus back to the owner in that case.
		private static void HookOwnerFocusRestore(Window window)
		{
			if ((bool)window.GetValue(OwnerFocusHookedProperty))
				return;

			window.SetValue(OwnerFocusHookedProperty, true);

			var wasActive = false;
			var ownerHandle = IntPtr.Zero;

			window.Closing += (_, _) =>
			{
				wasActive = window.IsActive;
				ownerHandle = new WindowInteropHelper(window).Owner;
			};

			window.Closed += (_, _) =>
			{
				if (!wasActive || ownerHandle == IntPtr.Zero)
					return;

				var handle = ownerHandle;

				window.Dispatcher.BeginInvoke(new Action(() =>
				{
					if (!IsWindow(handle))
						return;

					GetWindowThreadProcessId(GetForegroundWindow(), out var foregroundProcess);

					if (foregroundProcess != Environment.ProcessId)
						SetForegroundWindow(handle);
				}), System.Windows.Threading.DispatcherPriority.Background);
			};
		}

		private void WindowTemplate_Loaded(object sender, RoutedEventArgs e)
		{
			if (sender is not FrameworkElement root || Window.GetWindow(root) is not Window window)
				return;

			HookOwnerFocusRestore(window);

			// Windows 11 draws a system accent border on the active window; use the title bar color.
			if (window.BorderBrush is SolidColorBrush frameBrush)
				window.SetFrameBorderColor(frameBrush.Color);

			PinToContent(root, window);

			// After the pin, so that the centering sees the size that the pin gave the window.
			OwnerCentering.Begin(window);
		}

		private static void PinToContent(FrameworkElement root, Window window)
		{
			// Workaround for the WPF WindowChrome + SizeToContent bug (dotnet/wpf#8419): the HWND
			// gets the default non-client frame metrics added even though the chrome draws no
			// frame, so the window ends up larger than its visual tree and shows an unpainted
			// black band at the bottom/right. Once the template is arranged, pin the window to
			// the size its visual root actually occupies.
			SizeToContent mode = window.SizeToContent;
			if (mode == SizeToContent.Manual || window.WindowState != WindowState.Normal)
				return;

			window.Dispatcher.BeginInvoke(new System.Action(() =>
			{
				// DesiredSize (not ActualWidth/Height): the root gets *arranged* to fill the
				// inflated client area, but its measured desired size is the true content size.
				Size desired = root.DesiredSize;
				if (desired.Width <= 0 || desired.Height <= 0 || window.WindowState != WindowState.Normal)
					return;

				double deltaW = window.ActualWidth - desired.Width;
				double deltaH = window.ActualHeight - desired.Height;

				window.SizeToContent = SizeToContent.Manual;

				if (mode is SizeToContent.Width or SizeToContent.WidthAndHeight)
					window.Width = desired.Width;
				if (mode is SizeToContent.Height or SizeToContent.WidthAndHeight)
					window.Height = desired.Height;

				// The window was centered using the inflated size; shift by half the removed
				// excess so it stays visually centered. A window over its owner is centered by
				// OwnerCentering, in pixels, once the layout is done; when it cannot (the owner is
				// hidden or minimized), the shift still applies, because WPF has centered it with the
				// inflated size: over the work area for a minimized WPF owner, and over the last place
				// of the owner for a hidden one or a minimized native one.
				if (window.WindowStartupLocation == WindowStartupLocation.CenterScreen
					|| (window.WindowStartupLocation == WindowStartupLocation.CenterOwner && !OwnerCentering.CanCenter(window)))
				{
					if (mode is SizeToContent.Width or SizeToContent.WidthAndHeight)
						window.Left += deltaW / 2.0;
					if (mode is SizeToContent.Height or SizeToContent.WidthAndHeight)
						window.Top += deltaH / 2.0;
				}
			}), System.Windows.Threading.DispatcherPriority.Loaded);
		}
	}
}
