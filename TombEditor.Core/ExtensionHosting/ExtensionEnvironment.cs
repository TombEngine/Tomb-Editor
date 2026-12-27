using System;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// What the program tells the host of the extensions about itself.
/// </summary>
/// <param name="Folder">The full path of the folder that has one folder for each extension.</param>
/// <param name="DataFolder">The full path of the folder that has one folder for the files of each extension.</param>
/// <param name="GetLanguage">Gets the tag of the language of the editor, such as <c>en</c>, or <see langword="null"/> before a language is loaded.</param>
public sealed record ExtensionEnvironment(string Folder, string DataFolder, Func<string?> GetLanguage);
