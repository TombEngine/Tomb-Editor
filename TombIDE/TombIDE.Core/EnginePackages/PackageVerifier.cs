using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.EnginePackages;

/// <summary>
/// Computes and checks the SHA-256 hash of a package file.
/// </summary>
public static class PackageVerifier
{
	/// <summary>
	/// Computes the hash of a file.
	/// </summary>
	/// <param name="path">The file.</param>
	/// <param name="cancellationToken">A token that cancels the work.</param>
	/// <returns>The SHA-256 hash as 64 lowercase hexadecimal digits.</returns>
	/// <exception cref="PackageException">The file cannot be read.</exception>
	public static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken = default)
	{
		try
		{
			await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
			byte[] hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);

			return Convert.ToHexString(hash).ToLowerInvariant();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new PackageException(PackageProblem.FileUnreadable, path, "The package " + Path.GetFileName(path) + " cannot be read: " + exception.Message, exception);
		}
	}

	/// <summary>
	/// Checks a file against the hash that a source names.
	/// </summary>
	/// <param name="path">The file.</param>
	/// <param name="expectedSha256">The expected hash; the case of the digits does not matter.</param>
	/// <param name="cancellationToken">A token that cancels the work.</param>
	/// <returns>A task that ends when the file matches.</returns>
	/// <exception cref="PackageException">The file cannot be read, or has another hash.</exception>
	public static async Task VerifyAsync(string path, string expectedSha256, CancellationToken cancellationToken = default)
	{
		string actual = await ComputeSha256Async(path, cancellationToken).ConfigureAwait(false);

		if (!string.Equals(actual, expectedSha256, StringComparison.OrdinalIgnoreCase))
		{
			throw new PackageException(
				PackageProblem.HashMismatch,
				path,
				"The package " + Path.GetFileName(path) + " has the hash " + actual + ", not the hash " + expectedSha256 + " that the index names. The file is damaged or was changed.");
		}
	}

	/// <summary>
	/// Tells whether a text is a SHA-256 hash: 64 hexadecimal digits.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns><see langword="true"/> for 64 hexadecimal digits.</returns>
	public static bool IsSha256(string? text)
		=> text is { Length: 64 } && Array.TrueForAll(text.ToCharArray(), static digit => char.IsAsciiHexDigit(digit));
}
