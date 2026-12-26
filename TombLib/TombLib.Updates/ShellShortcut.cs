using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace TombLib.Updates;

/// <summary>
/// Writes a Windows shortcut (<c>.lnk</c>) through the shell link object of Windows.
/// </summary>
internal static class ShellShortcut
{
    private const ushort VariantTypeString = 31;

    // The property set of PKEY_AppUserModel_ID.
    private static readonly Guid s_appUserModelIdFormat = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");

    /// <summary>
    /// Creates or replaces a shortcut.
    /// </summary>
    /// <param name="shortcutPath">The <c>.lnk</c> file.</param>
    /// <param name="targetPath">The executable it starts, which is also its icon.</param>
    /// <param name="workingFolder">The folder it starts in.</param>
    /// <param name="description">The tooltip.</param>
    /// <param name="appUserModelId">The taskbar identity of the program, or <see langword="null"/> for none.</param>
    public static void Create(string shortcutPath, string targetPath, string workingFolder, string description, string? appUserModelId)
    {
        string? folder = Path.GetDirectoryName(shortcutPath);

        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);

        var link = (IShellLinkW)new ShellLink();

        try
        {
            link.SetPath(targetPath);
            link.SetWorkingDirectory(workingFolder);
            link.SetDescription(description);
            link.SetIconLocation(targetPath, 0);

            if (appUserModelId is not null)
                SetAppUserModelId((IPropertyStore)link, appUserModelId);

            ((IPersistFile)link).Save(shortcutPath, true);
        }
        finally
        {
            _ = Marshal.FinalReleaseComObject(link);
        }
    }

    /// <summary>
    /// Reads the executable a shortcut starts.
    /// </summary>
    /// <param name="shortcutPath">The <c>.lnk</c> file.</param>
    /// <returns>The target, or <see langword="null"/> when the shortcut has none.</returns>
    public static string? GetTarget(string shortcutPath)
    {
        const int MaxPath = 32768;
        const int ReadOnlyMode = 0;

        var link = (IShellLinkW)new ShellLink();

        try
        {
            ((IPersistFile)link).Load(shortcutPath, ReadOnlyMode);

            var target = new StringBuilder(MaxPath);
            link.GetPath(target, target.Capacity, IntPtr.Zero, 0);

            return target.Length == 0 ? null : target.ToString();
        }
        finally
        {
            _ = Marshal.FinalReleaseComObject(link);
        }
    }

    private static void SetAppUserModelId(IPropertyStore store, string appUserModelId)
    {
        var key = new PropertyKey(s_appUserModelIdFormat, 5);
        var value = new PropVariant { ValueType = VariantTypeString, Pointer = Marshal.StringToCoTaskMemUni(appUserModelId) };

        try
        {
            store.SetValue(ref key, ref value);
            store.Commit();
        }
        finally
        {
            _ = PropVariantClear(ref value);
        }
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant value);

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink { }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int maxPath, IntPtr findData, uint flags);

        void GetIDList(out IntPtr idList);

        void SetIDList(IntPtr idList);

        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int maxName);

        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);

        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder directory, int maxPath);

        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);

        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int maxPath);

        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);

        void GetHotkey(out short hotkey);

        void SetHotkey(short hotkey);

        void GetShowCmd(out int showCmd);

        void SetShowCmd(int showCmd);

        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder iconPath, int maxIconPath, out int iconIndex);

        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string iconPath, int iconIndex);

        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string relativePath, uint reserved);

        void Resolve(IntPtr window, uint flags);

        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    private interface IPropertyStore
    {
        void GetCount(out uint count);

        void GetAt(uint index, out PropertyKey key);

        void GetValue(ref PropertyKey key, out PropVariant value);

        void SetValue(ref PropertyKey key, ref PropVariant value);

        void Commit();
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct PropertyKey(Guid FormatId, uint PropertyId);

    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        public ushort ValueType;
        public ushort Reserved1;
        public ushort Reserved2;
        public ushort Reserved3;
        public IntPtr Pointer;
        public IntPtr Pointer2;
    }
}
