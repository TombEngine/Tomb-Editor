using System.Runtime.InteropServices;
using System.Text;

namespace TombIDE.Fixtures;

/// <summary>
/// Writes a version resource (<c>VS_VERSION_INFO</c>) into a copy of a host executable, so that fixtures can have the version fields that the engine code reads
/// (<c>FileVersion</c>, <c>ProductVersion</c>, <c>OriginalFilename</c>) without a checked-in executable.
/// </summary>
public static class VersionResource
{
	private const ushort RtVersion = 16;
	private const ushort EnglishLanguage = 0x0409;
	private const ushort UnicodeCodePage = 0x04B0;

	/// <summary>
	/// Copies the executable of the running test host to <paramref name="path"/> and stamps the given version fields onto the copy.
	/// All other resources of the copy are removed.
	/// </summary>
	public static void WriteStampedFile(string path, string? fileVersion = null, string? productVersion = null, string? originalFilename = null)
	{
		string hostPath = Environment.ProcessPath
			?? throw new InvalidOperationException("The test host has no executable that could serve as a template.");

		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.Copy(hostPath, path, overwrite: true);
		File.SetAttributes(path, FileAttributes.Normal);

		var strings = new List<(string Key, string Value)>();

		// The version reader of .NET ignores a string table that has no FileVersion, so there is always one.
		strings.Add(("FileVersion", fileVersion ?? "1.0.0.0"));

		if (productVersion is not null)
			strings.Add(("ProductVersion", productVersion));

		if (originalFilename is not null)
			strings.Add(("OriginalFilename", originalFilename));

		byte[] resource = Build(strings);

		nint handle = BeginUpdateResource(path, deleteExistingResources: true);

		if (handle == 0)
			throw new IOException("Could not open the fixture file for resource updates: " + Marshal.GetLastWin32Error());

		bool updated = UpdateResource(handle, (nint)RtVersion, 1, EnglishLanguage, resource, (uint)resource.Length);

		if (!EndUpdateResource(handle, discard: !updated) || !updated)
			throw new IOException("Could not write the version resource: " + Marshal.GetLastWin32Error());
	}

	private static byte[] Build(IReadOnlyList<(string Key, string Value)> strings)
	{
		byte[] stringTable = Node(
			"040904B0",
			[],
			type: 1,
			valueLength: 0,
			[.. strings.Select(static entry => Node(entry.Key, Encoding.Unicode.GetBytes(entry.Value + "\0"), type: 1, valueLength: entry.Value.Length + 1, []))]);

		byte[] stringFileInfo = Node("StringFileInfo", [], type: 1, valueLength: 0, [stringTable]);

		byte[] translation = [(byte)(EnglishLanguage & 0xFF), (byte)(EnglishLanguage >> 8), (byte)(UnicodeCodePage & 0xFF), (byte)(UnicodeCodePage >> 8)];
		byte[] variable = Node("Translation", translation, type: 0, valueLength: translation.Length, []);
		byte[] varFileInfo = Node("VarFileInfo", [], type: 1, valueLength: 0, [variable]);

		return Node("VS_VERSION_INFO", FixedFileInfo(), type: 0, valueLength: 52, [stringFileInfo, varFileInfo]);
	}

	private static byte[] FixedFileInfo()
	{
		using var stream = new MemoryStream();
		using var writer = new BinaryWriter(stream);

		writer.Write(0xFEEF04BDu); // Signature
		writer.Write(0x00010000u); // Structure version
		writer.Write(0x00010000u); // File version, most significant
		writer.Write(0u); // File version, least significant
		writer.Write(0x00010000u); // Product version, most significant
		writer.Write(0u); // Product version, least significant
		writer.Write(0x3Fu); // Flags mask
		writer.Write(0u); // Flags
		writer.Write(0x00040004u); // Windows NT
		writer.Write(1u); // Application
		writer.Write(0u); // Subtype
		writer.Write(0u); // Date, most significant
		writer.Write(0u); // Date, least significant

		return stream.ToArray();
	}

	private static byte[] Node(string key, byte[] value, ushort type, int valueLength, IReadOnlyList<byte[]> children)
	{
		using var stream = new MemoryStream();
		using var writer = new BinaryWriter(stream);

		writer.Write((ushort)0); // The length, patched below
		writer.Write((ushort)valueLength);
		writer.Write(type);
		writer.Write(Encoding.Unicode.GetBytes(key + "\0"));
		Align(stream);
		writer.Write(value);

		foreach (byte[] child in children)
		{
			Align(stream);
			writer.Write(child);
			writer.Flush();
			Align(stream);
		}

		writer.Flush();

		byte[] bytes = stream.ToArray();
		bytes[0] = (byte)(bytes.Length & 0xFF);
		bytes[1] = (byte)(bytes.Length >> 8);

		return bytes;
	}

	private static void Align(MemoryStream stream)
	{
		while (stream.Length % 4 != 0)
			stream.WriteByte(0);
	}

	[DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
	private static extern nint BeginUpdateResource(string fileName, [MarshalAs(UnmanagedType.Bool)] bool deleteExistingResources);

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool UpdateResource(nint handle, nint type, nint name, ushort language, byte[] data, uint size);

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool EndUpdateResource(nint handle, [MarshalAs(UnmanagedType.Bool)] bool discard);
}
