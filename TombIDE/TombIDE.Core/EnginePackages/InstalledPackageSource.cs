using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;

namespace TombIDE.Core.EnginePackages;

/// <summary>
/// The packages that the user installed from files ("Install from file..."): a folder of the configuration of the IDE that holds a copy of each package, so that it is still there when
/// the file the user picked is gone.
/// </summary>
public sealed class InstalledPackageSource : IEnginePackageSource
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IEngineCatalog _catalog;
	private readonly string _directory;

	/// <summary>
	/// Creates the source.
	/// </summary>
	/// <param name="catalog">The engines that a package can be for.</param>
	/// <param name="directory">The folder that holds the installed packages; it is made when the first package is installed.</param>
	public InstalledPackageSource(IEngineCatalog catalog, string directory)
	{
		_catalog = catalog;
		_directory = directory;
	}

	/// <inheritdoc/>
	public string Name => "Installed";

	/// <inheritdoc/>
	public async Task<IReadOnlyList<EnginePackage>> ListAsync(CancellationToken cancellationToken = default)
	{
		if (!Directory.Exists(_directory))
			return [];

		var found = new List<EnginePackage>();

		foreach (string file in Directory.EnumerateFiles(_directory, "*.zip").Order(StringComparer.OrdinalIgnoreCase))
		{
			EnginePackage package;

			try
			{
				package = (await new FilePackageSource(_catalog, file).ListAsync(cancellationToken).ConfigureAwait(false))[0] with { SourceName = Name };
			}
			catch (PackageException exception)
			{
				// One broken file never hides the packages that are fine.
				s_logger.Warn(exception, "The installed package {0} is skipped.", file);

				continue;
			}

			found.Add(package);
		}

		// The newest version of an engine counts; of two files with the same version the one that was installed last.
		return [.. found.GroupBy(static package => package.Engine, StringComparer.Ordinal).Select(static group => group.Aggregate(static (best, next) => IsNewer(next, best) ? next : best)).OrderBy(static package => package.Engine, StringComparer.Ordinal)];
	}

	/// <inheritdoc/>
	public Task<string> AcquireAsync(EnginePackage package, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
		=> new FilePackageSource(_catalog, package.FilePath).AcquireAsync(package, progress, cancellationToken);

	/// <summary>
	/// Installs a package from a file: the manifest is read and checked, and the package is copied into the folder of the source.
	/// </summary>
	/// <param name="file">The package file.</param>
	/// <param name="cancellationToken">A token that cancels the copy.</param>
	/// <returns>The installed package, whose file is the copy.</returns>
	/// <exception cref="PackageException">The file is not a package, or the copy could not be made.</exception>
	public async Task<EnginePackage> InstallAsync(string file, CancellationToken cancellationToken = default)
	{
		EnginePackage package = (await new FilePackageSource(_catalog, file).ListAsync(cancellationToken).ConfigureAwait(false))[0];
		string target = Path.Combine(_directory, package.Engine + "-" + package.Version + ".zip");
		string temporary = target + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";

		try
		{
			_ = Directory.CreateDirectory(_directory);

			await using (var source = new FileStream(package.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
			await using (var destination = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
				await source.CopyToAsync(destination, cancellationToken).ConfigureAwait(false);

			File.Move(temporary, target, overwrite: true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			TryDelete(temporary);

			throw new PackageException(PackageProblem.FileUnreadable, file, "The package " + Path.GetFileName(file) + " could not be installed: " + exception.Message, exception);
		}
		catch (OperationCanceledException)
		{
			TryDelete(temporary);

			throw;
		}

		return package with { FilePath = target, SourceName = Name };
	}

	private static bool IsNewer(EnginePackage candidate, EnginePackage current)
	{
		int comparison = Comparer<Version?>.Default.Compare(candidate.Version, current.Version);

		return comparison > 0 || (comparison == 0 && File.GetLastWriteTimeUtc(candidate.FilePath) >= File.GetLastWriteTimeUtc(current.FilePath));
	}

	private static void TryDelete(string file)
	{
		try
		{
			File.Delete(file);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The temporary file {0} could not be deleted.", file);
		}
	}
}
