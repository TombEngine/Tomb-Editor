#nullable enable

using System.Linq;
using TombLib;
using TombLib.Graphics;

namespace WadTool.Features.Dialogs.AnimEditor.UndoSteps;

/// <summary>Puts the bounding boxes of some key frames of an animation back. The step holds nothing else of it.</summary>
public sealed class BoundingBoxesUndoInstance : AnimationEditorUndoRedoInstance
{
    /// <summary>Initializes a new instance of the <see cref="BoundingBoxesUndoInstance"/> class with the boxes that the key frames have now.</summary>
    /// <param name="parent">The editor.</param>
    /// <param name="animation">The animation.</param>
    /// <param name="firstFrame">The first key frame.</param>
    /// <param name="lastFrame">The last key frame.</param>
    public BoundingBoxesUndoInstance(AnimationEditor parent, AnimationNode animation, int firstFrame, int lastFrame) : base(parent)
    {
        int index = animation.Index;
        BoundingBox[] boxes = [.. animation.DirectXAnimation.KeyFrames.Take(lastFrame + 1).Skip(firstFrame).Select(static keyFrame => keyFrame.BoundingBox)];

        Valid = () => Parent.Animations.Count == AnimCount && Parent.Animations[index].DirectXAnimation.KeyFrames.Count > lastFrame;
        RedoInstance = () => new BoundingBoxesUndoInstance(Parent, Parent.Animations[index], firstFrame, lastFrame);

        UndoAction = () =>
        {
            AnimationNode current = Parent.Animations[index];

            for (int i = 0; i < boxes.Length; i++)
                current.DirectXAnimation.KeyFrames[firstFrame + i].BoundingBox = boxes[i];

            // The tool windows still have the node from before the step.
            var restored = new AnimationNode(current.WadAnimation, current.DirectXAnimation, index);

            Parent.Animations[index] = restored;
            Parent.AnimationChanged(restored, true);
        };
    }
}
