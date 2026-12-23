using System;
using System.Collections.Generic;
using TombLib.Wad;

namespace TombLib.Graphics
{
    public class AnimationNode
    {
        public int Index { get; set; }
        public WadAnimation WadAnimation { get; set; }
        public Animation DirectXAnimation { get; set; }

        public AnimationNode(WadAnimation wadAnim, Animation dxAnim, int index)
        {
            Index = index;
            WadAnimation = wadAnim;
            DirectXAnimation = dxAnim;
        }

        /// <summary>Writes the key frames of the renderer to the wad animation, which keeps the ones that it was made with until then.</summary>
        /// <returns>The key frame of the renderer for each key frame of the wad animation.</returns>
        public Dictionary<WadKeyFrame, KeyFrame> StoreKeyFrames()
        {
            var sources = new Dictionary<WadKeyFrame, KeyFrame>(ReferenceEqualityComparer.Instance);

            WadAnimation.KeyFrames.Clear();

            foreach (var keyFrame in DirectXAnimation.KeyFrames)
            {
                var stored = keyFrame.ToWad();

                sources.Add(stored, keyFrame);
                WadAnimation.KeyFrames.Add(stored);
            }

            return sources;
        }

        /// <summary>Runs an edit of the key frames of a wad animation on the current key frames, and gives the result to the renderer.</summary>
        /// <param name="edit">The edit. A key frame that it leaves in the list keeps its key frame of the renderer; the edit replaces a key frame to change it.</param>
        public void EditKeyFrames(Action<WadAnimation> edit)
        {
            var sources = StoreKeyFrames();

            edit(WadAnimation);

            DirectXAnimation.KeyFrames = WadAnimation.KeyFrames.ConvertAll(keyFrame =>
                sources.Remove(keyFrame, out var source) ? source : KeyFrame.FromWad(keyFrame, keyFrame.Angles.Count));
        }

        public AnimationNode Clone(int index = -1)
        {
            return new AnimationNode(WadAnimation.Clone(), DirectXAnimation.Clone(), index == -1 ? Index : index);
        }
    }
}
