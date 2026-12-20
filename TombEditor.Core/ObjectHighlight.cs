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
    }
}
