using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Puts extensions into the folder of the extensions, replaces them and removes them.
/// </summary>
/// <remarks>
/// <para>
/// All programs of the suite have the same folder and can run at the same time, and Windows does not let go of the DLLs of an extension that runs. So a change waits in a folder beside the extensions
/// (<c>.changes</c>) until a program starts and nobody uses the extension: <c>update</c> has the whole new folder and <c>remove</c> a file for each extension that goes. An installation is such a change that is done at once
/// when it can be, so one that is cut off goes on with the next start.
/// </para>
/// <para>
/// The settings of a program can still name an extension that was removed long ago. A new installation writes a note for each program (<c>new</c>), by which <see cref="ExtensionHost"/> turns it off there.
/// </para>
/// </remarks>
/// <param name="environment">Where the extensions and their data are.</param>
/// <param name="logger">Takes what is done at the start.</param>
public sealed class ExtensionInstaller(ExtensionEnvironment environment, ILogger<ExtensionInstaller>? logger = null)
{
    private const int Attempts = 3;

    private const string RemovedPrefix = "old-";
    private const string UnpackedPrefix = "unpacked-";

    private static readonly TimeSpan s_turnLimit = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan s_moveTime = TimeSpan.FromMilliseconds(100);

    private readonly string _changes = Path.Combine(environment.Folder, ".changes");

    private string Updates => Path.Combine(_changes, "update");

    private string Removals => Path.Combine(_changes, "remove");

    private string News => Path.Combine(_changes, "new");

    /// <summary>
    /// Reads and checks a file with an extension (<see cref="ExtensionPackageReader.Read"/>), and writes nothing.
    /// </summary>
    /// <param name="file">The full path of the file.</param>
    /// <returns>The extension, which the caller disposes.</returns>
    /// <exception cref="InvalidDataException">The file holds no extension that can be installed; the message tells the user why.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be read.</exception>
    public ExtensionPackage Open(string file)
        => ExtensionPackageReader.Read(file, environment);

    /// <summary>
    /// Finds the version that a package replaces, and writes nothing.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <returns>What the description file of the installed extension says, or <see langword="null"/> when it is not installed.</returns>
    /// <exception cref="InvalidDataException">The extension cannot be installed, because its place is taken; the message tells the user why.</exception>
    public ExtensionManifest? FindInstalled(ExtensionPackage package)
    {
        try
        {
            return FindPlace(package.Manifest).Installed;
        }
        catch (InvalidDataException) when (Directory.Exists(_changes))
        {
            // Another program may just be moving the extension to its place, which takes a moment.
            Thread.Sleep(s_moveTime);

            return FindPlace(package.Manifest).Installed;
        }
    }

    /// <summary>
    /// Installs an extension. One that is installed already is replaced and stays turned on or off; a new one is turned off in every program, also when it takes the place of one that comes with the
    /// program.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <param name="running">The extensions that run in this program.</param>
    /// <returns><see langword="true"/> when it is there now, and <see langword="false"/> when the next start puts it there, because files are in use.</returns>
    /// <exception cref="InvalidDataException">Its place is taken; the message tells the user why.</exception>
    /// <exception cref="IOException">The files cannot be written. Nothing has changed then.</exception>
    /// <exception cref="UnauthorizedAccessException">The files cannot be written. Nothing has changed then.</exception>
    public bool Install(ExtensionPackage package, IEnumerable<RunningExtension> running)
    {
        // What is refused leaves nothing behind, and what another program has just installed counts too.
        try
        {
            _ = FindPlace(package.Manifest);
        }
        catch (InvalidDataException) when (Directory.Exists(_changes))
        {
            // Another program may just be moving the extension to its place. The look below, when it is our turn, decides.
        }

        using FileStream turn = TakeTurn();
        (string folder, ExtensionManifest? installed) = FindPlace(package.Manifest);
        string unpacked = Path.Combine(_changes, UnpackedPrefix + Guid.NewGuid().ToString("N"));
        string update = GetUpdate(folder);

        try
        {
            package.Unpack(unpacked);

            // Before the extension waits, because the program can end here at any point, and the next start installs what waits.
            if (installed is null)
                TellNew(package);

            if (!TryReplace(unpacked, update))
                throw new IOException("The version that waits for the next start is in use.");

            // It is wanted again.
            File.Delete(GetRemoval(folder));
        }
        catch
        {
            // What waited before still waits.
            TryDelete(unpacked);
            throw;
        }

        bool isThere = false;

        // From here on it waits, also when this fails: with the old version moved away it can be the only one.
        Try(() => isThere = !running.Any(extension => IsSame(extension.Folder, folder)) && TryReplace(update, folder), update);

        return isThere;
    }

    /// <summary>
    /// Has the next start of a program remove an extension. It does not start any more until then.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="withData">Whether the files that the extension wrote itself go too.</param>
    /// <exception cref="IOException">It cannot be noted.</exception>
    /// <exception cref="UnauthorizedAccessException">It cannot be noted.</exception>
    public void Remove(FoundExtension extension, bool withData)
    {
        using FileStream turn = TakeTurn();

        Delete(GetUpdate(extension.Folder));
        File.WriteAllText(GetRemoval(extension.Folder), withData ? extension.Manifest?.Id : string.Empty);
    }

    /// <summary>
    /// Takes back what waits for the next start.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <exception cref="IOException">The note cannot be deleted.</exception>
    /// <exception cref="UnauthorizedAccessException">The note cannot be deleted.</exception>
    public void Undo(FoundExtension extension)
    {
        using FileStream turn = TakeTurn();

        Delete(GetUpdate(extension.Folder));
        File.Delete(GetRemoval(extension.Folder));
    }

    /// <summary>
    /// Tells whether an extension has files of its own in the data folder.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns><see langword="true"/> when it has.</returns>
    public bool HasData(FoundExtension extension)
        => extension.Manifest is { } manifest && Directory.Exists(Path.Combine(environment.DataFolder, manifest.Id));

    /// <summary>Does what waits for this start. It comes before the extensions start. What another program still uses goes on waiting.</summary>
    public void ApplyChanges()
    {
        if (!Directory.Exists(_changes))
            return;

        try
        {
            using FileStream turn = TakeTurn();

            foreach (string rest in Directory.GetDirectories(_changes, UnpackedPrefix + "*"))
                TryDelete(rest);

            foreach (string removal in GetFiles(Removals))
                Try(() => ApplyRemoval(removal), removal);

            foreach (string update in GetDirectories(Updates))
                Try(() => ApplyUpdate(update), update);

            // The last step, because one of them can be the only copy of an extension whose replacement was cut off before.
            foreach (string rest in Directory.GetDirectories(_changes, RemovedPrefix + "*"))
                TryDelete(rest);
        }
        catch (Exception exception) when (IsOfDisk(exception))
        {
            logger?.LogWarning(exception, "The changes of the extensions wait for the next start.");
        }
    }

    /// <summary>
    /// Adds to an extension what the next start does with it.
    /// </summary>
    /// <param name="extension">The extension as it was found.</param>
    /// <returns>The extension.</returns>
    internal FoundExtension AddChange(FoundExtension extension)
        => extension.IsSupplied ? extension : extension with { IsRemoved = File.Exists(GetRemoval(extension.Folder)), NextVersion = ReadManifest(GetUpdate(extension.Folder))?.Version };

    /// <summary>Gets the ids of the extensions that were installed since this program asked for the last time.</summary>
    /// <returns>The ids.</returns>
    internal IReadOnlyList<string> TakeNew()
    {
        string[] notes = GetFiles(Path.Combine(News, environment.ProgramId));

        foreach (string note in notes)
            File.Delete(note);

        return [.. notes.Select(static note => Path.GetFileName(note))];
    }

    private (string Folder, ExtensionManifest? Installed) FindPlace(ExtensionManifest manifest)
    {
        (string Folder, ExtensionManifest Manifest)[] same =
        [
            .. GetDirectories(environment.Folder)
                .Select(folder => (Folder: folder, Manifest: ReadManifest(folder)))
                .Where(item => IsSame(item.Manifest?.Id, manifest.Id))
                .Select(static item => (item.Folder, item.Manifest!))
        ];

        if (same is [var installed, ..])
        {
            if (same.Length > 1)
                throw new InvalidDataException($"Two folders hold an extension with the id \"{manifest.Id}\".");

            return IsSame(installed.Manifest.Author, manifest.Author) ? installed : throw CreateTaken(manifest, installed.Manifest);
        }

        if (GetDirectories(environment.SuppliedFolder).Select(ReadManifest).FirstOrDefault(supplied => IsSame(supplied?.Id, manifest.Id)) is { } other && !IsSame(other.Author, manifest.Author))
            throw CreateTaken(manifest, other);

        string place = Path.Combine(environment.Folder, manifest.Id);

        return Path.Exists(place) ? throw new InvalidDataException($"Something else is in the place of the extension: {place}") : (place, null);
    }

    private static InvalidDataException CreateTaken(ExtensionManifest manifest, ExtensionManifest owner)
        => new($"The id \"{manifest.Id}\" belongs to the installed extension {owner.Name} of another author ({owner.Author}).");

    private void TellNew(ExtensionPackage package)
    {
        foreach (string program in package.Programs)
        {
            string folder = Directory.CreateDirectory(Path.Combine(News, program)).FullName;

            File.WriteAllText(Path.Combine(folder, package.Manifest.Id), string.Empty);
        }
    }

    private void ApplyUpdate(string update)
    {
        if (TryReplace(update, Path.Combine(environment.Folder, Path.GetFileName(update))))
            logger?.LogInformation("The new version of the extension in {Folder} was installed.", Path.GetFileName(update));
    }

    private void ApplyRemoval(string removal)
    {
        string name = Path.GetFileName(removal);
        string id = File.ReadAllText(removal);

        if (!TryTakeAway(Path.Combine(environment.Folder, name), out string? old))
            return;

        TryDelete(old);

        if (ExtensionManifestReader.IsValidId(id))
            Delete(Path.Combine(environment.DataFolder, id));

        File.Delete(removal);
        logger?.LogInformation("The extension in {Folder} was removed.", name);
    }

    // The new folder is moved as a whole, so there is never half an extension.
    private bool TryReplace(string source, string target)
    {
        if (!TryTakeAway(target, out string? old))
            return false;

        try
        {
            RunWithRetries(() => Directory.Move(source, target));
        }
        catch when (old is not null)
        {
            RunWithRetries(() => Directory.Move(old, target));
            throw;
        }

        TryDelete(old);

        return true;
    }

    // Windows can rename a folder whose DLLs are loaded, so the program that uses them is asked for by opening them.
    private bool TryTakeAway(string folder, out string? old)
    {
        old = null;

        if (!Directory.Exists(folder))
            return true;

        string place = Path.Combine(_changes, RemovedPrefix + Guid.NewGuid().ToString("N"));

        try
        {
            RunWithRetries(() =>
            {
                foreach (FileInfo file in new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    // Windows neither opens such a file for writing nor deletes it.
                    if (file.IsReadOnly)
                        file.IsReadOnly = false;

                    file.Open(FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose();
                }

                Directory.Move(folder, place);
            });
            old = place;

            return true;
        }
        catch (Exception exception) when (IsOfDisk(exception))
        {
            logger?.LogInformation("The extension in {Folder} is in use and is changed with a later start: {Reason}", Path.GetFileName(folder), exception.Message);

            return false;
        }
    }

    // Another program or a virus scanner can look into a file for a moment, also into one that was just unpacked.
    private static void RunWithRetries(Action action)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                action();

                return;
            }
            catch (IOException) when (attempt < Attempts)
            {
                Thread.Sleep(100);
            }
        }
    }

    // One program changes the folder at a time. The folders for what waits are there from then on.
    private FileStream TakeTurn()
    {
        Directory.CreateDirectory(Updates);
        Directory.CreateDirectory(Removals);

        for (DateTime end = DateTime.UtcNow + s_turnLimit; ;)
        {
            try
            {
                return new FileStream(Path.Combine(_changes, "lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (DateTime.UtcNow < end)
            {
                Thread.Sleep(50);
            }
        }
    }

    private void Try(Action action, string change)
    {
        try
        {
            action();
        }
        catch (Exception exception) when (IsOfDisk(exception))
        {
            logger?.LogWarning(exception, "The extension in {Folder} could not be changed. It is tried again with the next start.", Path.GetFileName(change));
        }
    }

    private void TryDelete(string? folder)
    {
        try
        {
            Delete(folder);
        }
        catch (Exception exception) when (IsOfDisk(exception))
        {
            logger?.LogWarning(exception, "The folder {Folder} is deleted with the next start.", folder);
        }
    }

    private string GetUpdate(string folder)
        => Path.Combine(Updates, Path.GetFileName(folder));

    private string GetRemoval(string folder)
        => Path.Combine(Removals, Path.GetFileName(folder));

    // A folder whose description file cannot be used has no id that could be taken.
    private ExtensionManifest? ReadManifest(string folder)
    {
        string file = Path.Combine(folder, ExtensionManifestReader.FileName);

        try
        {
            return File.Exists(file) ? ExtensionManifestReader.ReadForAny(file, environment.ProgramId) : null;
        }
        catch (Exception exception) when (IsOfDisk(exception))
        {
            return null;
        }
    }

    private static void Delete(string? folder)
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    private static string[] GetFiles(string folder)
        => Directory.Exists(folder) ? Directory.GetFiles(folder) : [];

    private static string[] GetDirectories(string? folder)
        => Directory.Exists(folder) ? Directory.GetDirectories(folder) : [];

    private static bool IsSame(string? text, string? other)
        => string.Equals(text, other, StringComparison.OrdinalIgnoreCase);

    private static bool IsOfDisk(Exception exception)
        => exception is IOException or UnauthorizedAccessException;
}
