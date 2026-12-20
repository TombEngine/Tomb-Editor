#nullable enable

namespace TombEditor.Commands.ImportedGeometries;

/// <summary>
/// The ids of the cores of the ImportedGeometries command group: the imported geometry models of a level and the objects that place them in rooms. An object is moved with <c>objects.move</c>,
/// turned with <c>objects.rotate</c> and deleted with <c>objects.delete</c>.
/// </summary>
public static class ImportedGeometryCommandIds
{
    /// <summary>Lists the imported geometry models (<see cref="ImportedGeometryListArguments"/>, answering <see cref="ImportedGeometryListResult"/>).</summary>
    public const string List = "importedGeometry.list";

    /// <summary>Loads a model file into the level (<see cref="LoadImportedGeometryArguments"/>, answering <see cref="LoadImportedGeometryResult"/>).</summary>
    public const string Load = "importedGeometry.load";

    /// <summary>Removes a model from the level (<see cref="RemoveImportedGeometryArguments"/>, answering <see cref="RemoveImportedGeometryResult"/>).</summary>
    public const string Remove = "importedGeometry.remove";

    /// <summary>Places a model in a room (<see cref="AddImportedGeometryArguments"/>, answering <see cref="ImportedGeometryResult"/>).</summary>
    public const string Add = "importedGeometry.add";

    /// <summary>Changes an imported geometry object (<see cref="EditImportedGeometryArguments"/>, answering <see cref="ImportedGeometryResult"/>).</summary>
    public const string Edit = "importedGeometry.edit";
}
