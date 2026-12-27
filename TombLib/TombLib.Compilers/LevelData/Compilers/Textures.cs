using NLog;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.Util;
using TombLib.Utils;
using TombLib.Utils.ImageQuantizer;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers
{
    public sealed partial class LevelCompilerClassicTR
    {
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();

        private int PrepareTextures()
        {
            // It's fine using the old unpadded way for sprites, they are quad
            List<ImageC> spritePages = BuildSprites(_textureInfoManager.NumRoomPages + _textureInfoManager.NumObjectsPages);

            // Get the final number of pages
            int numPages = _textureInfoManager.NumRoomPages + _textureInfoManager.NumObjectsPages +
                spritePages.Count + _textureInfoManager.NumBumpPages * 2;

            ReportProgress(60, "Building final texture map");

            byte[] texture32Data = new byte[numPages * 256 * 256 * 4];
            int totalPages = 0;

            _textureInfoManager.RoomPages.RawCopyTo(texture32Data, totalPages * 256 * 256 * 4);
            totalPages += _textureInfoManager.NumRoomPages;

            _textureInfoManager.ObjectsPages.RawCopyTo(texture32Data, totalPages * 256 * 256 * 4);
            totalPages += _textureInfoManager.NumObjectsPages;

            for (int i = 0; i < spritePages.Count; i++)
                spritePages[i].RawCopyTo(texture32Data, (totalPages + i) * 256 * 256 * 4);
            totalPages += spritePages.Count;

            _textureInfoManager.BumpPages.RawCopyTo(texture32Data, totalPages * 256 * 256 * 4);

            _texture32Data = texture32Data;

            // I need to update the bumped tiles
            _textureInfoManager.UpdateTiles(spritePages.Count);

            ReportProgress(70, "    Num room pages: " + _textureInfoManager.NumRoomPages);
            ReportProgress(70, "    Num objects pages: " + _textureInfoManager.NumObjectsPages);
            ReportProgress(70, "    Num bumpmap pages: " + _textureInfoManager.NumBumpPages);

            return numPages;
        }

        private Stream PrepareFontAndSkyTexture()
        {
            ReportProgress(96, "Building font & sky textures");

            var image = ImageC.CreateNew(256, _fileEngine.Textures.HasExtraSprites ? 768 : 512);
            int toY = 0;

            // Read extra textures
            if (_fileEngine.Textures.HasExtraSprites)
            {
                string extraFileName = _level.Settings.MakeAbsolute(_level.Settings.Tr5ExtraSpritesFilePath);
                if (!string.IsNullOrEmpty(extraFileName) && !File.Exists(extraFileName))
                {
                    _progressReporter.ReportWarn("Specified extra TR5 texture not found, using default.");
                    extraFileName = null;
                }
                else
                    ReportProgress(96, "Reading extra TR5 texture: " + extraFileName);
                image.CopyFrom(0, toY, _level.Settings.LoadTr5ExtraSprites(extraFileName));
                toY += 256;
            }

            // Read font texture
            string fontFileName = _level.Settings.MakeAbsolute(_level.Settings.FontTextureFilePath);
            if (!string.IsNullOrEmpty(fontFileName) && !File.Exists(fontFileName))
            {
                _progressReporter.ReportWarn("Specified font texture not found, using default.");
                fontFileName = null;
            }
            else
                ReportProgress(96, "Reading font texture: " + fontFileName);
            image.CopyFrom(0, toY, _level.Settings.LoadFontTexture(fontFileName));
            toY += 256;


            // Read sky texture
            string skyFileName = _level.Settings.MakeAbsolute(_level.Settings.SkyTextureFilePath);
            if (!string.IsNullOrEmpty(skyFileName) && !File.Exists(skyFileName))
            {
                _progressReporter.ReportWarn("Specified sky texture not found, using default.");
                skyFileName = null;
            }
            else
                ReportProgress(96, "Reading sky texture: " + skyFileName);
            image.CopyFrom(0, toY, _level.Settings.LoadSkyTexture(skyFileName));

            return image.ToRawStream();
        }

        private List<ImageC> BuildSprites(int pagesBeforeSprites)
        {
            ReportProgress(59, "Building sprites");
            var spriteSequences = _level.Settings.WadGetAllSpriteSequences();

            var sprites = SpriteSequences<tr_sprite_texture>.Build(spriteSequences.Values, new SpriteAllocator(new ClassicSpritePackingRules()), _progressReporter,
                (sprite, packInfo, _) => SpriteTextureOf(sprite, packInfo, pagesBeforeSprites));

            _spriteSequences = sprites.Sequences;
            _spriteTextures = sprites.Textures;

            return sprites.Pages;
        }

        private tr_sprite_texture SpriteTextureOf(WadSprite sprite, SpriteAllocator.Result packInfo, int pagesBeforeSprites)
        {
            var newTexture = new tr_sprite_texture();

            if (_format.StoresSpriteAlignment)
            {
                ushort texW = (ushort)sprite.Texture.Image.Width;
                ushort texH = (ushort)sprite.Texture.Image.Height;
                ushort SpriteW = (ushort)((texW - 1) * 256 + 255);
                ushort SpriteH = (ushort)((texH - 1) * 256 + 255);
                newTexture.X = (byte)packInfo.Pos.X;
                newTexture.Y = (byte)packInfo.Pos.Y;
                newTexture.Width = SpriteW;
                newTexture.Height = SpriteH;
                newTexture.TopSide = (short)sprite.Alignment.Y0;
                newTexture.LeftSide = (short)sprite.Alignment.X0;
                newTexture.RightSide = (short)sprite.Alignment.X1;
                newTexture.BottomSide = (short)sprite.Alignment.Y1;
            }
            else
            {
                newTexture.TopSide = (short)packInfo.Pos.Y;
                newTexture.LeftSide = (short)packInfo.Pos.X;
                newTexture.X = (byte)newTexture.LeftSide;
                newTexture.Y = (byte)newTexture.TopSide;
                newTexture.Width = (ushort)((sprite.Texture.Image.Width - 1) * 256);
                newTexture.Height = (ushort)((sprite.Texture.Image.Height - 1) * 256);
                newTexture.RightSide = (short)(newTexture.LeftSide + sprite.Texture.Image.Width);
                newTexture.BottomSide = (short)(newTexture.TopSide + sprite.Texture.Image.Height);
            }
            newTexture.Tile = (ushort)(pagesBeforeSprites + packInfo.OutputTextureID);

            return newTexture;
        }

        private static byte[] PackTextureMap32To16Bit(byte[] textureData, LevelSettings settings)
        {
            if (settings.Dither16BitTextures && !settings.FastMode)
                return TextureDithering.ToHighColor(textureData, 256);
            else
                return PackTextureMap32To16Bit(textureData);
        }

        private static byte[] PackTextureMap32To16Bit(byte[] textureData)
        {
            int pixelCount = textureData.Length / 4;
            byte[] newTextureData = new byte[pixelCount * 2];
            for (int i = 0; i < pixelCount; i++)
            {
                ushort a1 = textureData[i * 4 + 3];
                ushort r1 = textureData[i * 4 + 2];
                ushort g1 = textureData[i * 4 + 1];
                ushort b1 = textureData[i * 4 + 0];

                var r = (ushort)(r1 / 8);
                var g = (ushort)(g1 / 8);
                var b = (ushort)(b1 / 8);
                ushort a;

                if (a1 == 0)
                {
                    r = 0;
                    g = 0;
                    b = 0;
                    a = 0;
                }
                else
                {
                    if (a1 > 0 && a1 < 255)
                    {
                        r = (byte)(r * (a1 / 255.0f));
                        g = (byte)(g * (a1 / 255.0f));
                        b = (byte)(b * (a1 / 255.0f));
                    }
                    a = 0x8000;
                }

                if (r1 < 8) r = 0;
                if (g1 < 8) g = 0;
                if (b1 < 8) b = 0;

                ushort tmp = 0;

                if (r1 == 255 && g1 == 255 && b1 == 255)
                {
                    tmp = 0xffff;
                }
                else
                {
                    tmp |= a;
                    tmp |= (ushort)(r << 10);
                    tmp |= (ushort)(g << 5);
                    tmp |= b;
                }

                newTextureData[i * 2] = (byte)(tmp & 0xff);
                newTextureData[i * 2 + 1] = (byte)((tmp & 0xff00) >> 8);
            }
            return newTextureData;
        }

        private static byte[] PackTextureMap32To8Bit(byte[] textureData, out tr_color[] palette) =>
            PackTextureMap32To8Bit(textureData, new List<Color>(), out palette);
        internal static byte[] PackTextureMap32To8Bit(byte[] textureData, List<Color> predefinedColors, out tr_color[] palette)
        {
            int offset = predefinedColors.Count;
            int colorCount = 256 - offset;

            // Initialize quantizer
            var quantizer = new OctreeQuantizer();
            quantizer.Clear();

            // Put palette indices into texture data array
            var result = new byte[textureData.Length / 4];

            // Many pixels have the same color, so each color goes into the tree once, with the number of its pixels. The order of the colors decides the palette; it is the order of their first pixels.
            ReadOnlySpan<uint> pixels = MemoryMarshal.Cast<byte, uint>(textureData);
            var numbers = new Dictionary<uint, int>();
            var colors = new List<(uint Color, int Count)>();
            var numberOfPixel = new int[pixels.Length];

            for (int i = 0; i < pixels.Length; i++)
            {
                ref int number = ref CollectionsMarshal.GetValueRefOrAddDefault(numbers, pixels[i], out bool isKnown);

                if (!isKnown)
                {
                    number = colors.Count;
                    colors.Add((pixels[i], 0));
                }

                CollectionsMarshal.AsSpan(colors)[number].Count++;
                numberOfPixel[i] = number;
            }

            foreach ((uint color, int count) in colors)
                quantizer.AddColor(Color.FromArgb((int)color), count);

            // Get palette and merge with predefined colors
            var newPalette = predefinedColors.Concat(quantizer.GetPalette(colorCount)).ToList();

            byte[] paletteIndices = new byte[colors.Count];

            for (int i = 0; i < paletteIndices.Length; i++)
            {
                Color current = Color.FromArgb((int)colors[i].Color);

                if (current.A != 0)
                    paletteIndices[i] = (byte)(quantizer.GetPaletteIndex(current) + offset);
            }

            for (int i = 0; i < numberOfPixel.Length; i++)
                result[i] = paletteIndices[numberOfPixel[i]];

            // Convert system palette to TR palette
            palette = new tr_color[256];
            for (int i = 0; i < palette.Length; i++)
            {
                if (i < offset)
                {
                    palette[i].Red = newPalette[i].R;
                    palette[i].Green = newPalette[i].G;
                    palette[i].Blue = newPalette[i].B;
                }
                else if (i < newPalette.Count)
                {
                    palette[i].Red = (byte)(newPalette[i].R / 4);
                    palette[i].Green = (byte)(newPalette[i].G / 4);
                    palette[i].Blue = (byte)(newPalette[i].B / 4);
                }
            }

            return result;
        }

        private byte[] CalculateLightmap(tr_color[] palette)
        {
            var result = new byte[palette.Length * 32];
            for (int k = 0; k < 32; k++)
            {
                var bias  = k + _format.LightMapOffset;
                var coeff = Math.Min(Math.Max(2.0f - bias / 16.0f, 0), 1.5f);

                for (int i = 0; i < palette.Length; i++)
                {
                    if (_level.Settings.FastMode)
                        result[palette.Length * k + i] = (byte)i;
                    else
                    {
                        var newR = (byte)Math.Min(palette[i].Red * coeff, byte.MaxValue);
                        var newG = (byte)Math.Min(palette[i].Green * coeff, byte.MaxValue);
                        var newB = (byte)Math.Min(palette[i].Blue * coeff, byte.MaxValue);
                        var candidate = new tr_color() { Red = newR, Green = newG, Blue = newB };
                        result[palette.Length * k + i] = (byte)FindClosestColor(candidate, palette);
                    }
                }
            }
            return result;
        }

        private static int FindClosestColor(tr_color color, tr_color[] palette)
        {
            int colorReturn = 0;

            int biggestDifference = 1000;
            for (int i = 0; i < palette.Length; i++)
            {
                var match = Math.Sqrt(Math.Pow(color.Red   - palette[i].Red,   2) + 
                                      Math.Pow(color.Green - palette[i].Green, 2) + 
                                      Math.Pow(color.Blue  - palette[i].Blue,  2));

                if (match < biggestDifference)
                {
                    colorReturn = i;
                    biggestDifference = (int)match;
                }
            }

            return colorReturn;
        }
    }
}
