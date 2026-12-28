using DirectXTexNet;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.IO;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Compilers.TombEngine
{
    public sealed partial class LevelCompilerTombEngine
    {
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();
        private List<ImageC> _spritesTexturesPages;

        private ImageC GetSkyTexture()
        {
            ReportProgress(96, "Building sky texture");

            // Read sky texture
            string skyFileName = _level.Settings.MakeAbsolute(_level.Settings.SkyTextureFilePath);
            if (!string.IsNullOrEmpty(skyFileName) && !File.Exists(skyFileName))
            {
                _progressReporter.ReportWarn("Specified sky texture not found, using default.");
                skyFileName = null;
            }
            else
                ReportProgress(96, "Reading sky texture: " + skyFileName);

            return _level.Settings.LoadSkyTexture(skyFileName);
        }

        private void BuildMaterials()
        {
            ReportProgress(0, "Building materials");

            var supported = new List<string>();
            if (System.Runtime.Intrinsics.X86.Avx2.IsSupported) supported.Add("AVX2");
            if (System.Runtime.Intrinsics.X86.Ssse3.IsSupported) supported.Add("SSSE3");
            if (System.Runtime.Intrinsics.X86.Sse2.IsSupported) supported.Add("SSE2");

            if (supported.Count > 0)
                ReportProgress(0, "   Supported SIMD instruction sets: " + string.Join(", ", supported));

            // Collect all materials used in the level, using sidecar loading if possible.
            // All textures are stored in the filesystem except for Wad2 embedded textures that
            // will require a dedicated material handling.

            // Add a generic material (to use for example with embedded Wad2 textures).
            // It is given a distinctive name so it can't collide with a material that gets its name
            // derived from a level texture file (e.g. the "default.png" placeholder texture).
            _materialDictionary.Add(MaterialData.DefaultMaterialName, new MaterialData { Name = MaterialData.DefaultMaterialName });
            _materialNames.Add(MaterialData.DefaultMaterialName);

            // Sidecar load level textures
            foreach (var texture in _level.Settings.Textures)
            {
                if (!_materialDictionary.ContainsKey(texture.Image.FileName))
                {
                    try
                    {
                        var materialData = MaterialData.TryLoadForTexture(texture, texture.Image.FileName);
                        _materialDictionary.Add(texture.Image.FileName, materialData);
                        _materialNames.Add(texture.Image.FileName);
                    }
                    catch (Exception)
                    {
                        string externalMaterialDataPath = Path.Combine(
                                Path.GetDirectoryName(texture.Image.FileName),
                                Path.GetFileNameWithoutExtension(texture.Image.FileName) + ".xml");

                        _progressReporter.ReportWarn($"Error while processing: {externalMaterialDataPath}");
                        throw;
                    }
                }
            }

            // Sidecar load imported geometry textures
            foreach (var importedGeometry in _level.Settings.ImportedGeometries)
                foreach (var texture in importedGeometry.Textures)
                {
                    if (!_materialDictionary.ContainsKey(texture.Image.FileName))
                    {
                        var materialData = MaterialData.TryLoadForTexture(texture, texture.Image.FileName);
                        _materialDictionary.Add(texture.Image.FileName, materialData);
                        _materialNames.Add(texture.Image.FileName);
                    }
                }

            // Sidecar load external Wad2 textures
            foreach (var wad in _level.Settings.Wads)
                foreach (var texture in wad.Wad.MeshTexturesUnique.Where(t => !string.IsNullOrEmpty(t.AbsolutePath)))
                {
                    if (!_materialDictionary.ContainsKey(texture.AbsolutePath))
                    {
                        var materialData = MaterialData.TryLoadForTexture(texture, texture.AbsolutePath);
                        _materialDictionary.Add(texture.AbsolutePath, materialData);
                        _materialNames.Add(texture.AbsolutePath);
                    }
                }

            EnsureUniqueMaterialNames();

            // Make all level texturs paths absolute for comparing them with imported geometry textures
            // and Wad2 external textures.
            // Imported geometry textures and Wad2 external textures are always stored as absolute paths,
            // insted level textures have the relative syntax.

            foreach (var texture in _level.Settings.Textures)
                texture.AbsolutePath = _level.Settings.MakeAbsolute(texture.Path);

            ReportProgress(0, $"   Number of materials: {_materialDictionary.Count}");
        }

        private void EnsureUniqueMaterialNames()
        {
            var usedNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var material in _materialDictionary)
            {
                var baseName = string.IsNullOrWhiteSpace(material.Value.Name) ? Path.GetFileNameWithoutExtension(material.Key) : material.Value.Name.Trim();
                if (string.IsNullOrWhiteSpace(baseName))
                    baseName = "Material";

                if (!usedNames.TryGetValue(baseName, out var count))
                {
                    usedNames[baseName] = 1;
                    material.Value.Name = baseName;
                    continue;
                }

                count++;
                usedNames[baseName] = count;

                var uniqueName = baseName + "_" + count;
                _progressReporter.ReportWarn($"Duplicate material name '{baseName}' detected. Renamed compiled material to '{uniqueName}'.");
                material.Value.Name = uniqueName;
            }
        }

        private void BuildSprites()
        {
            ReportProgress(59, "Building sprites");
            var spriteSequences = _level.Settings.WadGetAllSpriteSequences();

            var sprites = SpriteSequences<TombEngineSpriteTexture>.Build(spriteSequences.Values,
                new SpriteAllocator(new TombEngineSpritePackingRules(_limits[Limit.TexPageSize], _level.Settings.TexturePadding)), _progressReporter, SpriteTextureOf);

            _spritesTexturesPages = sprites.Pages;
            _spriteSequences = sprites.Sequences;
            _spriteTextures = sprites.Textures;

#if DEBUG
            for (int n = 0; n < _spritesTexturesPages.Count; n++)
            {
                using (var bmp = _spritesTexturesPages[n].ToBitmap())
                {
                    int atlasSize = bmp.Width;

                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                    {
                        foreach (var sprite in _spriteTextures)
                        {
                            var spriteBoundingBox = new System.Drawing.Rectangle(
                                    (int)(sprite.X1 * _spritesTexturesPages[n].Width),
                                    (int)(sprite.Y1 * _spritesTexturesPages[n].Height),
                                    (int)((sprite.X2 - sprite.X1) * _spritesTexturesPages[n].Width),
                                    (int)((sprite.Y3 - sprite.Y2) * _spritesTexturesPages[n].Height));
                            g.DrawRectangle(System.Drawing.Pens.GreenYellow, spriteBoundingBox);
                        }
                        bmp.Save("OutputDebug\\SpritesAtlas" + n + ".png");
                    }
                }
            }
#endif 
        }

        private TombEngineSpriteTexture SpriteTextureOf(WadSprite sprite, SpriteAllocator.Result packInfo, List<ImageC> pages)
        {
            int padding = _level.Settings.TexturePadding;

            float x = (packInfo.Pos.X + padding) / (float)pages[packInfo.OutputTextureID].Width;
            float y = (packInfo.Pos.Y + padding) / (float)pages[packInfo.OutputTextureID].Height;
            float w = (sprite.Texture.Image.Width - 1) / (float)pages[packInfo.OutputTextureID].Width;
            float h = (sprite.Texture.Image.Height - 1) / (float)pages[packInfo.OutputTextureID].Height;

            var newTexture = new TombEngineSpriteTexture();

            newTexture.Tile = packInfo.OutputTextureID;
            newTexture.X1 = x;
            newTexture.Y1 = y;
            newTexture.X2 = x + w;
            newTexture.Y2 = y;
            newTexture.X3 = x + w;
            newTexture.Y3 = y + h;
            newTexture.X4 = x;
            newTexture.Y4 = y + h;

            return newTexture;
        }

        static bool DoesTypeMatch(byte[] type, string value)
        {
            if (type[0] == value[0] &&
                type[1] == value[1] &&
                type[2] == value[2] &&
                type[3] == value[3])
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        private unsafe byte[] GetCompressedTexture(ImageC image, DXGI_FORMAT format)
        {
            byte[] pixelData = image.ToByteArray();
            int slicePitch = image.Width * ImageC.PixelSize * image.Height;

            using var srcImage = TexHelper.Instance.Initialize2D(
                DXGI_FORMAT.B8G8R8A8_UNORM, image.Width, image.Height, 1, 1, CP_FLAGS.NONE);

            fixed (byte* pData = pixelData)
            {
                var destImg = srcImage.GetImage(0);
                Buffer.MemoryCopy(pData, (void*)destImg.Pixels, slicePitch, slicePitch);
            }

            using var mipChain = srcImage.GenerateMipMaps(
                TEX_FILTER_FLAGS.DEFAULT, 0);

            using var compressed = mipChain.Compress(
                format, TEX_COMPRESS_FLAGS.PARALLEL, 0.5f);

            using var ddsStream = compressed.SaveToDDSMemory(DDS_FLAGS.NONE);

            byte[] result = new byte[ddsStream.Length];
            ddsStream.Read(result, 0, result.Length);
            return result;
        }

        void WriteTextureData(BinaryWriterEx writer)
        {
            ReportProgress(90, "Writing texture data...");

            List<TombEngineAtlas>[] groups = [_textureInfoManager.RoomsAtlas, _textureInfoManager.MoveablesAtlas, _textureInfoManager.StaticsAtlas, _textureInfoManager.AnimatedAtlas];

            // The library that compresses textures uses all threads for each picture already.
            PictureEncodingQueue encodedPictures = _level.Settings.CompressTextures
                ? null
                : new PictureEncodingQueue([.. groups.SelectMany(group => group).SelectMany(PicturesOf), .. _spritesTexturesPages], static picture => picture.EncodePngFast());

            foreach (List<TombEngineAtlas> group in groups)
                WriteAtlas(writer, group, encodedPictures);

            // Sprites textures
            writer.Write(_spritesTexturesPages.Count);
            foreach (var atlas in _spritesTexturesPages)
            {
				writer.Write(atlas.Width);
				writer.Write(atlas.Height);

				WriteImageFast(writer, atlas, DXGI_FORMAT.BC3_UNORM, encodedPictures);
            }

            // Sky texture
            var sky = GetSkyTexture();
			writer.Write(sky.Width);
			writer.Write(sky.Height);
			WriteImageFast(writer, sky, DXGI_FORMAT.BC3_UNORM, null);
		}

        // The pictures of an atlas in the order in which they are written.
        private static IEnumerable<ImageC> PicturesOf(TombEngineAtlas atlas)
            => new[] { atlas.ColorMap, atlas.NormalMap, atlas.ORSHMap, atlas.EmissiveMap }.OfType<ImageC>();

        // The next picture of the queue has to be the one to write. Without a queue, the picture is encoded here.
        void WriteImageFast(BinaryWriterEx writer, ImageC image, DXGI_FORMAT compressionFormat, PictureEncodingQueue encodedPictures)
        {
            byte[] data = encodedPictures?.TakeNext()
                ?? (_level.Settings.CompressTextures ? GetCompressedTexture(image, compressionFormat) : image.EncodePngFast());

            writer.Write(data.Length);
            writer.Write(data);
        }

        void WriteAtlas(BinaryWriterEx writer, List<TombEngineAtlas> atlasList, PictureEncodingQueue encodedPictures)
        {
            writer.Write(atlasList.Count);
            foreach (var atlas in atlasList)
            {
                writer.Write(atlas.ColorMap.Width);
                writer.Write(atlas.ColorMap.Height);

                WriteImageFast(writer, atlas.ColorMap, DXGI_FORMAT.BC3_UNORM, encodedPictures);

                writer.Write(atlas.NormalMap is not null);
                if (atlas.NormalMap is not null)
                {
                    WriteImageFast(writer, atlas.NormalMap.Value, DXGI_FORMAT.BC5_UNORM, encodedPictures);
                }

                writer.Write(atlas.ORSHMap is not null);
                if (atlas.ORSHMap is not null)
                {
                    WriteImageFast(writer, atlas.ORSHMap.Value, DXGI_FORMAT.BC3_UNORM, encodedPictures);
                }

                writer.Write(atlas.EmissiveMap is not null);
                if (atlas.EmissiveMap is not null)
                {
                    WriteImageFast(writer, atlas.EmissiveMap.Value, DXGI_FORMAT.BC3_UNORM, encodedPictures);
                }
            }
        }
    }
}
