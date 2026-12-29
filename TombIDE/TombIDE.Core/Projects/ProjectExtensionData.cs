using System;

namespace TombIDE.Core.Projects;

/// <summary>
/// What one extension keeps in a project file. TombIDE stores it and does not look into it, so it stays as it is also while the extension is not there.
/// </summary>
/// <param name="Id">The id of the extension. Case does not count.</param>
/// <param name="Name">The name of the extension that the user knows, for a project that is opened where the extension is not there.</param>
/// <param name="Version">The version of the bytes, which the extension chooses.</param>
/// <param name="Base64">The bytes in the Base64 form that the file has.</param>
public sealed record ProjectExtensionData(string Id, string Name, int Version, string Base64)
{
	/// <summary>
	/// Makes the data of bytes.
	/// </summary>
	/// <param name="id">The id of the extension.</param>
	/// <param name="name">The name of the extension.</param>
	/// <param name="version">The version of the bytes.</param>
	/// <param name="bytes">The bytes.</param>
	/// <returns>The data.</returns>
	public static ProjectExtensionData FromBytes(string id, string name, int version, ReadOnlySpan<byte> bytes)
		=> new(id, name, version, Convert.ToBase64String(bytes));

	/// <summary>
	/// Gets the bytes.
	/// </summary>
	/// <returns>The bytes, or <see langword="null"/> when somebody changed the file by hand and they cannot be read any more.</returns>
	public byte[]? GetBytes()
	{
		byte[] bytes = new byte[Base64.Length];

		return Convert.TryFromBase64String(Base64, bytes, out int length) ? bytes[..length] : null;
	}

	/// <summary>
	/// Tells whether the data is of an extension.
	/// </summary>
	/// <param name="extensionId">The id of the extension.</param>
	/// <returns><see langword="true"/> when it is.</returns>
	public bool IsOf(string extensionId)
		=> string.Equals(Id, extensionId, StringComparison.OrdinalIgnoreCase);
}
