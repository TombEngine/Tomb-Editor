using System.Collections.Generic;
using TombLib.Wad;

namespace TombEditor.Picks;

/// <summary>
/// Sent on the messenger of the program after the items chosen in the browsers changed (<see cref="IPickService.ChooseItems"/>).
/// </summary>
/// <param name="Previous">The items before the change; empty for none.</param>
/// <param name="Current">The items after the change; empty for none. A recipient that needs the latest value reads <see cref="IPickService.ChosenItems"/>.</param>
public sealed record ChosenItemsChangedMessage(IReadOnlyList<IWadObject> Previous, IReadOnlyList<IWadObject> Current);
