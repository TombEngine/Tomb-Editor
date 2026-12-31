using System;
using System.Collections.Generic;
using TombLib.Updates;

namespace TombLib.WPF.Controls.FileTypes;

/// <summary>
/// The file types of the suite in the registry of the current user, for the copy of the suite that is running.
/// </summary>
public sealed class SuiteFileTypesService : IFileTypesService
{
    private readonly string _installFolder;

    /// <summary>
    /// Initializes a new instance of the <see cref="SuiteFileTypesService"/> class.
    /// </summary>
    /// <param name="installFolder">The folder of the executables of the copy, or <see langword="null"/> for the folder of the running program.</param>
    public SuiteFileTypesService(string? installFolder = null)
        => _installFolder = installFolder ?? AppContext.BaseDirectory;

    /// <inheritdoc/>
    public IReadOnlyList<SuiteFileTypeStatus> GetStatuses()
        => SuiteFileTypes.GetStatuses(_installFolder);

    /// <inheritdoc/>
    public IReadOnlyList<SuiteFileTypeOutcome> Register(IEnumerable<string> extensions)
        => SuiteFileTypes.Register(_installFolder, extensions);
}
