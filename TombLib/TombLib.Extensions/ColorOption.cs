using System.Numerics;

namespace TombLib.Extensions;

/// <summary>
/// An option that is a color, which the user picks in the color picker of the program.
/// </summary>
/// <param name="Name">The name of the option inside the extension.</param>
/// <param name="Title">The title that the user sees.</param>
/// <param name="Default">The value until the user changes it: red, green and blue from 0 to 1. A color is kept in 256 steps for each of them.</param>
/// <example>
/// A color that counts only while the user does not take the usual one:
/// <code>
/// private static readonly SwitchOption s_isUsualColor = new("isUsualColor", "Use the usual color", Default: true);
/// private static readonly ColorOption s_color = new("color", "Color", new Vector3(1.0f, 0.5f, 0.0f)) { DisabledBy = s_isUsualColor };
///
/// Vector3? color = options.Get(s_isUsualColor) ? null : options.Get(s_color);
/// </code>
/// </example>
public sealed record ColorOption(string Name, string Title, Vector3 Default) : ExtensionOption<Vector3>(Name, Title, Default);
