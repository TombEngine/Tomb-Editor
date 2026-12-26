using System.IO;
using System.Text;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// Writes a level file of the original level editor (<c>.prj</c>) with one empty room, which holds just what the importer reads. No such file is in the repository.
/// </summary>
internal static class OldLevelFile
{
    /// <summary>The name of the room.</summary>
    public const string RoomName = "Old hall";

    /// <summary>The number of sectors on each side of the room, border walls included.</summary>
    public const int RoomSize = 6;

    private const short BorderWall = 0x1e;
    private const short Floor = 0x01;
    private const short CeilingClicks = 4;

    /// <summary>Writes the file.</summary>
    /// <param name="path">The full path of the file.</param>
    /// <param name="textureName">The name of the texture file that the level uses, or <see langword="null"/> for none.</param>
    /// <param name="wadName">The name of the wad that the level uses, or <see langword="null"/> for none.</param>
    public static void Write(string path, string? textureName = null, string? wadName = null)
    {
        // The importer reads the names with an old Windows code page, which the program registers when it starts.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        using var writer = new BinaryWriter(File.Create(path));

        writer.Write(new byte[12]);
        writer.Write(1); // Rooms
        WriteRoom(writer);

        writer.Write(0); // Things
        writer.Write(0); // The most things
        writer.Write(0); // Lights
        writer.Write(new byte[768 * 4]);
        writer.Write(0); // Triggers
        writer.Write(new byte[512 * 4]);

        WriteFileName(writer, textureName);

        if (textureName is not null)
            writer.Write(0); // Texture pieces

        WriteFileName(writer, wadName);

        if (wadName is not null)
            writer.Write(0); // Slots

        writer.Write(new byte[4 + 40 * 4 + 256 * 4 + 40 * 3 * 4]); // Animated textures
        writer.Write(new byte[256]); // Footstep sounds
        writer.Write(new byte[256]); // Bump levels
    }

    private static void WriteRoom(BinaryWriter writer)
    {
        byte[] name = new byte[80];

        Encoding.ASCII.GetBytes(RoomName).CopyTo(name, 0);

        writer.Write((short)0); // The slot holds a room.
        writer.Write(name);
        writer.Write(new byte[4 * 4 + 6]); // Position
        writer.Write((short)RoomSize);
        writer.Write((short)RoomSize);
        writer.Write(new byte[2 * 2 + 2]); // Position in sectors
        writer.Write((short)0); // Portals
        writer.Write((short)0); // Objects and triggers
        writer.Write(new byte[] { 64, 64, 64, 0 }); // Ambient light
        writer.Write((short)0); // Lights and other objects
        writer.Write((short)-1); // Flip room
        writer.Write(new byte[2 + 3 + 2]); // Flags, water, mist, reverberation and flip group

        for (int x = 0; x < RoomSize; x++)
        {
            for (int z = 0; z < RoomSize; z++)
            {
                bool isBorder = x is 0 or RoomSize - 1 || z is 0 or RoomSize - 1;

                writer.Write(isBorder ? BorderWall : Floor);
                writer.Write((short)0); // Flags
                writer.Write((short)0); // Floor
                writer.Write(CeilingClicks);
                writer.Write(new byte[16]); // Corners
                writer.Write(new byte[14 * 8]); // Faces
                writer.Write(new byte[4]); // More flags
            }
        }
    }

    // The original editor writes "NA " for no file, and a space after the extension of a name.
    private static void WriteFileName(BinaryWriter writer, string? name)
        => writer.Write(Encoding.ASCII.GetBytes((name ?? "NA") + " "));
}
