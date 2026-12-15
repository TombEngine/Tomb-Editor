using System;

namespace TombLib.Workbench.Settings;

/// <summary>
/// The places where the value of a setting can be stored (plan T43).
/// </summary>
[Flags]
public enum SettingScopes
{
    /// <summary>
    /// No place; not a valid declaration.
    /// </summary>
    None = 0,

    /// <summary>
    /// The file of the user, under the configuration folder of the application.
    /// </summary>
    User = 1,

    /// <summary>
    /// The file of the project, <c>.tide\settings.json</c> (plan T46): shareable and hand-edited. A project value wins over the user value.
    /// </summary>
    Project = 2,

    /// <summary>
    /// Both places.
    /// </summary>
    UserAndProject = User | Project
}
