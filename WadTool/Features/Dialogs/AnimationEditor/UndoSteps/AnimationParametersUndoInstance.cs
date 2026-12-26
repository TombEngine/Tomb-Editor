#nullable enable

using TombLib.Graphics;
using TombLib.Wad;

namespace WadTool.Features.Dialogs.AnimEditor.UndoSteps;

/// <summary>Puts the name, the numbers, the blend curve and the root motion of an animation back. The step holds nothing else of it.</summary>
public sealed class AnimationParametersUndoInstance : AnimationEditorUndoRedoInstance
{
    /// <summary>Initializes a new instance of the <see cref="AnimationParametersUndoInstance"/> class with the values that an animation has now.</summary>
    /// <param name="parent">The editor.</param>
    /// <param name="animation">The animation.</param>
    public AnimationParametersUndoInstance(AnimationEditor parent, AnimationNode animation) : base(parent)
    {
        int index = animation.Index;
        WadAnimation parameters = animation.WadAnimation.CloneParameters();

        Valid = () => Parent.Animations.Count == AnimCount;
        RedoInstance = () => new AnimationParametersUndoInstance(Parent, Parent.Animations[index]);

        UndoAction = () =>
        {
            AnimationNode current = Parent.Animations[index];

            // The tool windows still have the node from before the step, so the values come in one of their own.
            var restored = new AnimationNode(parameters.CloneParameters(current.WadAnimation), current.DirectXAnimation, index);

            Parent.Animations[index] = restored;
            Parent.AnimationChanged(restored, true);
        };
    }
}
