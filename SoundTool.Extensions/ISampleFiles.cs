using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace SoundTool.Extensions;

/// <summary>
/// Finds the files of the samples that the sounds name (<see cref="CatalogSound.Samples"/>), such as to list the ones that are missing or how long each one is. It can be used on any thread.
/// Only SoundTool implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// A catalog holds only the names of its samples. The level project that the user has chosen as the reference says in which folders they are, and SoundTool plays the files that are found there.
/// A MAIN.SFX file is built from the one folder that the user chooses then, and not from these.
/// </remarks>
public interface ISampleFiles
{
    /// <summary>
    /// Raised on the UI thread after the user chose another reference project, read the same one again, or took it away (<see cref="TombLib.Extensions.IProgram"/> says how handlers work). A sample file that comes or goes raises
    /// nothing.
    /// </summary>
    event Func<ReferenceNotice, Task> ReferenceChanged;

    /// <summary>
    /// Finds samples in the folders of the reference project, on a thread in the background.
    /// </summary>
    /// <param name="names">The names as the sounds have them, of as many sounds as needed in one call; a name can be there several times. Without any, the outcome still tells the folders.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>
    /// What was found, or <see langword="null"/> while there is no reference project: nobody can tell then whether a sample is missing. When the user chooses another project during the search, the
    /// outcome is still for the one that it names.
    /// </returns>
    /// <exception cref="ArgumentException">A name is <see langword="null"/>.</exception>
    /// <exception cref="IOException">The folders could not be read.</exception>
    /// <exception cref="OperationCanceledException">The search was canceled, or SoundTool has ended.</exception>
    Task<SampleSearch?> FindAsync(IEnumerable<string> names, CancellationToken cancellationToken = default);
}
