using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TombLib.IO;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.Util
{
    public class TexInfoManager
    {
        private const int _minimumPadding = 1;
        private const int _minimumTileSize = 256;
        private const float _animTextureLookupMargin = 5.0f;

        // We need to keep level reference for padding and bumpmap references.

        protected readonly Level _level;
        protected readonly IProgressReporter _progressReporter;

        // Defines if all data has been laid out and texture manager is in finalized state.
        // If user tries to add textures after that, texture manager will throw an exception.

        private bool _dataHasBeenLaidOut = false;

        // Two lists of animated textures contain reference animation versions for each sequence
        // and actual found animated texture sequences in rooms. When compiler encounters a tile
        // which is similar to one of the reference animation versions, it copies it into actual
        // animations list with all respective frames. Any new comparison is made with actual
        // animation sequences at first, so next found similar tile will refer to already existing
        // animation version.
        // On packing, list of actual anim textures is added to main ParentTextures list, so only
        // versions existing in level file are added to texinfo list. Rest from reference list
        // is ignored.

        private List<ParentAnimatedTexture> _referenceAnimTextures = new List<ParentAnimatedTexture>();
        private List<ParentAnimatedTexture> _actualAnimTextures = new List<ParentAnimatedTexture>();

        // UVRotate count should be placed after anim texture data to identify how many first anim seqs
        // should be processed using UVRotate engine function

        public int UvRotateCount => _animTextureSequences.Count(seq => seq.Origin.IsUvRotate);

        // List of parent textures should contain all "ancestor" texture areas in which all variations
        // are placed, including mirrored and rotated ones.

        private List<ParentTextureArea> _parentTextures = new List<ParentTextureArea>();

        // MaxTileSize defines maximum size to which parent can be inflated by incoming child, if
        // inflation is allowed.

        private ushort MaxTileSize = _minimumTileSize;

        // If padding value is 0, 1 px padding will be forced on object textures anyway,
        // because yet we don't have a mechanism to specify UV adjustment in converted WADs.

        private ushort _padding = 8;

        // TexInfoCount is internally a "reference counter" which is also used to get new TexInfo IDs.
        // Since generation of TexInfos is an one-off serialized process, we can safely use it in
        // serial manner as well.

        public int TexInfoCount { get; private set; } = 0;

        // Final texture pages and its counters

        public int NumRoomPages { get; private set; }
        public ImageC RoomPages { get; private set; }

        public int NumObjectsPages { get; private set; }
        public ImageC ObjectsPages { get; private set; }

        public int NumBumpPages { get; private set; }
        public ImageC BumpPages { get; private set; }

        // Precompiled object textures are kept in this dictionary.

        private SortedDictionary<int, ObjectTexture> _objectTextures;

        // The sequences that the level file lists are kept separately to avoid
        // messing up after texture page cleanup.

        private List<AnimatedSequence> _animTextureSequences = [];

        // Expose the latter publicly, because TRNG compiler needs it
        public ReadOnlyCollection<KeyValuePair<AnimatedTextureSet, ReadOnlyCollection<ushort>>> AnimatedTextures
        {
            get
            {
                var result = new List<KeyValuePair<AnimatedTextureSet, ReadOnlyCollection<ushort>>>();
                foreach (var sequence in _animTextureSequences)
                    result.Add(new KeyValuePair<AnimatedTextureSet, ReadOnlyCollection<ushort>>
                        (sequence.Origin, sequence.Frames.Select(frame => (ushort)frame.TexInfoIndex).ToList().AsReadOnly()));
                return result.AsReadOnly();
            }
        }

        // ParentTextureArea is a texture area which contains all other texture areas which are
        // completely inside current one. Bumpmapping parameter define that parent is different,
        // hence two TextureAreas with same UV coordinates but with different BumpLevel will be 
        // saved as different parents.

        public class ParentTextureArea
        {
            public VectorInt2 PositionInPage { get; set; }
            public int Page { get; set; }
            public PagePadding Padding { get; set; }
            public bool SqueezeAndDuplicate { get; set; } // Needed for UVRotate

            public Texture Texture { get; private set; }
            public TextureDestination Destination { get; set; }

            // Waterfall textures need to stay on top of texture page without
            // padding, because of extremely ugly Core Design waterfall UVRotate hack.
            private bool _topmostAndUnpadded;
            public bool TopmostAndUnpadded
            {
                get { return _topmostAndUnpadded; }
                set { if (value) _topmostAndUnpadded = value; }
            }

            private Rectangle2 _area;
            public Rectangle2 Area
            {
                get { return _area; }
                set { _area = ParentTextureAreaBounds.Grow(_area, value, Children); }
            }

            public List<ChildTextureArea> Children;

            // Generates new ParentTextureArea from raw texture coordinates.
            public ParentTextureArea(TextureArea texture, TextureDestination destination)
            {
                // Round area to nearest pixel to prevent rounding errors further down the line.
                // Use ParentArea to create a parent for textures which were applied with group texturing tools.
                _area = texture.ParentArea.IsZero ? texture.GetRect().Round() : texture.ParentArea.Round();
                Initialize(texture.Texture, destination);
            }

            // Generates new ParentTextureArea from given area in texture.
            public ParentTextureArea(Rectangle2 area, Texture texture, TextureDestination destination)
            {
                _area = area;
                Initialize(texture, destination);
            }

            private void Initialize(Texture texture, TextureDestination destination)
            {
                Children = new List<ChildTextureArea>();

                Texture = texture;
                Destination = destination;
                SqueezeAndDuplicate = false;
            }

            // Compare parent's properties with incoming texture properties.
            public bool ParametersSimilar(TextureArea incomingTexture, TextureDestination destination)
            {
                if (Destination != destination)
                    return false;

                // See if texture is the same
                TextureHashed incoming = incomingTexture.Texture as TextureHashed;
                TextureHashed current = Texture as TextureHashed;

                // First case here should never happen, unless we find a way to texture rooms
                // with WAD textures or vice versa.
                if ((incoming == null) != (current == null))
                    return false;
                else if (incoming != null)
                    return incoming.Hash == current.Hash;
                else
                    return incomingTexture.Texture.GetHashCode() == Texture.GetHashCode();
            }

            // Compare raw bitmap data of given area with incoming texture
            public TextureArea? TextureSimilar(TextureArea texture)
            {
                // Only scan if:
                //  - Parent is room texture
                //  - Parent's texture isn't the same as incoming texture
                //  - Incoming texture is either from imported geometry or wad

                if (Texture != texture.Texture && Texture is LevelTexture &&
                   (texture.Texture is ImportedGeometryTexture || texture.Texture is WadTexture))
                {
                    var rr = texture.GetRect();
                    var pp0 = texture.Texture.Image.GetPixel((int)rr.TopLeft.X, (int)rr.TopLeft.Y);
                    var pp1 = texture.Texture.Image.GetPixel((int)rr.TopRight.X - 1, (int)rr.TopRight.Y);
                    var pp2 = texture.Texture.Image.GetPixel((int)rr.BottomRight.X - 1, (int)rr.BottomRight.Y - 1);
                    var pp3 = texture.Texture.Image.GetPixel((int)rr.BottomLeft.X, (int)rr.BottomLeft.Y - 1);
                    var pp4 = texture.Texture.Image.GetPixel((int)rr.Width / 2, (int)rr.Height / 2);

                    foreach (var child in Children)
                    {
                        // Compare size. If no match, it's not similar texture
                        var r = child.GetRect();
                        if (r.Width != rr.Width || r.Height != rr.Height)
                            continue;

                        // Compare 4 corner pixels and center to quickly filter out wrong results
                        var p0 = Texture.Image.GetPixel((int)r.TopLeft.X, (int)r.TopLeft.Y);
                        var p1 = Texture.Image.GetPixel((int)r.TopRight.X - 1, (int)r.TopRight.Y);
                        var p2 = Texture.Image.GetPixel((int)r.BottomRight.X - 1, (int)r.BottomRight.Y - 1);
                        var p3 = Texture.Image.GetPixel((int)r.BottomLeft.X, (int)r.BottomLeft.Y - 1);
                        var p4 = texture.Texture.Image.GetPixel((int)r.Width / 2, (int)r.Height / 2);
                        if (p0 != pp0 || p1 != pp1 || p2 != pp2 || p3 != pp3 || p4 != pp4)
                            continue;

                        // All pixels match. Now compare all raw data
                        var hash1 = Hash.FromByteArray(texture.Texture.Image.ToByteArray(rr));
                        var hash2 = Hash.FromByteArray(Texture.Image.ToByteArray(r));

                        if (hash1 == hash2)
                        {
                            // Replace texture set with found one and substitute texture coordinates
                            var newtex = texture;
                            var shift = r.TopLeft - rr.TopLeft;
                            newtex.Texture = Texture;
                            newtex.TexCoord0 += shift;
                            newtex.TexCoord1 += shift;
                            newtex.TexCoord2 += shift;
                            if (child.AbsCoord.Length > 3)
                                newtex.TexCoord3 += shift;
                            else
                                newtex.TexCoord3 = newtex.TexCoord2;

                            return newtex;
                        }
                    }
                }

                return null;
            }

            // Check if bumpmapping could be assigned to parent.
            // NOTE: This function is only used to check if bumpmap is possible, DO NOT use it to check ACTUAL bumpmap level!
            public BumpMappingLevel BumpLevel(TRVersion.Game version)
            {
                if (Texture is LevelTexture && EngineSpec.OfOrUnknown(version).Textures.GetsBumpMaps)
                {
                    var tex = Texture as LevelTexture;
                    if (!String.IsNullOrEmpty(tex.BumpPath))
                        return BumpMappingLevel.Level1; // tomb4 doesn't care about specific flag value
                    else
                    {
                        var bumpLevel = tex.GetBumpMappingLevelFromTexCoord(Area.GetMid());
                        return bumpLevel.HasValue ? bumpLevel.Value : BumpMappingLevel.None;
                    }
                }
                return BumpMappingLevel.None;
            }

            // Checks if parameters are similar to another texture area, and if so,
            // also checks if texture area is enclosed in parent's area.
            public bool IsPotentialParent(TextureArea texture, TextureDestination destination, bool allowOverlaps, uint maxOverlappedSize)
                => ParametersSimilar(texture, destination) && ParentTextureAreaBounds.CanTake(_area, texture.GetRect(), allowOverlaps, maxOverlappedSize);

            // Checks if incoming texture is similar in parameters and encloses parent area.
            public bool IsPotentialChild(TextureArea texture, TextureDestination destination)
                => (ParametersSimilar(texture, destination) && texture.GetRect().Round().Contains(_area));

            // Adds texture as a child to existing parent, with recalculating coordinates to relative.
            public ChildTextureArea AddChild(TextureArea texture, bool isForTriangle)
            {
                var child = ChildTextureArea.Of(texture, isForTriangle, Area.Start);
                Children.Add(child);

                // Expand parent area, if needed
                var rect = texture.GetRect();
                if (!Area.Contains(rect))
                    Area = Area.Union(rect).Round();

                return child;
            }

            // Moves child to another parent. This is intended to work only within same texture set.
            public void MoveChild(ChildTextureArea child, ParentTextureArea newParent)
                => newParent.Children.Add(child.RelativeTo(newParent.Area.Start));

            // Moves child to another parent by absolute coordinate. This is intended to work between texture sets.
            public void MoveChildWithoutRepositioning(ChildTextureArea child, ParentTextureArea newParent)
                => newParent.Children.Add(child.MovedTo(newParent.Area.Start));

            public void MergeParents(List<ParentTextureArea> parentList, List<ParentTextureArea> parents)
            {
                foreach (var parent in parents)
                {
                    Area = Area.Union(parent.Area);
                    TopmostAndUnpadded |= parent.TopmostAndUnpadded; // Refresh topmost flag

                    foreach (var child in parent.Children)
                        parent.MoveChild(child, this);

                    parent.Children.Clear();
                }

                parents.ForEach(item => parentList.Remove(item));
            }
        }

        // ParentAnimatedTexture contains all precompiled frames of a specific anim texture set.
        // Since animated textures can overlap (especially with animators), we store list of frames
        // as a list of parents. Children and parents are added in sequential order, so no sorting
        // must be made on CompiledAnimation.

        public class ParentAnimatedTexture : ICloneable
        {
            public ParentAnimatedTexture Clone()
            {
                var result = new ParentAnimatedTexture(Origin) { ShowsPart = ShowsPart };
                result.CompiledAnimation = new List<ParentTextureArea>();

                foreach (var parent in CompiledAnimation)
                {
                    var newParent = new ParentTextureArea(parent.Area, parent.Texture, parent.Destination);

                    // Squeeze and duplicate bitmap data for UVRotate texture sets
                    newParent.SqueezeAndDuplicate = Origin.IsUvRotate;

                    foreach (var child in parent.Children)
                        newParent.Children.Add(child.Clone());

                    result.CompiledAnimation.Add(newParent);
                }
                return result;
            }
            object ICloneable.Clone() => Clone();

            public AnimatedTextureSet Origin;

            // Whether the frames are cut to a part (AnimatedTexturePart). Only a face that shows that part of a frame
            // takes it; a face that shows the same pixels as an ordinary texture stays still.
            public bool ShowsPart;

            public List<ParentTextureArea> CompiledAnimation = new List<ParentTextureArea>();

            public ParentAnimatedTexture(AnimatedTextureSet origin)
            {
                Origin = origin;
            }
        }

        private class ObjectTexture
        {
            public int Tile;
            public VectorInt2[] TexCoord = new VectorInt2[4];
            public ushort UVAdjustmentFlag;

            public bool IsForTriangle;
            public bool IsForRoom;
            public BlendMode BlendMode;
            public BumpMappingLevel BumpLevel;

            public ObjectTexture(ParentTextureArea parent, ChildTextureArea child, TRVersion.Game version, float maxTextureSize)
            {
                BlendMode = child.BlendMode;
                BumpLevel = parent.BumpLevel(version);
                IsForRoom = parent.Destination == TextureDestination.RoomOrAggressive;
                ClassicFileFormat format = ClassicFileFormat.Of(version);

                IsForTriangle = child.IsForTriangle;
                Tile = parent.Page;
                UVAdjustmentFlag = (ushort)TextureExtensions.GetTextureShapeType(child.RelCoord, IsForTriangle);

                // At first, collect absolute coords
                var coords = new Vector2[4];
                for (int i = 0; i < child.RelCoord.Length; i++)
                {
                    coords[i] = new Vector2(child.RelCoord[i].X + (float)(parent.PositionInPage.X + parent.Padding.Left),
                                            child.RelCoord[i].Y + (float)(parent.PositionInPage.Y + parent.Padding.Top));
                    
                    // If padding exists, apply half-pixel blow-up as countermeasure for hardcoded TR4-5 AdjustUV mapping correction.
                    if (format.CompensatesTextureAdjustment)
                        coords[i] -= IsForTriangle ? TextureExtensions.CompensationTris[UVAdjustmentFlag, i] :
                                                     TextureExtensions.CompensationQuads[UVAdjustmentFlag, i];
                }

                // TR3 uses unique texel alignment algorithm without which all textures tend to break.
                // But for some reason texel alignment without padding breaks adjacent textures
                // in TR3, so bypass it for such cases. This remains the case in TR3X - offer an
                // alternative in the future via the injector.

                if (format.HasHalfPixelTextureCorners)
                {
                    for (int i = 0; i < child.RelCoord.Length; i++)
                        coords[i] -= new Vector2(0.5f);
                }
                else
                {
                    // If no padding exists, natively chop 0.5px from every side.
                    // This works better than Core's clunky AdjustUV method.

                    if (parent.Padding.IsNone)
                        coords = MathC.CorrectTexCoords(coords, IsForTriangle, 0.5f);
                }

                for (int i = 0; i < child.RelCoord.Length; i++)
                {
                    // Clamp coordinates that are possibly out of bounds
                    coords[i].X = (float)MathC.Clamp(coords[i].X, 0, maxTextureSize);
                    coords[i].Y = (float)MathC.Clamp(coords[i].Y, 0, maxTextureSize);

                    // Pack coordinates into 2-byte set (whole and frac parts)
                    TexCoord[i] = new VectorInt2((((int)Math.Truncate(coords[i].X)) << 8) + (int)(Math.Floor(coords[i].X % 1.0f * 255.0f)),
                                                 (((int)Math.Truncate(coords[i].Y)) << 8) + (int)(Math.Floor(coords[i].Y % 1.0f * 255.0f)));
                }

                if (child.IsForTriangle)
                    TexCoord[3] = TexCoord[2];
            }

            public Rectangle2 GetRect()
            {
                if (IsForTriangle)
                    return Rectangle2.FromCoordinates(TexCoord[0], TexCoord[1], TexCoord[2]);
                else
                    return Rectangle2.FromCoordinates(TexCoord[0], TexCoord[1], TexCoord[2], TexCoord[3]);
            }
        }

        public TexInfoManager(Level level, IProgressReporter progressReporter, int maxTileSize = -1)
        {
            _level = level;
            _padding = (ushort)level.Settings.TexturePadding;
            _progressReporter = progressReporter;

            if (maxTileSize > 0 && MathC.IsPowerOf2(maxTileSize))
            {
                MaxTileSize = (ushort)maxTileSize;
            }
            else
            {
                MaxTileSize = _minimumTileSize;
            }

            GenerateAnimLookups(_level.Settings.AnimatedTextureSets);  // Generate anim texture lookup table
        }

        // Adds a texture area to a parent area that holds it, or as a new parent area which takes in the ones that it holds. Frames of an animation may also join a parent that they overlap.

        private ChildTextureArea AddArea(TextureArea texture, List<ParentTextureArea> parentList, TextureDestination destination, bool isForTriangle, bool allowOverlaps)
        {
            foreach (var parent in parentList)
            {
                if (parent.IsPotentialParent(texture, destination, allowOverlaps, MaxTileSize))
                    return parent.AddChild(texture, isForTriangle);
            }

            var heldParents = parentList.Where(item => item.IsPotentialChild(texture, destination)).ToList();
            var newParent = new ParentTextureArea(texture, destination);
            var child = newParent.AddChild(texture, isForTriangle);

            newParent.MergeParents(parentList, heldParents);
            parentList.Add(newParent);

            return child;
        }

        public struct Result
        {
            // TexInfoIndex is saved as int for forward compatibility with engines such as TombEngine.
            public int TexInfoIndex;

            // Rotation value indicate that incoming TextureArea should be rotated N times. 
            // This approach allows to tightly pack TexInfos in same manner as tom2pc does.
            // As result, CreateFace3/4 should return a face with changed index order.
            public byte Rotation;

            // This value indicates that if used on triangle, it must be converted to
            // degenerate quad. It's needed to fake UVRotate application to triangular areas.
            public bool ConvertToQuad;

            public tr_face3 CreateFace3(ushort[] indices, bool doubleSided, ushort lightingEffect)
            {
                if (indices.Length != 3)
                    throw new ArgumentOutOfRangeException(nameof(indices.Length));

                ushort objectTextureIndex = (ushort)(TexInfoIndex | (doubleSided ? 0x8000 : 0));
                ushort[] transformedIndices = FaceCorners.Turn(indices, Rotation);

                return new tr_face3 { Vertices = transformedIndices, Texture = objectTextureIndex, LightingEffect = lightingEffect };
            }

            public tr_face4 CreateFace4(ushort[] indices, bool doubleSided, ushort lightingEffect)
            {
                if (indices.Length != 4)
                    throw new ArgumentOutOfRangeException(nameof(indices.Length));

                ushort objectTextureIndex = (ushort)(TexInfoIndex | (doubleSided ? 0x8000 : 0));
                ushort[] transformedIndices = FaceCorners.Turn(indices, Rotation);

                return new tr_face4 { Vertices = transformedIndices, Texture = objectTextureIndex, LightingEffect = lightingEffect };
            }
        }

        // Gets existing TexInfo child index if there is similar one in parent textures list.

        private Result? GetTexInfo(TextureRequest request, List<ParentTextureArea> parentList, bool checkParameters = true, bool scanOtherSets = false, float lookupMargin = 0.0f)
        {
            var areaToLook = request.Area;
            var isForTriangle = request.IsForTriangle;

            var lookupCoordinates = new Vector2[isForTriangle ? 3 : 4];
            for (int i = 0; i < lookupCoordinates.Length; i++)
                lookupCoordinates[i] = areaToLook.GetTexCoord(i);

            foreach (var parent in parentList)
            {
                // Parents with different attributes are quickly discarded
                if (!parent.ParametersSimilar(areaToLook, request.Destination))
                {
                    // Try to identify if similar texture info from another texture set is present 
                    // by checking hash of the image area. If match is found, substitute lookup coordinates.

                    if (!scanOtherSets) continue;

                    var sr = parent.TextureSimilar(areaToLook);
                    if (!sr.HasValue) continue;

                    for (int i = 0; i < lookupCoordinates.Length; i++)
                        lookupCoordinates[i] = sr.Value.GetTexCoord(i);
                }

                // Extract each children's absolute coordinates and compare them to incoming texture coordinates.
                foreach (var child in parent.Children)
                {
                    // If parameters are different, children is quickly discarded from comparison.
                    if ((checkParameters && areaToLook.BlendMode != child.BlendMode) || child.IsForTriangle != isForTriangle)
                        continue;

                    // Test if coordinates are mutually equal and return resulting rotation if they are
                    var result = TexInfoLookupRules.Classic.FindRotation(child.AbsCoord, lookupCoordinates, lookupMargin);
                    if (result != TexInfoLookupRules.NoMatch)
                    {
                        // Refresh topmost flag, as same texture may be applied to faces with different topmost priority
                        parent.TopmostAndUnpadded |= request.TopmostAndUnpadded;

                        // Refresh parent area (only in case it's from the same texture set, otherwise clashes are possible)
                        if (areaToLook.Texture == parent.Texture && !areaToLook.ParentArea.IsZero)
                            parent.Area = areaToLook.ParentArea;

                        // Child is rotation-wise equal to incoming area
                        return new Result() { TexInfoIndex = child.TexInfoIndex, Rotation = (byte)result };
                    }
                }
            }

            return null; // No equal entry, new should be created
        }

        // Gets the texture info for what a face asks for.

        public Result AddTexture(TextureRequest request)
        {
            if (_dataHasBeenLaidOut)
                throw new InvalidOperationException("Data has been already laid out for this TexInfoManager. Reinitialize it if you want to restart texture collection.");

            var texture = request.Area;
            var isForTriangle = request.IsForTriangle;

            if ((isForTriangle && texture.AreTriangleCoordsOutOfBounds(256.0f)) || (!isForTriangle && texture.AreQuadCoordsOutOfBounds(256.0f)))
            {
                _progressReporter.ReportWarn("Texture (" + texture.TexCoord0 + ", " + texture.TexCoord1 + ", " + 
                    texture.TexCoord2 + ", " + texture.TexCoord3 + ") is out of bounds and will be ignored.");
                return new Result();
            }

            if (texture.ParentArea.Width > MaxTileSize || texture.ParentArea.Height > MaxTileSize)
            {
                _progressReporter.ReportWarn("Texture (" + texture.TexCoord0 + ", " + texture.TexCoord1 + ", " + 
                    texture.TexCoord2 + ", " + texture.TexCoord3 + ") has incorrect parent area which has been reset. " + 
                    "Possibly UV-mapped mesh with texture bigger than " + MaxTileSize + " in size.");
                texture.ParentArea = Rectangle2.Zero;
                request = request with { Area = texture };
            }

            // Only try to remap animated textures if fast mode is disabled
            bool remapAnimatedTextures = _level.Settings.RemapAnimatedTextures && !_level.Settings.FastMode;

            // UVRotate hack is needed for TR4-5, because we couldn't figure real Core's UVRotate approach. 
            // For TombEngine, hopefully no such hack will be needed.
            var uvRotateHack = _level.Settings.Engine.Textures.Plays(AnimatedTextureAnimationType.UVRotate);

            // An animated texture never goes to the top of a page.
            var animationRequest = request with { TopmostAndUnpadded = false };

            // If UVRotate hack is needed and texture is triangle, prepare a quad substitute reference for animation lookup.
            var quadRequest = animationRequest with { Area = uvRotateHack && isForTriangle ? texture.RestoreQuadWithRotation() : texture, IsForTriangle = false };

            // Try to compare incoming texture with existing anims and return animation frame
            if (_actualAnimTextures.Count > 0)
                foreach (var actualTex in _actualAnimTextures)
                {
                    if (actualTex.ShowsPart)
                        continue;

                    // If current animation set is UVRotate set and UVRotate hack is needed, pass the texture as quad
                    var toQuad = actualTex.Origin.IsUvRotate && uvRotateHack;

                    var existing = GetTexInfo(toQuad ? quadRequest : animationRequest, actualTex.CompiledAnimation, true, remapAnimatedTextures, _animTextureLookupMargin);
                    if (existing.HasValue)
                        return new Result() { ConvertToQuad = toQuad, Rotation = existing.Value.Rotation, TexInfoIndex = existing.Value.TexInfoIndex };

                }

            // Now try to compare incoming texture with lookup anim seq table
            if (_referenceAnimTextures.Count > 0)
                foreach (var refTex in _referenceAnimTextures)
                {
                    // If current animation set is UVRotate set and UVRotate hack is needed, pass the texture as quad
                    var toQuad = refTex.Origin.IsUvRotate && uvRotateHack;

                    // If reference set found, generate actual one and immediately return fresh result
                    if (GetTexInfo(toQuad ? quadRequest : animationRequest, refTex.CompiledAnimation, false, remapAnimatedTextures, _animTextureLookupMargin).HasValue)
                    {
                        GenerateAnimTexture(refTex, request);
                        var result = AddTexture(request);
                        return new Result() { ConvertToQuad = toQuad, Rotation = result.Rotation, TexInfoIndex = result.TexInfoIndex };
                    }
                }

            // The group texturing tools spread a frame over several faces, so look for a frame of which the texture is a part
            if (request.Destination == TextureDestination.RoomOrAggressive && AnimatedTexturePart.Find(_level.Settings.AnimatedTextureSets, texture, isForTriangle, _animTextureLookupMargin) is { } part)
                return AddAnimatedTexturePart(part, isForTriangle);

            // No animated textures identified, add texture as ordinary one
            return AddOrdinaryTexture(request);
        }

        // Gets the texture info of a part of an animation frame, from the animation of that part which another face already
        // made or else from a new one.

        private Result AddAnimatedTexturePart(AnimatedTexturePart part, bool isForTriangle)
        {
            var request = new TextureRequest(part.Shown, TextureDestination.RoomOrAggressive, isForTriangle);

            foreach (var actualTex in _actualAnimTextures)
            {
                if (actualTex.ShowsPart && actualTex.Origin == part.Origin && FindIn(actualTex) is { } existing)
                    return existing;
            }

            var reference = new ParentAnimatedTexture(part.Origin) { ShowsPart = true };
            var frames = part.CutFrames(isForTriangle);

            for (int index = 0; index < frames.Count; index++)
                AddFrame(frames[index], index, reference.CompiledAnimation, isForTriangle);

            GenerateAnimTexture(reference, request);

            return FindIn(_actualAnimTextures[^1]) ?? throw new InvalidOperationException("The part of an animation frame is not in the animation made from it.");

            Result? FindIn(ParentAnimatedTexture animation)
                => GetTexInfo(request, animation.CompiledAnimation, lookupMargin: AnimatedTexturePart.LookupMargin);
        }

        // Gets the texture info of an area that belongs to no animation, a new one when no face showed the area before.

        private Result AddOrdinaryTexture(TextureRequest request)
        {
            if (GetTexInfo(request, _parentTextures) is { } existing)
                return existing;

            // The first corner of a new area is its top left one, so that faces which show it turned share it.
            AddArea(request.Area.GetCanonicalTexture(request.IsForTriangle), _parentTextures, request.Destination, request.IsForTriangle, false).TexInfoIndex = TexInfoCount++;

            return GetTexInfo(request, _parentTextures) ?? throw new InvalidOperationException("The texture area is not among the areas to which it was added.");
        }

        // Adds a frame to an animation. It is not compared with the others, because an animation can show the same area more than once.

        private void AddFrame(TextureArea frame, int frameNumber, List<ParentTextureArea> animation, bool isForTriangle)
            => AddArea(frame, animation, TextureDestination.RoomOrAggressive, isForTriangle, true).FrameNumber = frameNumber;

        // Scan and set alpha-test blending mode for opaque textures.
        // To speed up the process, all children whose parent region contains alpha, is also marked as
        // alpha.

        private void SortOutAlpha(TRVersion.Game version, List<ParentTextureArea> parentList)
        {
            bool hasAlphaBlending = EngineSpec.OfOrUnknown(version).Textures.HasAlphaBlending;

            Parallel.For(0, parentList.Count, i => TextureAlpha.Resolve(parentList[i].Texture, parentList[i].Area, parentList[i].Children, hasAlphaBlending));
        }

        // Generates list of dummy lookup animated textures.

        private void GenerateAnimLookups(List<AnimatedTextureSet> sets)
        {
            // Create all possible versions of each animation, including mirrored and rotated ones. Later on, when parsing
            // actual TextureAreas from faces, we will compare them with this "lookup table" and will be able to quickly
            // return desired variation ID without complicated in-place calculations.

            foreach (var set in sets)
                foreach (var variation in AnimatedTextureVariations.Of(set))
                {
                    var refAnim = new ParentAnimatedTexture(set);

                    // Make frames, including repeat versions
                    for (int index = 0; index < variation.Frames.Count; index++)
                    {
                        // The frames that scroll start at the top, as the faces that show them. The others keep their corners, since an animator can turn them.
                        var frame = variation.Frames[index];
                        AddFrame(set.IsUvRotate ? frame.GetCanonicalTexture(variation.IsForTriangle) : frame, index, refAnim.CompiledAnimation, variation.IsForTriangle);
                    }

                    _referenceAnimTextures.Add(refAnim);
                }
        }

        // Generates real animated texture sequence from reference lookup.

        private void GenerateAnimTexture(ParentAnimatedTexture reference, TextureRequest request)
        {
            var refCopy = reference.Clone();
            foreach (var parent in refCopy.CompiledAnimation)
            {
                parent.Destination = request.Destination;

                foreach (var child in parent.Children)
                    child.BlendMode = request.Area.BlendMode;
            }

            // Sort and assign TexInfo indices for frames by the order they were created in reference animation
            var orderedFrameList = refCopy.CompiledAnimation.SelectMany(x => x.Children).OrderBy(c => c.FrameNumber);
            foreach (var frame in orderedFrameList)
                frame.TexInfoIndex = TexInfoCount++;

            _actualAnimTextures.Add(refCopy);
        }

        // Finds visually similar image areas across all parents and unifies them. This step drastically
        // reduces texture page usage if lots of objects with duplicated textures are used. This process is lossy.

        private void CleanUp(ref List<ParentTextureArea> textures)
        {
            var result = new Dictionary<(Hash, int Width, int Height), ParentTextureArea>();

            foreach (var tex in textures) // Do not parallelize this. For some reason it breaks everything.
            {
                // The pixels alone do not tell the shape: areas of one color with 64x16 and 32x32 pixels hold the same bytes.
                var picture = (Hash.FromByteArray(tex.Texture.Image.ToByteArray(tex.Area)), (int)tex.Area.Width, (int)tex.Area.Height);

                if (result.ContainsKey(picture))
                {
                    tex.Children.ForEach(child => tex.MoveChildWithoutRepositioning(child, result[picture]));
                    if (tex.TopmostAndUnpadded) result[picture].TopmostAndUnpadded = true;
                }
                else
                    result.TryAdd(picture, tex);
            }

            textures = result.Select(entry => entry.Value).ToList();
        }

        // Maps parent texture areas on the proposed texture map.
        // This step only prepares for actual image data layout, actual layout is done in BuildTextureMap.

        private int PlaceTexturesInMap(ref List<ParentTextureArea> textures, bool forceMinimumPadding = false)
        {
            if (textures.Count == 0)
                return 0;

            var packer = new PagePacker(new VectorInt2(256, 256));
            int padding = (_padding == 0 && forceMinimumPadding) ? _minimumPadding : _padding;

            foreach (var texture in textures)
            {
                // Get the size of the quad surrounding texture area, typically should be the texture area itself
                var size = new VectorInt2((int)texture.Area.Width, (int)texture.Area.Height);

                // Calculate adaptive padding at all sides. Waterfalls keep their top unpadded, which tomb4 UVRotate needs,
                // and a top without padding stays so when the tile is too small.
                var texturePadding = PagePadding.Fit(size, padding, MaxTileSize, texture.TopmostAndUnpadded || padding == 0);

                (texture.Page, texture.PositionInPage) = packer.Add(texturePadding.Around(size));
                texture.Padding = texturePadding;
            }

            return packer.PageCount;
        }

        // Actually builds image of the texture map for the given list of parents.

        private ImageC BuildTextureMap(ref List<ParentTextureArea> textures, int numPages, bool bump, bool forceMinimumPadding = false)
        {
            var customBumpmaps = new Dictionary<string, ImageC>();
            var image = ImageC.CreateNew(256, numPages * 256 * (bump ? 2 : 1));

            var actualPadding = (_padding == 0 && forceMinimumPadding) ? _minimumPadding : _padding;

            for (int i = 0; i < textures.Count; i++)
            {
                var p = textures[i];
                var x = (int)p.Area.Start.X;
                var y = (int)p.Area.Start.Y;
                var width = (int)p.Area.Width;
                var height = (int)p.Area.Height;

                var destX = p.PositionInPage.X + p.Padding.Left;
                var destY = p.Page * 256 + p.PositionInPage.Y + p.Padding.Top;

                if (p.SqueezeAndDuplicate)
                {
                    // If squeeze-and-duplicate approach is needed (UVRotate), use system drawing routines
                    // to do high-quality bicubic resampling.

                    // Copy original region to new image
                    var originalImage = ImageC.CreateNew(width, height);
                    originalImage.CopyFrom(0, 0, p.Texture.Image, x, y, width, height);

                    // Make squeezed bitmap and put original one into it using bicubic resampling
                    var destBitmap = new Bitmap(width, height / 2);
                    using (var graphics = System.Drawing.Graphics.FromImage(destBitmap))
                    {
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        destBitmap.MakeTransparent();

                        using (var ia = new ImageAttributes())
                        {
                            ia.SetWrapMode(WrapMode.TileFlipXY);
                            var rect = new Rectangle(0, 0, destBitmap.Width, destBitmap.Height);
                            
                            using (var bmp = originalImage.ToBitmap())
                                graphics.DrawImage(bmp, rect, 0, 0, originalImage.Width, originalImage.Height, GraphicsUnit.Pixel, ia);
                        }
                    }

                    // Twice copy squeezed image to original image
                    var squeezedImage = ImageC.FromSystemDrawingImage(destBitmap);
                    originalImage.CopyFrom(0, 0, squeezedImage, 0, 0, width, height / 2);
                    originalImage.CopyFrom(0, height / 2, squeezedImage, 0, 0, width, height / 2);

                    // Copy squeezed-and-duplicated image to texture map and add padding
                    image.CopyFrom(destX, destY, originalImage, 0, 0, width, height);
                    AddPadding(p, originalImage, image, 0, actualPadding, 0, 0);
                }
                else
                {
                    image.CopyFrom(destX, destY, p.Texture.Image, x, y, width, height);
                    AddPadding(p, p.Texture.Image, image, 0, actualPadding);
                }

                // Do the bump map if needed

                if (p.Texture is LevelTexture)
                {
                    var tex = (p.Texture as LevelTexture);
                    var bumpX = destX;
                    var bumpY = destY + (numPages * 256);

                    // Try to copy custom bumpmaps
                    if (!string.IsNullOrEmpty(tex.BumpPath))
                    {
                        if (!customBumpmaps.ContainsKey(tex.BumpPath))
                        {
                            var path = _level.Settings.MakeAbsolute(tex.BumpPath);

                            if (!File.Exists(path))
                            {
                                _progressReporter.ReportWarn("External bumpmap file " + path + " was not found!");
                                customBumpmaps.Add(tex.BumpPath, ImageC.Black);
                            }
                            else
                            {
                                ImageC potentialBumpImage = ImageC.FromFile(path);

                                // Only assign bumpmap image if size is equal to texture image size, otherwise use dummy

                                if (potentialBumpImage.Size == tex.Image.Size)
                                    customBumpmaps.Add(tex.BumpPath, potentialBumpImage);
                                else
                                {
                                    _progressReporter.ReportWarn("Texture file '" + tex + "' has external bumpmap assigned which has different size and was ignored.");
                                    customBumpmaps.Add(tex.BumpPath, ImageC.Black);
                                }
                            }
                        }

                        image.CopyFrom(bumpX, bumpY, customBumpmaps[tex.BumpPath], x, y, width, height);
                        AddPadding(p, image, image, numPages, actualPadding, bumpX, bumpY);
                    }
                    else
                    {
                        var level = tex.GetBumpMappingLevelFromTexCoord(p.Area.GetMid());

                        if (level != BumpMappingLevel.None)
                        {
                            var bumpImage = ImageC.CreateNew(width, height);
                            bumpImage.CopyFrom(0, 0, image, destX, destY, width, height);

                            int effectWeight = 0;
                            int effectSize = 0;

                            switch (level)
                            {
                                case BumpMappingLevel.Level1:
                                    effectWeight = -2;
                                    effectSize = 2;
                                    break;
                                case BumpMappingLevel.Level2:
                                    effectWeight = -2;
                                    effectSize = 3;
                                    break;
                                case BumpMappingLevel.Level3:
                                    effectWeight = -1;
                                    effectSize = 2;
                                    break;
                            }

                            bumpImage.Emboss(0, 0, bumpImage.Width, bumpImage.Height, effectWeight, effectSize);
                            image.CopyFrom(bumpX, bumpY, bumpImage, 0, 0, width, height);
                            AddPadding(p, image, image, numPages, actualPadding, bumpX, bumpY);
                        }
                    }
                }
            }

            return image;
        }

        // Expands edge pixels to create padding which prevents border bleeding problems.

        private static void AddPadding(ParentTextureArea texture, ImageC from, ImageC to, int pageOffset, int padding, int? customX = null, int? customY = null)
        {
            var block = new VectorInt2(texture.PositionInPage.X, (texture.Page + pageOffset) * 256 + texture.PositionInPage.Y);

            EdgePadding.Extend(from, customX ?? (int)texture.Area.Start.X, customY ?? (int)texture.Area.Start.Y, (int)texture.Area.Width, (int)texture.Area.Height,
                to, block, texture.Padding, padding);
        }

        // Groups all textures by their attributes, cleans them up and builds actual texture data.

        public void LayOutAllData(TRVersion.Game version)
        {
            if (_dataHasBeenLaidOut) return;
            _dataHasBeenLaidOut = true;

            // Before any other action, lay out animated textures
            PrepareAnimatedTextures();

            // Subdivide textures in 3 blocks: room, objects, bump
            var roomTextures = new List<ParentTextureArea>();
            var objectsTextures = new List<ParentTextureArea>();
            var bumpedTextures = new List<ParentTextureArea>();

            for (int i = 0; i < _parentTextures.Count; i++)
            {
                if (_parentTextures[i].Destination == TextureDestination.RoomOrAggressive)
                {
                    if (_parentTextures[i].BumpLevel(_level.Settings.GameVersion) != BumpMappingLevel.None)
                        bumpedTextures.Add(_parentTextures[i]);
                    else
                        roomTextures.Add(_parentTextures[i]);
                }
                else
                    objectsTextures.Add(_parentTextures[i]);
            }

            for (int n = 0; n < _actualAnimTextures.Count; n++)
            {
                var parentTextures = _actualAnimTextures[n].CompiledAnimation;
                for (int i = 0; i < parentTextures.Count; i++)
                {
                    if (parentTextures[i].Destination == TextureDestination.RoomOrAggressive)
                    {
                        if (parentTextures[i].BumpLevel(_level.Settings.GameVersion) != BumpMappingLevel.None)
                            bumpedTextures.Add(parentTextures[i]);
                        else
                            roomTextures.Add(parentTextures[i]);
                    }
                    else
                        objectsTextures.Add(parentTextures[i]);
                }
            }

            // Cleanup duplicated parent areas.
            if (!_level.Settings.FastMode)
            {
                CleanUp(ref roomTextures);
                CleanUp(ref objectsTextures);
                CleanUp(ref bumpedTextures);
            }

            // Sort textures by their TopmostAndUnpadded property (waterfalls first!)
            if (_level.Settings.AgressiveTexturePacking)
                roomTextures = roomTextures.OrderBy(item => !item.TopmostAndUnpadded).ThenByDescending(item => item.Area.Size.X * item.Area.Size.Y).ToList();
            else
                objectsTextures = objectsTextures.OrderBy(item => !item.TopmostAndUnpadded).ThenByDescending(item => item.Area.Size.X * item.Area.Size.Y).ToList();

            // Calculate new X, Y of each texture area
            NumRoomPages = PlaceTexturesInMap(ref roomTextures);
            NumObjectsPages = PlaceTexturesInMap(ref objectsTextures, true);
            NumBumpPages = PlaceTexturesInMap(ref bumpedTextures);

            // Place all the textures areas in the maps
            RoomPages = BuildTextureMap(ref roomTextures, NumRoomPages, false);
            ObjectsPages = BuildTextureMap(ref objectsTextures, NumObjectsPages, false, true);
            BumpPages = BuildTextureMap(ref bumpedTextures, NumBumpPages, true);

            // Finally compile all texinfos
            BuildTextureInfos(version);
        }

        // Compiles all final texture infos into final list to be written into level file.

        private void BuildTextureInfos(TRVersion.Game version)
        {
            float maxSize = (float)MaxTileSize - (1.0f / 255.0f);

            _objectTextures = new SortedDictionary<int, ObjectTexture>();

            SortOutAlpha(version, _parentTextures);
            foreach (var parent in _parentTextures)
                foreach (var child in parent.Children)
                    if (!_objectTextures.ContainsKey(child.TexInfoIndex))
                    {
                        var newObjectTexture = new ObjectTexture(parent, child, version, maxSize);
#if DEBUG
                        if (newObjectTexture.TexCoord[0] == newObjectTexture.TexCoord[1] ||
                            newObjectTexture.TexCoord[0] == newObjectTexture.TexCoord[2] ||
                            newObjectTexture.TexCoord[1] == newObjectTexture.TexCoord[2] ||
                            newObjectTexture.TexCoord[0].X < 0 || newObjectTexture.TexCoord[0].Y < 0 ||
                            newObjectTexture.TexCoord[1].X < 0 || newObjectTexture.TexCoord[1].Y < 0 ||
                            newObjectTexture.TexCoord[2].X < 0 || newObjectTexture.TexCoord[2].Y < 0 ||
                            (!child.IsForTriangle && newObjectTexture.TexCoord[0] == newObjectTexture.TexCoord[3]) ||
                            (!child.IsForTriangle && newObjectTexture.TexCoord[1] == newObjectTexture.TexCoord[3]) ||
                            (!child.IsForTriangle && newObjectTexture.TexCoord[2] == newObjectTexture.TexCoord[3]) ||
                            (!child.IsForTriangle && (newObjectTexture.TexCoord[3].X < 0 || newObjectTexture.TexCoord[3].Y < 0)))
                        {
                            _progressReporter.ReportWarn("Compiled TexInfo " + child.TexInfoIndex + " is broken, coordinates are invalid.");
                        }
#endif
                        _objectTextures.Add(child.TexInfoIndex, newObjectTexture);
                    }

            foreach (var animTexture in _actualAnimTextures)
            {
                SortOutAlpha(version, animTexture.CompiledAnimation);
                foreach (var parent in animTexture.CompiledAnimation)
                    foreach (var child in parent.Children)
                        if (!_objectTextures.ContainsKey(child.TexInfoIndex))
                            _objectTextures.Add(child.TexInfoIndex, new ObjectTexture(parent, child, version, maxSize));
            }
        }

        // Sorts animated textures and prepares index table to layout them later.
        // We need to build index table in advance of CleanUp() call, because after that step animated texture order
        // gets shuffled.

        private void PrepareAnimatedTextures()
        {
            // Put UVRotate sequences first, as the engine counts them, and the parts of frames last
            _actualAnimTextures = _actualAnimTextures.OrderBy(item => !item.Origin.IsUvRotate).ThenBy(item => item.ShowsPart).ToList();

            _animTextureSequences = ListSequences(_actualAnimTextures);

            if (ClassicFileFormat.Of(_level.Settings.GameVersion).IsTrng)
            {
                AddPlainScrollingTextures();
                _animTextureSequences = TrngScrollingTextures.Fit(TrngAnimationTables.Fit(_animTextureSequences, _progressReporter.ReportWarn), _progressReporter.ReportWarn);
            }
        }

        private static List<AnimatedSequence> ListSequences(IEnumerable<ParentAnimatedTexture> animations)
            => [.. animations.Select(animation => new AnimatedSequence(animation.Origin, [.. animation.CompiledAnimation.SelectMany(parent => parent.Children).OrderBy(child => child.TexInfoIndex)]))];

        // Gives a set that scrolls, but that the level only shows additive or mirrored, a sequence of one plain texture that no face shows

        private void AddPlainScrollingTextures()
        {
            var added = new List<ParentAnimatedTexture>();

            foreach (var set in _animTextureSequences.Where(sequence => sequence.Origin.IsUvRotate).GroupBy(sequence => sequence.Origin, ReferenceEqualityComparer.Instance))
            {
                if (TrngScrollingTextures.FindFrameForPlainSequence(set) is not { } frame)
                    continue;

                var parent = _actualAnimTextures.SelectMany(animation => animation.CompiledAnimation).First(area => area.Children.Contains(frame));
                var plainParent = new ParentTextureArea(parent.Area, parent.Texture, parent.Destination) { SqueezeAndDuplicate = parent.SqueezeAndDuplicate };

                plainParent.AddChild(TrngScrollingTextures.PlainAreaOf(frame, parent.Texture), false).TexInfoIndex = TexInfoCount++;
                added.Add(new ParentAnimatedTexture((AnimatedTextureSet)set.Key) { CompiledAnimation = [plainParent] });
            }

            _actualAnimTextures = [.. added, .. _actualAnimTextures];
            _animTextureSequences = ListSequences(_actualAnimTextures);
        }

        public void WriteAnimatedTextures(BinaryWriterEx writer)
        {
            int numAnimatedTextures = 1;
            foreach (var sequence in _animTextureSequences)
                numAnimatedTextures += sequence.Frames.Count + 1;
            writer.Write((uint)numAnimatedTextures);

            writer.Write((ushort)_animTextureSequences.Count);
            foreach (var sequence in _animTextureSequences)
            {
                writer.Write((ushort)(sequence.Frames.Count - 1));
                foreach (var frame in sequence.Frames)
                    writer.Write((ushort)frame.TexInfoIndex);
            }
        }

        public void WriteTextureInfos(BinaryWriterEx writer, Level level)
        {
            ClassicFileFormat format = ClassicFileFormat.Of(level.Settings.GameVersion);
            ushort highestBlendMode = level.Settings.Engine.Textures.HighestCompiledBlendMode is BlendMode highest ? (ushort)highest : ushort.MaxValue;

            writer.Write((int)_objectTextures.Count);
            for (int i = 0; i < _objectTextures.Count; i++)
            {
                var texture = _objectTextures.ElementAt(i).Value;

                // Tile and flags
                ushort tile = (ushort)texture.Tile;
                if (texture.IsForTriangle && format.HasDetailedTextureInfos) tile |= 0x8000;

                // Blend mode, up to the highest one that the engine has
                ushort attribute = Math.Min((ushort)texture.BlendMode, highestBlendMode);

                // Now write the texture
                writer.Write(attribute);
                writer.Write(tile);

                // New flags from >= TR4
                if (format.HasDetailedTextureInfos)
                {
                    // Built-in TR4-5 mapping correction is not used. Dummy mapping type is used
                    // together with compensation coordinate distortion.
                    ushort newFlags = texture.UVAdjustmentFlag;

                    if (texture.IsForRoom) newFlags |= 0x8000;

                    if      (texture.BumpLevel == BumpMappingLevel.Level1) newFlags |= (1 << 9);
                    else if (texture.BumpLevel == BumpMappingLevel.Level2) newFlags |= (2 << 9);
                    else if (texture.BumpLevel == BumpMappingLevel.Level3) newFlags |= (3 << 9);

                    writer.Write(newFlags);
                }

                for (int j = 0; j < 4; j++)
                {
                    if (texture.IsForTriangle && j == 3)
                    {
                        writer.Write((ushort)0);
                        writer.Write((ushort)0);
                    }
                    else
                    {
                        writer.Write((ushort)(texture.TexCoord[j].X));
                        writer.Write((ushort)(texture.TexCoord[j].Y));
                    }
                }

                if (format.HasDetailedTextureInfos)
                {
                    var rect = texture.GetRect();
                    writer.Write((int)0);
                    writer.Write((int)0);
                    writer.Write(rect.Width - 1);
                    writer.Write(rect.Height - 1);
                }

                if (format.HasWordAfterTextureInfos)
                    writer.Write((ushort)0);
            }
        }

        public void UpdateTiles(int numSpritesPages)
        {
            Parallel.For(0, _objectTextures.Count, i =>
            {
                var texture = _objectTextures.ElementAt(i).Value;
                if (texture.IsForRoom && texture.BumpLevel == BumpMappingLevel.None)
                {
                    // Tile is OK
                }
                else if (!texture.IsForRoom)
                {
                    texture.Tile += NumRoomPages;
                }
                else if (texture.IsForRoom && texture.BumpLevel != BumpMappingLevel.None)
                {
                    texture.Tile += NumRoomPages + NumObjectsPages + numSpritesPages;
                }
            });

            NumObjectsPages += numSpritesPages;
        }
    }
}
