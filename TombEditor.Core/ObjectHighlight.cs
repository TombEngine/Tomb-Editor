using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor
{
    public abstract class HighlightedObjects
    {
        public abstract bool Contains(ObjectInstance obj);

        internal virtual ObjectInstance? SingleSelection => null;

        public static HighlightedObjects Create(ObjectInstance? obj)
        {
            if (obj is ObjectGroup objectGroup)
                return new MultiHighlightedObjects(objectGroup);

            return new SingleHighlightedObject(obj);
        }

        /// <summary>Makes the highlight of everything that is selected.</summary>
        /// <param name="objects">The selected objects, as <see cref="Selection.ISelectionService.Objects"/> gives them.</param>
        /// <returns>The highlight.</returns>
        public static HighlightedObjects CreateCombined(IReadOnlyList<ObjectInstance> objects)
            => objects.Count > 1 ? new CombinedHighlightedObjects([.. objects.Select(Create)]) : Create(objects.FirstOrDefault());

        private class SingleHighlightedObject : HighlightedObjects
        {
            internal override ObjectInstance? SingleSelection { get; }

            public SingleHighlightedObject(ObjectInstance? selectedObject) => SingleSelection = selectedObject;

            public override bool Contains(ObjectInstance obj)
            {
                return obj == SingleSelection;
            }
        }

        private class MultiHighlightedObjects : HighlightedObjects
        {
            private readonly ObjectGroup _selectedGroup;

            public MultiHighlightedObjects(ObjectGroup selectedGroup)
            {
                _selectedGroup = selectedGroup;
            }

            public override bool Contains(ObjectInstance obj)
            {
                return obj is PositionBasedObjectInstance positionBased && _selectedGroup.Contains(positionBased);
            }
        }

        private class CombinedHighlightedObjects(HighlightedObjects[] parts) : HighlightedObjects
        {
            public override bool Contains(ObjectInstance obj) => parts.Any(part => part.Contains(obj));
        }
    }
}
