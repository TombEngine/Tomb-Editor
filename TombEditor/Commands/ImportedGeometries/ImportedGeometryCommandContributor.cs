#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.ImportedGeometries;

/// <summary>
/// The ImportedGeometries command group: the Query <c>importedGeometry.list</c> and the Actions <c>importedGeometry.load</c>, <c>importedGeometry.remove</c>, <c>importedGeometry.add</c> and
/// <c>importedGeometry.edit</c> (<see cref="IImportedGeometryServices"/>). The group claims no interactive command: the commands of the menu browse for a file and open the import window.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class ImportedGeometryCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    IImportedGeometryServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "imported-geometry";

    /// <inheritdoc />
    protected override string CategoryKey => "ImportedGeometry.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<ImportedGeometryListArguments, ImportedGeometryListResult>(ImportedGeometryCommandIds.List, "ImportedGeometry.List", services.List);
        yield return Core<LoadImportedGeometryArguments, LoadImportedGeometryResult>(ImportedGeometryCommandIds.Load, "ImportedGeometry.Load", services.Load);
        yield return Core<RemoveImportedGeometryArguments, RemoveImportedGeometryResult>(ImportedGeometryCommandIds.Remove, "ImportedGeometry.Remove", services.Remove);
        yield return Core<AddImportedGeometryArguments, ImportedGeometryResult>(ImportedGeometryCommandIds.Add, "ImportedGeometry.Add", services.Add);
        yield return Core<EditImportedGeometryArguments, ImportedGeometryResult>(ImportedGeometryCommandIds.Edit, "ImportedGeometry.Edit", services.Edit);
    }
}
