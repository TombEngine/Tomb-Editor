using System.Diagnostics;
using TombIDE.Core.Tests.Support;

namespace ViewRender;

/// <summary>Finds the files of the repository folders that the shell fixture reads which git does not track (new, or ignored), so that a scratch file cannot reach a picture.</summary>
internal static class FixtureSources
{
    /// <summary>Lists the untracked and ignored files below the folders that the fixture reads.</summary>
    /// <returns>The paths as git prints them; empty when there are none, or when git cannot be asked (then nothing is known and nothing is reported).</returns>
    public static List<string> FindUntracked()
    {
        var found = new List<string>();

        foreach (string folder in new[] { RepositoryResources.TemplatesDirectory, RepositoryResources.TenApiDirectory, RepositoryResources.AssetsDirectory })
        {
            var start = new ProcessStartInfo("git", ["-C", folder, "status", "--porcelain", "--ignored", "--", "."])
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            try
            {
                using Process? git = Process.Start(start);

                if (git is null)
                    continue;

                string output = git.StandardOutput.ReadToEnd();

                git.WaitForExit();

                if (git.ExitCode == 0)
                    found.AddRange(output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(static line => line.StartsWith("??") || line.StartsWith("!!")));
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // No git on the path: nothing can be said about the folders.
            }
        }

        return found;
    }
}
