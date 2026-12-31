#nullable enable

using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D;

internal partial class Panel3D
{
    private bool TryGetSelectedFlybySequence(out int sequence)
    {
        ObjectInstance? selected = _selection.Value.Object;

        if (selected is FlybyCameraInstance flyby)
        {
            sequence = flyby.Sequence;
            return true;
        }

        if (selected is ObjectGroup group)
        {
            bool hasFlyby = false;
            int selectedSequence = 0;

            foreach (var item in group)
            {
                if (item is not FlybyCameraInstance selectedFlyby)
                    continue;

                if (!hasFlyby)
                {
                    selectedSequence = selectedFlyby.Sequence;
                    hasFlyby = true;
                    continue;
                }

                if (selectedFlyby.Sequence != selectedSequence)
                {
                    sequence = 0;
                    return false;
                }
            }

            if (hasFlyby)
            {
                sequence = selectedSequence;
                return true;
            }
        }

        sequence = 0;
        return false;
    }
}
