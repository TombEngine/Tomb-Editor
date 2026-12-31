#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData
{
    public enum AnimatedTextureAnimationType
    {
        Frames,
        PFrames,
        UVRotate,
        RiverRotate,
        HalfRotate,
        Video
    }

    public class AnimatedTextureFrame : ICloneable, IEquatable<AnimatedTextureFrame>
    {
        public Texture? Texture { get; set; }
        public Vector2 TexCoord0 { get; set; }
        public Vector2 TexCoord1 { get; set; }
        public Vector2 TexCoord2 { get; set; }
        public Vector2 TexCoord3 { get; set; }
        public RectangleInt2 Area
        {
            get
            {
                Vector2 min = Vector2.Min(Vector2.Min(TexCoord0, TexCoord1), Vector2.Min(TexCoord2, TexCoord3));
                Vector2 max = Vector2.Max(Vector2.Max(TexCoord0, TexCoord1), Vector2.Max(TexCoord2, TexCoord3));
                return new RectangleInt2((int)Math.Floor(min.X), (int)Math.Floor(min.Y), (int)Math.Ceiling(max.X), (int)Math.Ceiling(max.Y));
            }
        }
        private int _repeat = 1;
        public int Repeat
        {
            get { return _repeat; }
            set
            {
                if (value < 1)
                    _repeat = 1; // Clamp repeat to 1
                else
                    _repeat = value;
            }
        }

        public AnimatedTextureFrame Clone() => (AnimatedTextureFrame)MemberwiseClone();
        object ICloneable.Clone() => Clone();

        public bool Equals(AnimatedTextureFrame? other)
        {
            return other is not null &&
                Texture == other.Texture &&
                TexCoord0.Equals(other.TexCoord0) &&
                TexCoord1.Equals(other.TexCoord1) &&
                TexCoord2.Equals(other.TexCoord2) &&
                TexCoord3.Equals(other.TexCoord3);
        }
        public override bool Equals(object? other) => other is AnimatedTextureFrame frame && Equals(frame);
        public override int GetHashCode() => base.GetHashCode();
    }

    public class AnimatedTextureSet : ICloneable, IEquatable<AnimatedTextureSet>
    {
        public AnimatedTextureAnimationType AnimationType { get; set; } = AnimatedTextureAnimationType.Frames;
        public string? Name { get; set; } = null;
        public float Fps { get; set; } = 16.0f;  // float is for FPS (frames per second) values. 0 is not a valid default for this!
        public int UvRotate { get; set; } = 0;
        public float TenUvRotateDirection { get; set; } = 0.0f;
        public float TenUvRotateSpeed { get; set; } = 1.0f;

        public List<AnimatedTextureFrame> Frames { get; set; } = new List<AnimatedTextureFrame>();

        public bool IsUvRotate
        {
            get
            {
                return AnimationType == AnimatedTextureAnimationType.UVRotate ||
                       AnimationType == AnimatedTextureAnimationType.HalfRotate ||
                       AnimationType == AnimatedTextureAnimationType.RiverRotate;
            }
        }

        public AnimatedTextureSet Clone()
        {
            return new AnimatedTextureSet { Frames = Frames.ConvertAll(frame => frame.Clone()),
                                            AnimationType = AnimationType,
                                            Fps = Fps,
                                            UvRotate = UvRotate,
                                            Name = Name,
                                            TenUvRotateDirection = TenUvRotateDirection,
                                            TenUvRotateSpeed = TenUvRotateSpeed
                                          };
        }
        object ICloneable.Clone() => Clone();
        public bool AnimationIsTrivial => ((Frames.Count <= 1 || Fps == 0.0f) && AnimationType == AnimatedTextureAnimationType.Frames) || Frames.Count == 0;

        /// <summary>Tells whether two sets store the same data: the type, the name, the speeds and every frame with its texture, its coordinates and its repeat count.</summary>
        /// <remarks><see cref="Equals(AnimatedTextureSet)"/> compares the frames only, and a frame ignores its repeat count, so it cannot tell that a set was edited.</remarks>
        /// <param name="other">The other set.</param>
        /// <returns><see langword="true"/> when nothing that the wad or the level stores differs.</returns>
        public bool HasSameDataAs(AnimatedTextureSet other)
        {
            return AnimationType == other.AnimationType &&
                Name == other.Name &&
                Fps.Equals(other.Fps) &&
                UvRotate == other.UvRotate &&
                TenUvRotateDirection.Equals(other.TenUvRotateDirection) &&
                TenUvRotateSpeed.Equals(other.TenUvRotateSpeed) &&
                Frames.Count == other.Frames.Count &&
                Frames.Zip(other.Frames, (first, second) => first.Equals(second) && first.Repeat == second.Repeat).All(same => same);
        }

        /// <summary>Tells whether two lists hold the same sets in the same order, by <see cref="HasSameDataAs"/>.</summary>
        /// <param name="first">The first list.</param>
        /// <param name="second">The second list.</param>
        /// <returns><see langword="true"/> when nothing differs.</returns>
        public static bool AreSame(IReadOnlyList<AnimatedTextureSet> first, IReadOnlyList<AnimatedTextureSet> second)
        {
            return first.Count == second.Count && first.Zip(second, (left, right) => left.HasSameDataAs(right)).All(same => same);
        }

        public bool Equals(AnimatedTextureSet? other) => other is not null && Frames.SequenceEqual(other.Frames);
        public override bool Equals(object? other) => other is AnimatedTextureSet set && Equals(set);
        public override int GetHashCode() => base.GetHashCode();

        public override string ToString()
        {
            return (string.IsNullOrEmpty(Name) ? "Set (" + Frames.Count + " frames)" : Name);
        }
    }
}
