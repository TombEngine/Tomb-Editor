#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor
{
    public class SectorsClipboardData : IClipboardData<SectorsClipboardData>
    {
        private readonly byte[] _data;

        public int Width { get; set; }
        public int Height { get; set; }

        public SectorsClipboardData(Room room, RectangleInt2 area)
        {
            Width = area.Width + 1;
            Height = area.Height + 1;

            using (var ms = new MemoryStream())
            {
                using (var writer = new BinaryWriter(ms))
                {
                    Sector[,] sectors = new Sector[area.Width, area.Height];
                    for (int x = 0; x < Width; x++)
                        for (int z = 0; z < Height; z++)
                        {
                            var currX = area.X0 + x;
                            var currZ = area.Y0 + z;
                            var b = room.Sectors[currX, currZ];

                            SectorVerticalPart[] verticals = b.GetVerticals().ToArray();
                            writer.Write(verticals.Length);

                            foreach (SectorVerticalPart vertical in verticals)
                            {
                                writer.Write((byte)vertical);

                                for (SectorEdge edge = 0; edge < SectorEdge.Count; ++edge)
                                    writer.Write(b.GetHeight(vertical, edge));
                            }

                            writer.Write((byte)b.Type);
                            writer.Write(b.ForceFloorSolid);
                            writer.Write(b.Floor.SplitDirectionToggled);
                            writer.Write(b.Floor.SplitDirectionIsXEqualsZ);
                            writer.Write((byte)b.Floor.DiagonalSplit);
                            writer.Write(b.Ceiling.SplitDirectionToggled);
                            writer.Write(b.Ceiling.SplitDirectionIsXEqualsZ);
                            writer.Write((byte)b.Ceiling.DiagonalSplit);
                            writer.Write((short)b.Flags);
                            WriteStepHalf(writer, b.Floor);
                            WriteStepHalf(writer, b.Ceiling);

                            IReadOnlyDictionary<SectorFace, TextureArea> textures = b.GetFaceTextures();
                            writer.Write(textures.Count);

                            foreach (KeyValuePair<SectorFace, TextureArea> texturePair in textures)
                            {
                                writer.Write((byte)texturePair.Key);

                                writer.Write(texturePair.Value.Texture.Image.FileName ?? string.Empty);
                                writer.Write(texturePair.Value.TextureIsInvisible);

                                if (string.IsNullOrEmpty(texturePair.Value.Texture.Image.FileName))
                                    continue;

                                writer.Write(texturePair.Value.TexCoord0.X);
                                writer.Write(texturePair.Value.TexCoord0.Y);
                                writer.Write(texturePair.Value.TexCoord1.X);
                                writer.Write(texturePair.Value.TexCoord1.Y);
                                writer.Write(texturePair.Value.TexCoord2.X);
                                writer.Write(texturePair.Value.TexCoord2.Y);
                                writer.Write(texturePair.Value.TexCoord3.X);
                                writer.Write(texturePair.Value.TexCoord3.Y);

                                writer.Write(texturePair.Value.ParentArea.Start.X);
                                writer.Write(texturePair.Value.ParentArea.Start.Y);
                                writer.Write(texturePair.Value.ParentArea.End.X);
                                writer.Write(texturePair.Value.ParentArea.End.Y);

                                writer.Write((ushort)texturePair.Value.BlendMode);
                                writer.Write(texturePair.Value.DoubleSided);
                            }

                            WriteAddedFaces(writer, b.Looks);
                        }
                }

                _data = ms.ToArray();
            }
        }

        private SectorsClipboardData(int width, int height, byte[] data)
        {
            Width = width;
            Height = height;
            _data = data;
        }

        /// <inheritdoc/>
        public static SectorsClipboardData Read(BinaryReader reader)
        {
            int width = reader.ReadInt32();
            int height = reader.ReadInt32();

            return new SectorsClipboardData(width, height, ClipboardHelper.ReadByteArray(reader));
        }

        /// <inheritdoc/>
        public void Write(BinaryWriter writer)
        {
            writer.Write(Width);
            writer.Write(Height);
            ClipboardHelper.WriteByteArray(writer, _data);
        }

        /// <summary>Makes the copied sectors anew.</summary>
        /// <param name="textures">The textures of the level that gets the sectors, in which the ones of the faces are looked up by their file.</param>
        /// <returns>The sectors.</returns>
        public Sector[,] GetSectors(IReadOnlyList<LevelTexture> textures)
        {
            var sectors = new Sector[Width, Height];

            using (var ms = new MemoryStream(_data))
            {
                using (var reader = new BinaryReader(ms))
                {
                    for (int x = 0; x < Width; x++)
                        for (int z = 0; z < Height; z++)
                        {
                            var b = sectors[x, z] = new Sector(0, Room.DefaultHeight);

                            int verticalsCount = reader.ReadInt32();

                            for (int i = 0; i < verticalsCount; i++)
                            {
                                var vertical = (SectorVerticalPart)reader.ReadByte();

                                for (SectorEdge edge = 0; edge < SectorEdge.Count; ++edge)
                                    b.SetHeight(vertical, edge, reader.ReadInt32());
                            }

                            b.Type = (SectorType)reader.ReadByte();
                            b.ForceFloorSolid = reader.ReadBoolean();
                            b.Floor.SplitDirectionToggled = reader.ReadBoolean();
                            b.Floor.SplitDirectionIsXEqualsZ = reader.ReadBoolean();
                            b.Floor.DiagonalSplit = (DiagonalSplit)reader.ReadByte();
                            b.Ceiling.SplitDirectionToggled = reader.ReadBoolean();
                            b.Ceiling.SplitDirectionIsXEqualsZ = reader.ReadBoolean();
                            b.Ceiling.DiagonalSplit = (DiagonalSplit)reader.ReadByte();
                            b.Flags = (SectorFlags)reader.ReadInt16();
                            ReadStepHalf(reader, ref b.Floor);
                            ReadStepHalf(reader, ref b.Ceiling);

                            int texturesCount = reader.ReadInt32();

                            for (int i = 0; i < texturesCount; i++)
                            {
                                var face = (SectorFace)reader.ReadByte();

                                string textureFileName = reader.ReadString();
                                bool isInvisible = reader.ReadBoolean();

                                if (string.IsNullOrEmpty(textureFileName))
                                {
                                    b.SetFaceTexture(face, isInvisible ? TextureArea.Invisible : TextureArea.None);
                                    continue;
                                }

                                var texture = new TextureArea
                                {
                                    Texture = textures.FirstOrDefault(t => t.Image.FileName == textureFileName),

                                    TexCoord0 = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
                                    TexCoord1 = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
                                    TexCoord2 = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
                                    TexCoord3 = new Vector2(reader.ReadSingle(), reader.ReadSingle()),

                                    ParentArea = new Rectangle2(
                                        reader.ReadSingle(),
                                        reader.ReadSingle(),
                                        reader.ReadSingle(),
                                        reader.ReadSingle()),

                                    BlendMode = (BlendMode)reader.ReadUInt16(),
                                    DoubleSided = reader.ReadBoolean()
                                };

                                b.SetFaceTexture(face, texture);
                            }

                            ReadAddedFaces(reader, b.Looks, textures);

                            sectors[x, z] = b;
                        }
                }
            }

            return sectors;
        }

        // The added faces, each group after the files of its textures.
        private static void WriteAddedFaces(BinaryWriter writer, SectorLooks looks)
        {
            writer.Write(looks.AddedFaces.Length);

            foreach (AddedFaceGroup group in looks.AddedFaces)
            {
                var files = new List<string>();

                byte[] bytes = AddedFaceGroupBytes.Write(group, texture =>
                {
                    string file = texture.Image.FileName ?? string.Empty;

                    if (!files.Contains(file))
                        files.Add(file);

                    return files.IndexOf(file);
                });

                writer.Write(files.Count);
                files.ForEach(writer.Write);
                ClipboardHelper.WriteByteArray(writer, bytes);
            }
        }

        private static void ReadAddedFaces(BinaryReader reader, SectorLooks looks, IReadOnlyList<LevelTexture> textures)
        {
            for (int count = reader.ReadInt32(); count > 0; count--)
            {
                var files = new List<string>();

                for (int fileCount = reader.ReadInt32(); fileCount > 0; fileCount--)
                    files.Add(reader.ReadString());

                byte[] bytes = ClipboardHelper.ReadByteArray(reader);
                AddedFaceGroup? group = AddedFaceGroupBytes.Read(bytes, number => files[number].Length == 0 ? null : textures.FirstOrDefault(texture => texture.Image.FileName == files[number]), out _);

                if (group is not null)
                    looks.AddFaces(group);
            }
        }

        // The step half's own heights at the two diagonal corners, the corner with the lower X first, after a flag that says whether it has them.
        private static void WriteStepHalf(BinaryWriter writer, SectorSurface surface)
        {
            writer.Write(surface.StepHalfDetached);

            if (!surface.StepHalfDetached)
                return;

            (int atLowXEnd, int atHighXEnd) = surface.GetStepDiagonal();
            writer.Write(atLowXEnd);
            writer.Write(atHighXEnd);
        }

        private static void ReadStepHalf(BinaryReader reader, ref SectorSurface surface)
        {
            if (!reader.ReadBoolean())
                return;

            int atLowXEnd = reader.ReadInt32();
            surface.SetStepDiagonal(atLowXEnd, reader.ReadInt32());
        }
    }
}
