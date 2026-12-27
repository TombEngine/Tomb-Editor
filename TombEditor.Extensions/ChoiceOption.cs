using System.Collections.Generic;

namespace TombEditor.Extensions;

/// <summary>
/// An option that is one of several values.
/// </summary>
/// <param name="Name">The name of the option inside the extension.</param>
/// <param name="Title">The title that the user sees.</param>
/// <param name="Default">The value until the user changes it, which is the one of a choice.</param>
/// <param name="Choices">The choices, in their order.</param>
public sealed record ChoiceOption(string Name, string Title, string Default, IReadOnlyList<OptionChoice> Choices) : ExtensionOption<string>(Name, Title, Default);

/// <summary>
/// One choice of a <see cref="ChoiceOption"/>.
/// </summary>
/// <param name="Value">The value. Keep it, because it is stored.</param>
/// <param name="Title">The title that the user sees.</param>
public sealed record OptionChoice(string Value, string Title);
