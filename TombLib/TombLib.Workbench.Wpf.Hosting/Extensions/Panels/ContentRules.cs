using System;
using System.Windows;
using TombLib.Extensions.Hosting;

namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// The rules for what an extension says about its panels and windows.
/// </summary>
internal static class ContentRules
{
    /// <summary>
    /// Checks a name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <exception cref="ArgumentException">It has other characters than the names of commands have.</exception>
    public static void CheckName(string name)
    {
        if (!ExtensionManifestReader.IsValidName(name))
            throw new ArgumentException($"The name \"{name}\" may hold only letters, digits, \"-\" and \"_\".");
    }

    /// <summary>
    /// Checks a first size.
    /// </summary>
    /// <param name="size">The size.</param>
    /// <exception cref="ArgumentException">A side of it is no positive number.</exception>
    public static void CheckSize(Size size)
    {
        if (!double.IsFinite(size.Width) || !double.IsFinite(size.Height) || size.Width <= 0.0 || size.Height <= 0.0)
            throw new ArgumentException($"The size {size} is not a size of something that is shown.");
    }
}
