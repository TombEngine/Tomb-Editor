using System.ComponentModel;
using System.Diagnostics;
using TombIDE.Core.Tests.Support;

namespace ViewRender;

/// <summary>Finds the files of the repository folders that the shell fixture reads which git does not track (new, or ignored), so that a scratch file cannot reach a picture.</summary>
internal static class FixtureSources
{
    /// <summary>Lists the untracked and ignored files below the folders that the fixture reads.</summary>
    /// <returns>The paths as git prints them; empty when there are none.</returns>
    /// <exception cref="InvalidOperationException">Git cannot be started, or cannot read the folder: nothing can be said about the folders, and the check does not turn itself off.</exception>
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
                using Process git = Process.Start(start) ?? throw new InvalidOperationException("git did not start.");
                string output = git.StandardOutput.ReadToEnd();

                git.WaitForExit();

                if (git.ExitCode != 0)
                    throw new InvalidOperationException($"git status failed with exit code {git.ExitCode} in {folder}; the fixture sources cannot be checked.");

                found.AddRange(output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(static line => line.StartsWith("??") || line.StartsWith("!!")));
            }
            catch (Win32Exception exception)
            {
                throw new InvalidOperationException("git is not available, so the folders that the fixture reads cannot be checked for untracked files.", exception);
            }
        }

        return found;
    }
}
