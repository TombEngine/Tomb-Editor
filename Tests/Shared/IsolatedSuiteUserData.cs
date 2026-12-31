using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TombLib.Tests.Shared;

/// <summary>
/// Points the user data of the suite (TOMBEDITOR_USERDATA_DIR) at a scratch folder for the whole test assembly, so a test that loads or saves a
/// configuration, writes a log or starts the migration of old settings never reads or writes the folders of the user or an install of the machine.
/// </summary>
[TestClass]
public static class IsolatedSuiteUserData
{
    private const string EnvironmentVariable = "TOMBEDITOR_USERDATA_DIR";

    private static string? s_folder;

    /// <summary>Creates the scratch folder and names it before any test runs.</summary>
    /// <param name="context">The context of the run.</param>
    [AssemblyInitialize]
    public static void Isolate(TestContext context)
    {
        s_folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "TombEditorTests-" + Guid.NewGuid().ToString("N"))).FullName;
        Environment.SetEnvironmentVariable(EnvironmentVariable, s_folder);
    }

    /// <summary>Deletes the scratch folder after the last test.</summary>
    [AssemblyCleanup]
    public static void Release()
    {
        Environment.SetEnvironmentVariable(EnvironmentVariable, null);

        try
        {
            if (s_folder is not null && Directory.Exists(s_folder))
                Directory.Delete(s_folder, recursive: true);
        }
        catch (IOException)
        {
            // A log file that is still open stays behind in the temporary folder.
        }
    }
}
