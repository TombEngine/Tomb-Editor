#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.Wad;

namespace TombLib.Graphics
{
    public class KeyFrame
    {
        public List<Vector3> Translations { get; set; } = new List<Vector3>();
        public List<Vector3> Rotations { get; set; } = new List<Vector3>();
        public List<Matrix4x4> TranslationsMatrices { get; set; } = new List<Matrix4x4>();
        public BoundingBox BoundingBox { get; set; }
        public List<Quaternion> Quaternions { get; set; } = new List<Quaternion>();

        public BoundingBox CalculateBoundingBox(AnimationPose model, AnimationPose skin, List<int>? meshesToUse = null)
        {
            Vector3 min = new Vector3(float.MaxValue);
            Vector3 max = new Vector3(float.MinValue);

            for (int i = 0; i < skin.Meshes.Count; i++)
            {
                if (meshesToUse != null && !meshesToUse.Contains(i))
                    continue;

                foreach (var position in skin.Meshes[i].Positions)
                {
                    var transformedPosition = MathC.HomogenousTransform(position, model.AnimationTransforms[i]);
                    min = Vector3.Min(transformedPosition, min);
                    max = Vector3.Max(transformedPosition, max);
                }
            }

            // Meshes without a vertex enclose nothing.
            if (min.X > max.X)
                return BoundingBox = new BoundingBox();

            BoundingBox = new BoundingBox(new Vector3((int)min.X, (int)max.Y, (int)min.Z),
                                          new Vector3((int)max.X, (int)min.Y, (int)max.Z));

            return BoundingBox;
        }

        /// <summary>Makes the key frame that the renderer plays from one of a wad animation.</summary>
        /// <param name="keyFrame">The key frame, with a rotation for every bone.</param>
        /// <param name="boneCount">The number of bones.</param>
        /// <returns>The key frame, with the angles in radians.</returns>
        public static KeyFrame FromWad(WadKeyFrame keyFrame, int boneCount)
        {
            var result = new KeyFrame { BoundingBox = keyFrame.BoundingBox };

            for (int i = 0; i < boneCount; i++)
            {
                var translation = i == 0 ? keyFrame.Offset : Vector3.Zero;
                var rotation = keyFrame.Angles[i].RotationVectorInRadians;

                result.Translations.Add(translation);
                result.TranslationsMatrices.Add(Matrix4x4.CreateTranslation(translation));
                result.Rotations.Add(rotation);
                result.Quaternions.Add(Quaternion.CreateFromYawPitchRoll(rotation.Y, rotation.X, rotation.Z));
            }

            return result;
        }

        /// <summary>Makes the key frame of a wad animation from this one, with the first translation as its offset.</summary>
        /// <returns>The key frame, with the angles in degrees.</returns>
        public WadKeyFrame ToWad()
        {
            var result = new WadKeyFrame { BoundingBox = BoundingBox, Offset = Translations[0] };

            foreach (var rotation in Rotations)
                result.Angles.Add(new WadKeyFrameRotation { Rotations = rotation * 180.0f / (float)Math.PI });

            return result;
        }

        public KeyFrame Clone()
        {
            var keyframe = new KeyFrame();
            foreach (var translation in Translations)
            {
                keyframe.Translations.Add(new Vector3(translation.X, translation.Y, translation.Z));
                keyframe.TranslationsMatrices.Add(Matrix4x4.CreateTranslation(translation));
            }
            foreach (var rotation in Rotations)
            {
                keyframe.Rotations.Add(new Vector3(rotation.X, rotation.Y, rotation.Z));
                keyframe.Quaternions.Add(Quaternion.CreateFromYawPitchRoll(rotation.Y, rotation.X, rotation.Z));
            }
            keyframe.BoundingBox = new BoundingBox(new Vector3(BoundingBox.Minimum.X, BoundingBox.Minimum.Y, BoundingBox.Minimum.Z),
                                                   new Vector3(BoundingBox.Maximum.X, BoundingBox.Maximum.Y, BoundingBox.Maximum.Z));
            return keyframe;
        }
    }
}
