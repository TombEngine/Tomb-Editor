#nullable enable

namespace TombEditor.Commands.ImportedGeometries;

/// <summary>
/// The cores of the ImportedGeometries command group. Each edit is one undo step of the editor, opens no dialog and leaves the selection of the user alone.
/// </summary>
public interface IImportedGeometryServices
{
    /// <summary>Lists the models.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>A page of the models.</returns>
    ImportedGeometryListResult List(ImportedGeometryListArguments arguments);

    /// <summary>Loads a model file into the level.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The new model.</returns>
    LoadImportedGeometryResult Load(LoadImportedGeometryArguments arguments);

    /// <summary>Removes a model from the level.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The removed model and the list after the removal.</returns>
    RemoveImportedGeometryResult Remove(RemoveImportedGeometryArguments arguments);

    /// <summary>Places a model in a room.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The new object.</returns>
    ImportedGeometryResult Add(AddImportedGeometryArguments arguments);

    /// <summary>Changes an imported geometry object.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The object after the change.</returns>
    ImportedGeometryResult Edit(EditImportedGeometryArguments arguments);
}
