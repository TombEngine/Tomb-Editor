using System.Collections.Generic;
using TombLib.Wad;

namespace TombLib.Graphics
{
    public class Animation
    {
        public List<KeyFrame> KeyFrames { get; set; } = new List<KeyFrame>();

        public static Animation FromWad2(List<WadBone> bones, WadAnimation wadAnim)
        {
            var animation = new Animation();

            foreach (var keyFrame in wadAnim.KeyFrames)
                animation.KeyFrames.Add(KeyFrame.FromWad(keyFrame, bones.Count));

            return animation;
        }

        public Animation Clone()
        {
            var animation = new Animation();
            foreach (var keyframe in KeyFrames)
                animation.KeyFrames.Add(keyframe.Clone());
            return animation;
        }
    }
}
