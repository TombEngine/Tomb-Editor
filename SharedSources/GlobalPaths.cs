#nullable enable

using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

internal static class DefaultPaths
{
    public static string ProgramDirectory => Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? AppContext.BaseDirectory;

    #region Catalogs

    public static string CatalogsDirectory => Path.Combine(ProgramDirectory, "Catalogs");
    public static string EngineCatalogsDirectory => Path.Combine(CatalogsDirectory, "Engines");

    #endregion Catalogs

    #region .EXEs

    public static string WadToolExecutable => Path.Combine(ProgramDirectory, "WadTool.exe");
    public static string SoundToolExecutable => Path.Combine(ProgramDirectory, "SoundTool.exe");

    #endregion .EXEs

    #region System

    /// <summary>
    /// Returns either the "System32" path or the "SysWOW64" path.
    /// </summary>
    public static string SystemDirectory
    {
        get
        {
            var path = new StringBuilder(260);
            SHGetSpecialFolderPath(IntPtr.Zero, path, 0x0029, false);

            return path.ToString();
        }
    }

    #endregion System

    #region Native methods

    [DllImport("shell32.dll")]
    private static extern bool SHGetSpecialFolderPath(IntPtr hwndOwner, [Out] StringBuilder lpszPath, int nFolder, bool fCreate);

    #endregion Native methods

    #region Methods

    public static bool CheckCatalog(string path, Action<string>? reportError = null)
    {
        if (!Directory.Exists(path))
        {
            var message = "Directory " + path + " is missing. Make sure that Tomb Editor is installed correctly.";
            if (reportError is not null)
                reportError(message);
            else
                Console.Error.WriteLine(message);

            return false;
        }

        return true;
    }

    #endregion Methods
}
