using Nickelony.Toolkit.FileAssociation;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TombLib.Updates;

/// <summary>
/// The file types of the suite as the current user has them: which program opens each now, and the registration of a copy of the suite for them, without administrator
/// rights.
/// </summary>
/// <remarks>
/// The install and update hooks register the file types for the copy they run in (<see cref="SuiteShellIntegration.Register"/>) and leave a program that the user
/// picked in the settings alone. A copy that was started from another folder, or a program that took a type since, is put right with <see cref="Register(string, IEnumerable{string})"/>, which
/// takes the choice of the user away too, because it only runs when the user asks for it.
/// </remarks>
public static class SuiteFileTypes
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Finds the program that opens each file type of the suite for the current user, and whether it is the copy of the suite in a folder.
    /// </summary>
    /// <param name="installFolder">The folder of the executables of the copy.</param>
    /// <returns>One status for each of <see cref="SuiteShellIntegration.FileTypes"/>, in the same order.</returns>
    public static IReadOnlyList<SuiteFileTypeStatus> GetStatuses(string installFolder)
        => GetStatuses(installFolder, new SystemFileAssociations());

    /// <summary>
    /// Registers the copy of the suite in a folder as the program that opens file types, for the current user.
    /// </summary>
    /// <param name="installFolder">The folder of the executables of the copy.</param>
    /// <param name="extensions">The extensions to register, with their leading dot; an extension that is not a file type of the suite is ignored.</param>
    /// <returns>One outcome for each file type that was asked for, in the order of <see cref="SuiteShellIntegration.FileTypes"/>.</returns>
    public static IReadOnlyList<SuiteFileTypeOutcome> Register(string installFolder, IEnumerable<string> extensions)
        => Register(installFolder, extensions, new SystemFileAssociations());

    internal static IReadOnlyList<SuiteFileTypeStatus> GetStatuses(string installFolder, IFileAssociations associations)
    {
        var statuses = new List<SuiteFileTypeStatus>(SuiteShellIntegration.FileTypes.Count);

        foreach (var (extension, app, description, _) in SuiteShellIntegration.FileTypes)
        {
            string executable = GetExecutablePath(installFolder, app);
            string? openedBy = FindOpenedBy(associations, extension);

            statuses.Add(new SuiteFileTypeStatus(extension, description, app, openedBy, IsSameFile(openedBy, executable), File.Exists(executable)));
        }

        return statuses;
    }

    internal static IReadOnlyList<SuiteFileTypeOutcome> Register(string installFolder, IEnumerable<string> extensions, IFileAssociations associations)
    {
        var requested = new HashSet<string>(extensions, StringComparer.OrdinalIgnoreCase);
        var outcomes = new List<SuiteFileTypeOutcome>();

        foreach (var fileType in SuiteShellIntegration.FileTypes.Where(fileType => requested.Contains(fileType.Extension)))
            outcomes.Add(Register(installFolder, fileType, associations));

        return outcomes;
    }

    /// <summary>
    /// Makes the request that registers the program of a file type in a folder.
    /// </summary>
    /// <param name="installFolder">The folder of the executables.</param>
    /// <param name="fileType">The file type.</param>
    /// <param name="replaceUserChoice">Whether the program that the user picked in the settings is replaced.</param>
    /// <returns>The request.</returns>
    internal static FileAssociationRequest CreateRequest(string installFolder, (string Extension, SuiteApp App, string Description, string IconFile) fileType, bool replaceUserChoice)
        => new()
        {
            Extension = fileType.Extension,
            ExecutablePath = GetExecutablePath(installFolder, fileType.App),
            Description = fileType.Description,
            IconPath = Path.Combine(installFolder, "Resources", fileType.IconFile),
            ReplaceUserChoice = replaceUserChoice
        };

    /// <summary>
    /// Tells whether a program, as an open command writes it, is the same file as an executable.
    /// </summary>
    /// <param name="program">The program, or <see langword="null"/>.</param>
    /// <param name="executable">The path of the executable.</param>
    /// <returns><see langword="true"/> when both name one file; a bare file name never does, because it depends on the folder it is found in.</returns>
    internal static bool IsSameFile(string? program, string executable)
    {
        if (string.IsNullOrWhiteSpace(program) || !Path.IsPathFullyQualified(program))
            return false;

        try
        {
            return string.Equals(Path.GetFullPath(program), Path.GetFullPath(executable), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static SuiteFileTypeOutcome Register(
        string installFolder,
        (string Extension, SuiteApp App, string Description, string IconFile) fileType,
        IFileAssociations associations)
    {
        string executable = GetExecutablePath(installFolder, fileType.App);

        if (!File.Exists(executable))
        {
            s_logger.Warn("{0} was not registered: {1} does not hold {2}.", fileType.Extension, installFolder, fileType.App.ExecutableName);

            return new SuiteFileTypeOutcome(fileType.Extension, SuiteFileTypeResult.ProgramMissing);
        }

        try
        {
            FileAssociationResult result = associations.Set(CreateRequest(installFolder, fileType, replaceUserChoice: true));

            switch (result.Outcome)
            {
                case FileAssociationOutcome.Applied:
                    return new SuiteFileTypeOutcome(fileType.Extension, SuiteFileTypeResult.Registered);

                case FileAssociationOutcome.Unchanged:
                    return new SuiteFileTypeOutcome(fileType.Extension, SuiteFileTypeResult.AlreadyRegistered);

                default:
                    s_logger.Warn(result.Exception, "{0} could not be registered for {1}: {2}", fileType.Extension, fileType.App.DisplayName, result.Message);

                    return new SuiteFileTypeOutcome(fileType.Extension, SuiteFileTypeResult.Failed, result.Message);
            }
        }
        catch (Exception exception) when (SuiteShellIntegration.IsShellFailure(exception))
        {
            s_logger.Warn(exception, "{0} could not be registered for {1}.", fileType.Extension, fileType.App.DisplayName);

            return new SuiteFileTypeOutcome(fileType.Extension, SuiteFileTypeResult.Failed, exception.Message);
        }
    }

    // A registration that cannot be read is a file type that nothing opens, as far as the page can tell.
    private static string? FindOpenedBy(IFileAssociations associations, string extension)
    {
        try
        {
            return associations.GetAssociatedExecutablePath(extension);
        }
        catch (Exception exception) when (SuiteShellIntegration.IsShellFailure(exception))
        {
            s_logger.Warn(exception, "The program that opens {0} could not be read.", extension);

            return null;
        }
    }

    private static string GetExecutablePath(string installFolder, SuiteApp app)
        => Path.Combine(installFolder, app.ExecutableName);
}
