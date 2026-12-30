using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Reads a file with an extension and refuses what does not belong into the folder of one. It writes nothing.
/// </summary>
/// <remarks>
/// <para>
/// The file is a zip archive with the content of the folder of the extension, so <see cref="ExtensionManifestReader.FileName"/> stands at its top. It has an ending of its own (<see cref="FileType"/>), which tells the user
/// what it is for; a zip archive from the web can be anything, and Windows would unpack it on a double click.
/// </para>
/// <para>
/// Everything in it is unpacked once in the memory before the user is asked: the sizes that an archive names can be wrong, and so are its checksums when it is damaged.
/// </para>
/// </remarks>
public static class ExtensionPackageReader
{
    /// <summary>The ending of the file, without a dot.</summary>
    public const string FileType = "tombext";

    /// <summary>The most bytes that the files of an extension can have together.</summary>
    public const long MaximumSize = 512L * 1024 * 1024;

    /// <summary>The most files that an extension can have.</summary>
    public const int MaximumFiles = 10_000;

    // With the folder of the extensions it stays below the 260 characters that Windows allows by default.
    private const int MaximumPathLength = 150;

    private const string ForbiddenCharacters = "<>:\"|?*";

    private static readonly HashSet<string> s_deviceNames = new(
        ["CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$", .. Enumerable.Range(1, 9).SelectMany(static number => new[] { $"COM{number}", $"LPT{number}" })], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Reads and checks a file.
    /// </summary>
    /// <param name="file">The full path of the file.</param>
    /// <param name="environment">The program.</param>
    /// <returns>The extension, which the caller disposes.</returns>
    /// <exception cref="InvalidDataException">The file holds no extension that can be installed; the message tells the user why.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be read.</exception>
    public static ExtensionPackage Read(string file, ExtensionEnvironment environment)
        => Read(file, environment, MaximumSize);

    /// <summary>Reads a file with another limit for the size than <see cref="MaximumSize"/>.</summary>
    /// <param name="file">The full path of the file.</param>
    /// <param name="environment">The program.</param>
    /// <param name="maximumSize">The most bytes.</param>
    /// <returns>The extension.</returns>
    internal static ExtensionPackage Read(string file, ExtensionEnvironment environment, long maximumSize)
    {
        var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);

        try
        {
            ZipArchive archive = OrDamaged(() => new ZipArchive(stream, ZipArchiveMode.Read));
            (string Path, ZipArchiveEntry Entry)[] files = GetFiles(OrDamaged(() => archive.Entries));
            long size = 0;

            if (files.FirstOrDefault(static item => IsSame(item.Path, ExtensionManifestReader.FileName)).Entry is not { } description)
                throw new InvalidDataException($"It holds no extension: {ExtensionManifestReader.FileName} is missing at its top.");

            IReadOnlyDictionary<string, ExtensionManifest> manifests = ExtensionManifestReader.ReadAll(new MemoryStream(Unpack(description, maximumSize, ref size, isKept: true)), environment.ProgramId);

            foreach (string library in manifests.Values.SelectMany(static manifest => new[] { manifest.AssemblyFile, manifest.SharedFile }).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!files.Any(item => IsSame(item.Path, library)))
                    throw new InvalidDataException($"The file {library} is missing.");
            }

            foreach ((string path, ZipArchiveEntry entry) in files.Where(item => item.Entry != description))
            {
                string? program = manifests.FirstOrDefault(manifest => IsSame(manifest.Value.AssemblyFile, path)).Key;
                byte[] content = Unpack(entry, maximumSize, ref size, program is not null);

                if (program is not null)
                    CheckLibrary(path, content, manifests.Any(manifest => manifest.Key == environment.ProgramId && IsSame(manifest.Value.AssemblyFile, path)), environment);
            }

            return new ExtensionPackage(manifests.GetValueOrDefault(environment.ProgramId) ?? manifests.Values.First(), [.. manifests.Keys], archive, files);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    private static (string Path, ZipArchiveEntry Entry)[] GetFiles(IReadOnlyCollection<ZipArchiveEntry> entries)
    {
        if (entries.Count > MaximumFiles)
            throw new InvalidDataException($"It has more than {MaximumFiles} files.");

        // Some tools write the backslash of Windows, and all of them write an entry with a slash at the end for a folder.
        (string Name, ZipArchiveEntry Entry)[] named = [.. entries.Select(static entry => (entry.FullName.Replace('\\', '/'), entry))];

        if (named.FirstOrDefault(static item => !IsInside(item.Name.TrimEnd('/'))) is { Entry: { } wrong })
            throw new InvalidDataException($"It has a file with a name that is not allowed: \"{Clean(wrong.FullName)}\".");

        (string Path, ZipArchiveEntry Entry)[] files = [.. named.Where(static item => !item.Name.EndsWith('/')).Select(static item => (item.Name.Replace('/', Path.DirectorySeparatorChar), item.Entry))];

        if (files.GroupBy(static item => item.Path, StringComparer.OrdinalIgnoreCase).FirstOrDefault(static group => group.Count() > 1) is { } twice)
            throw new InvalidDataException($"It has the file {twice.Key} twice.");

        HashSet<string> paths = files.Select(static item => item.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (files.SelectMany(static item => GetFolders(item.Path)).FirstOrDefault(paths.Contains) is { } both)
            throw new InvalidDataException($"It has a file and a folder with the name {both}.");

        return files;
    }

    private static IEnumerable<string> GetFolders(string path)
    {
        for (string? folder = Path.GetDirectoryName(path); !string.IsNullOrEmpty(folder); folder = Path.GetDirectoryName(folder))
            yield return folder;
    }

    // The rules of Windows, so the same file is allowed or refused on every computer. A path with a drive has a colon, and one from the root has an empty first part.
    private static bool IsInside(string path)
        => path.Length <= MaximumPathLength && path.Split('/').All(static part =>
            part.Length > 0
            && part[^1] is not ('.' or ' ')
            && !part.Any(static character => char.IsControl(character) || ForbiddenCharacters.Contains(character))
            && !s_deviceNames.Contains(part.Split('.')[0].TrimEnd()));

    private static bool IsSame(string path, string other)
        => string.Equals(path, other, StringComparison.OrdinalIgnoreCase);

    // What the archive reader says about a damaged file helps no user.
    private static T OrDamaged<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (InvalidDataException exception)
        {
            throw new InvalidDataException("It is damaged or no archive.", exception);
        }
    }

    private static string Clean(string name)
        => new([.. name.Take(80).Select(static character => char.IsControl(character) ? '?' : character)]);

    // Counts what comes out, whatever the archive says about its size. The content is given back only when it is asked for.
    private static byte[] Unpack(ZipArchiveEntry entry, long maximumSize, ref long size, bool isKept)
    {
        using Stream stream = OrDamaged(entry.Open);
        using var kept = new MemoryStream();
        byte[] buffer = ArrayPool<byte>.Shared.Rent(81920);
        var checksum = new Checksum();

        try
        {
            while (OrDamaged(() => stream.Read(buffer)) is > 0 and int count)
            {
                size += count;

                if (size > maximumSize)
                    throw new InvalidDataException($"Its files have more than {maximumSize / (1024 * 1024)} MB together.");

                checksum.Add(buffer.AsSpan(0, count));

                if (isKept)
                    kept.Write(buffer, 0, count);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        return checksum.Value == entry.Crc32 ? kept.ToArray() : throw new InvalidDataException($"The file {entry.FullName} in it is damaged.");
    }

    // Only the program itself knows the version of the library that it alone has. All programs have the first one.
    private static void CheckLibrary(string file, byte[] content, bool isOwn, ExtensionEnvironment environment)
    {
        if (ExtensionCompatibility.FindProblem(file, new MemoryStream(content), isOwn ? environment : environment with { ProgramLibrary = null }) is { } problem)
            throw new InvalidDataException(problem);
    }

    // The checksum of zip archives (CRC-32), which the archive reader leaves to its caller.
    private struct Checksum
    {
        private static readonly uint[] s_table = [.. Enumerable.Range(0, 256).Select(static value =>
        {
            uint entry = (uint)value;

            for (int bit = 0; bit < 8; bit++)
                entry = (entry & 1) != 0 ? (entry >> 1) ^ 0xEDB88320 : entry >> 1;

            return entry;
        })];

        private uint _rest;

        public readonly uint Value => _rest;

        public void Add(ReadOnlySpan<byte> bytes)
        {
            uint value = ~_rest;

            foreach (byte item in bytes)
                value = (value >> 8) ^ s_table[(value ^ item) & 0xFF];

            _rest = ~value;
        }
    }
}
