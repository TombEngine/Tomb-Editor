using Nickelony.Toolkit.Windowing;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The screens that exist now, with their working areas (without the taskbar), in the physical pixels of the virtual desktop. The process is per-monitor DPI aware (the manifest), so the
/// numbers are the ones that the window system uses.
/// </summary>
internal static class ScreenList
{
	private const uint PrimaryFlag = 1;

	private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr deviceContext, IntPtr rect, IntPtr data);

	/// <summary>
	/// Reads the screens.
	/// </summary>
	/// <returns>The screens; empty when the window system reports none.</returns>
	public static IReadOnlyList<ScreenDescriptor> Read()
	{
		var screens = new List<ScreenDescriptor>();

		_ = EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) =>
		{
			var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };

			if (GetMonitorInfo(monitor, ref info))
			{
				Rect work = info.Work;

				screens.Add(new ScreenDescriptor(new WindowBounds(work.Left, work.Top, work.Right - work.Left, work.Bottom - work.Top), (info.Flags & PrimaryFlag) != 0));
			}

			return true;
		}, IntPtr.Zero);

		return screens;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct Rect
	{
		public int Left;
		public int Top;
		public int Right;
		public int Bottom;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct MonitorInfo
	{
		public int Size;
		public Rect Monitor;
		public Rect Work;
		public uint Flags;
	}

	[DllImport("user32.dll", ExactSpelling = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool EnumDisplayMonitors(IntPtr deviceContext, IntPtr clip, MonitorEnumProc callback, IntPtr data);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = false)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
