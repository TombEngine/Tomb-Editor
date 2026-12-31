#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.LuaProperties;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombLib.Wad
{
    public struct WadMoveableId : IWadObjectId, IEquatable<WadMoveableId>, IComparable<WadMoveableId>
    {
        public uint TypeId;

        public WadMoveableId(uint objTypeId)
        {
            TypeId = objTypeId;
        }

        public int CompareTo(WadMoveableId other) => TypeId.CompareTo(other.TypeId);
        public int CompareTo(object? other) => other is null ? 1 : CompareTo((WadMoveableId)other);
        public static bool operator <(WadMoveableId first, WadMoveableId second) => first.TypeId < second.TypeId;
        public static bool operator <=(WadMoveableId first, WadMoveableId second) => first.TypeId <= second.TypeId;
        public static bool operator >(WadMoveableId first, WadMoveableId second) => first.TypeId > second.TypeId;
        public static bool operator >=(WadMoveableId first, WadMoveableId second) => first.TypeId >= second.TypeId;
        public static bool operator ==(WadMoveableId first, WadMoveableId second) => first.TypeId == second.TypeId;
        public static bool operator !=(WadMoveableId first, WadMoveableId second) => !(first == second);
        public bool Equals(WadMoveableId other) => this == other;
        public override bool Equals(object? other) => other is WadMoveableId id && this == id;
        public override int GetHashCode() => unchecked((int)TypeId);

        public string ToString(TRVersion.Game gameVersion)
        {
            return "(" + TypeId + ") " + TrCatalog.GetMoveableName(gameVersion, TypeId);
        }
        public override string ToString() => "Uncertain game version - " + ToString(TRVersion.Game.TR4);
        public string ShortName(TRVersion.Game gameVersion) => TrCatalog.GetMoveableName(gameVersion, TypeId);

        public static WadMoveableId Lara = new WadMoveableId(0);
    }

    public class WadMoveable : IWadObject
    {
        public WadMoveableId Id { get; private set; }
        public DataVersion Version { get; set; } = DataVersion.GetNext();
        public WadMesh? Skin { get; set; }
        public List<WadMesh> Meshes => Bones.Select(bone => bone.Mesh).ToList();
        public List<WadAnimation> Animations { get; } = new List<WadAnimation>();
        public List<WadBone> Bones { get; } = new List<WadBone>();
        public LuaPropertyContainer LuaProperties { get; set; } = new LuaPropertyContainer();

        /// <summary>Gets or sets what the moveable remembers of its resizes, or <see langword="null"/> when it has its original size.</summary>
        public WadScaleNote? ScaleNote { get; set; }

        public WadMoveable(WadMoveableId id)
        {
            Id = id;
        }

        public string ToString(TRVersion.Game gameVersion) => Id.ToString(gameVersion.Native());
        public override string ToString() => Id.ToString();
        IWadObjectId IWadObject.Id => Id;

        public WadMoveable Clone()
        {
            var mov = new WadMoveable(Id);
            mov.Skin = Skin?.Clone();
            mov.LuaProperties = LuaProperties.Clone();
            mov.ScaleNote = ScaleNote;

            foreach (var bone in Bones)
                mov.Bones.Add(bone.Clone());
            foreach (var animation in Animations)
                mov.Animations.Add(animation.Clone());
            return mov;
        }

        private sealed record SkinPreview(WadMoveable Skin, DataVersion SkinVersion, DataVersion SourceVersion, WadMoveable Model);

        private SkinPreview? _preview;

        /// <summary>Combines the original skeleton and first animation with matching replacement meshes for previews.</summary>
        public WadMoveable ReplaceDummyMeshes(WadMoveable skin)
        {
            if (skin.Bones.Count != Bones.Count || Bones.Count < 2)
                return this;

            if (_preview is { } preview && ReferenceEquals(preview.Skin, skin) &&
                preview.SkinVersion == skin.Version && preview.SourceVersion == Version)
                return preview.Model;

            // Preserve the first repeated mesh in bone order as the dummy, even if several groups repeat.
            var hashes = Bones.ConvertAll(bone => bone.Mesh.Hash);
            var dummy = hashes.GroupBy(hash => hash).FirstOrDefault(group => group.Count() > 1)?.Key ?? Hash.Zero;

            if (dummy == Hash.Zero)
            {
                _preview = null;
                return this;
            }

            var model = new WadMoveable(Id) { Skin = skin.Skin };

            for (int i = 0; i < Bones.Count; i++)
            {
                var source = Bones[i];
                var mesh = hashes[i] == dummy ? skin.Bones[i].Mesh : source.Mesh;
                model.Bones.Add(new WadBone
                {
                    Name = source.Name,
                    Translation = source.Translation,
                    OpCode = source.OpCode,
                    Mesh = mesh.Clone()
                });
            }

            model.Animations.Add(Animations.Count > 0 ? Animations[0].Clone() : new WadAnimation());
            _preview = new SkinPreview(skin, skin.Version, Version, model);
            return model;
        }
    }
}
