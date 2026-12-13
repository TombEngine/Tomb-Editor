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
    /// <summary>
    /// Creates or replaces a shortcut.
    /// </summary>
    /// <param name="shortcutPath">The <c>.lnk</c> file.</param>
    /// <param name="targetPath">The executable it starts, which is also its icon.</param>
    /// <param name="workingFolder">The folder it starts in.</param>
    /// <param name="description">The tooltip.</param>
    public static void Create(string shortcutPath, string targetPath, string workingFolder, string description)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(shortcutPath) ?? shortcutPath);

        var link = (IShellLinkW)new ShellLink();

        try
        {
            link.SetPath(targetPath);
            link.SetWorkingDirectory(workingFolder);
            link.SetDescription(description);
            link.SetIconLocation(targetPath, 0);

            ((IPersistFile)link).Save(shortcutPath, true);
        }
        finally
        {
            _ = Marshal.FinalReleaseComObject(link);
        }
    }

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
}
