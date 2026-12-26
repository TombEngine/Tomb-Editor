#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace TombLib.Utils;

public static class SingleInstanceManagement
{
    /// <summary>The start argument that opens the file in a window of its own, also when the program runs already and its settings allow one window only. It comes after the file.</summary>
    public const string NewWindowSwitch = "--new-window";

    public const int WM_COPYDATA   = 0x004A;
    public const int WM_SHOWWINDOW = 0x7515;

    // Marks a file name in UTF-16; older versions send 0 with a name in the code page of the system.
    private static readonly IntPtr s_utf16 = new(1);

    [DllImport("user32", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern int SendMessage(IntPtr hwnd, int wMsg, IntPtr wParam, ref NativeCopyData lParam);
    [DllImport("user32", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern int SendMessage(IntPtr hwnd, int wMsg, IntPtr wParam, IntPtr lParam);

    /// <summary>Takes the single-instance mutex of the program.</summary>
    /// <param name="mutex">The mutex.</param>
    /// <param name="timeout">How long to wait for the copy that has it.</param>
    /// <returns><see langword="true"/> when this copy has the mutex now, also when the copy that had it ended without releasing it.</returns>
    public static bool TryOwn(Mutex mutex, TimeSpan timeout)
    {
        try
        {
            return mutex.WaitOne(timeout);
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }

    /// <summary>
    /// Hands the start to the copy that has the mutex. A copy that is still starting or already closing has no window that could take it, so this waits for the window or for the mutex,
    /// whichever comes first.
    /// </summary>
    /// <param name="mutex">The mutex, which another copy has.</param>
    /// <param name="handOver">Hands the start over; <see langword="false"/> when no copy has a window.</param>
    /// <param name="patience">How long to wait.</param>
    /// <param name="ownsMutex">Whether this copy has the mutex now and goes on itself.</param>
    /// <returns><see langword="true"/> when the start was handed over or this copy has the mutex, <see langword="false"/> when nothing answered in time.</returns>
    public static bool TryHandOver(Mutex mutex, Func<bool> handOver, TimeSpan patience, out bool ownsMutex)
    {
        var waited = Stopwatch.StartNew();
        ownsMutex = false;

        do
        {
            if (handOver())
                return true;

            ownsMutex = TryOwn(mutex, TimeSpan.FromMilliseconds(200));
        }
        while (!ownsMutex && waited.Elapsed < patience);

        return ownsMutex;
    }

    /// <summary>Sends a file to the first other copy of a program that has a window.</summary>
    /// <param name="process">This copy.</param>
    /// <param name="supportedExtensions">The extensions that the program opens this way, each with its dot.</param>
    /// <param name="filename">The file.</param>
    /// <returns><see langword="true"/> when the file was sent; <see langword="false"/> when the file is missing or not supported, or no other copy has a window.</returns>
    public static bool Send(Process process, List<string> supportedExtensions, string filename)
    {
        string extension = Path.GetExtension(filename);

        if (!File.Exists(filename) || !supportedExtensions.Exists(supported => extension.Equals(supported, StringComparison.OrdinalIgnoreCase)))
            return false;

        foreach (IntPtr window in FindOtherWindows(process))
        {
            SendFile(window, Path.GetFullPath(filename));

            return true; // Send only to first opened one
        }

        return false;
    }

    /// <summary>Brings the other copies of a program to the front.</summary>
    /// <param name="process">This copy.</param>
    /// <returns><see langword="true"/> when another copy has a window.</returns>
    public static bool Bump(Process process)
    {
        bool found = false;

        foreach (IntPtr window in FindOtherWindows(process))
        {
            SendMessage(window, WM_SHOWWINDOW, IntPtr.Zero, IntPtr.Zero);
            found = true;
        }

        return found;
    }

    // The relay of an agent and a batch build are processes of the same name without a window, so nothing can be sent to them.
    private static IEnumerable<IntPtr> FindOtherWindows(Process process)
    {
        foreach (Process other in Process.GetProcessesByName(process.ProcessName))
        {
            if (other.Id != process.Id && other.MainWindowHandle is var window && window != IntPtr.Zero)
                yield return window;
        }
    }

    // An older version of the program, which can be the one that is open, knows only names in the code page of the system. A name that the code page cannot hold goes as UTF-16.
    internal static void SendFile(IntPtr window, string filename)
    {
        NativeCopyData cds;
        cds.Data = IntPtr.Zero;
        cds.Pointer = Marshal.StringToHGlobalAnsi(filename);

        if (Marshal.PtrToStringAnsi(cds.Pointer) == filename)
        {
            cds.ByteCount = CountBytes(cds.Pointer);
        }
        else
        {
            Marshal.FreeHGlobal(cds.Pointer);

            cds.Data = s_utf16;
            cds.Pointer = Marshal.StringToHGlobalUni(filename);
            cds.ByteCount = filename.Length * sizeof(char);
        }

        try
        {
            SendMessage(window, WM_COPYDATA, IntPtr.Zero, ref cds);
        }
        finally
        {
            Marshal.FreeHGlobal(cds.Pointer);
        }
    }

    /// <summary>Reads a file name from a native copy-data message.</summary>
    public static string? Catch(int messageId, IntPtr data)
    {
        if (messageId != WM_COPYDATA || data == IntPtr.Zero)
            return null;

        string? fileName = ReadFileName(data);
        return fileName is not null && File.Exists(fileName) ? fileName : null;
    }

    internal static string? ReadFileName(IntPtr data)
    {
        var payload = Marshal.PtrToStructure<NativeCopyData>(data);

        return payload.Data == s_utf16
            ? Marshal.PtrToStringUni(payload.Pointer, payload.ByteCount / sizeof(char))
            : Marshal.PtrToStringAnsi(payload.Pointer, payload.ByteCount);
    }

    private static int CountBytes(IntPtr text)
    {
        int count = 0;

        while (Marshal.ReadByte(text, count) != 0)
            count++;

        return count;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeCopyData
    {
        public IntPtr Data;
        public int ByteCount;
        public IntPtr Pointer;
    }
}
