using System;
using System.Collections.Generic;

namespace TombLib.Workbench.Settings;

/// <summary>
/// The declarations of every setting that the loaded parts of the application contribute (plan T43).
/// </summary>
/// <remarks>
/// Modules and languages register their descriptors when they start and dispose the handle when they stop, so the pages of a language appear
/// only while that language is bound in the workspace. The Options window is generated from this list.
/// </remarks>
public interface ISettingsRegistry
{
    /// <summary>
    /// Raised after descriptors were added or removed.
    /// </summary>
    event EventHandler? Changed;

    /// <summary>
    /// Gets the current descriptors, in the order they were registered.
    /// </summary>
    IReadOnlyList<SettingDescriptor> Descriptors { get; }

    /// <summary>
    /// Adds descriptors.
    /// </summary>
    /// <param name="descriptors">The descriptors; none may share an id with a registered one, or with each other.</param>
    /// <returns>A handle that removes exactly these descriptors.</returns>
    /// <exception cref="InvalidOperationException">An id is registered already; nothing is added.</exception>
    IDisposable Register(IEnumerable<SettingDescriptor> descriptors);

    /// <summary>
    /// Finds a descriptor by its id.
    /// </summary>
    /// <param name="id">The flat id.</param>
    /// <returns>The descriptor, or <see langword="null"/> when none has that id.</returns>
    SettingDescriptor? Find(string id);
}
