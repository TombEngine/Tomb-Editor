using System.Collections.Generic;

namespace TombIDE.Core.Engines;

/// <summary>
/// How the file of a picture of the game is found (plan step 8.2a). The locators are data of the engine; <c>TombIDE.Core.Game.ImageSlotStore</c> resolves one in a project.
/// </summary>
public abstract record ImageLocator;

/// <summary>
/// A picture that is a file of a fixed name in the engine folder.
/// </summary>
/// <param name="Path">The path, relative to the engine folder, with forward slashes (<c>Screens/loading.png</c>).</param>
public sealed record FixedFileLocator(string Path) : ImageLocator;

/// <summary>
/// A picture that is stored as a compressed raw image in a file of the engine (the logo of the classic engines).
/// </summary>
/// <param name="Path">The path of the file, relative to the engine folder.</param>
/// <param name="Width">The width of the picture in pixels.</param>
/// <param name="Height">The height of the picture in pixels.</param>
public sealed record PakImageLocator(string Path, int Width, int Height) : ImageLocator;

/// <summary>
/// A picture that a script of the project names. The name is read from the script and the picture is searched where the game searches it; a picture of another type is written under
/// a new name and the script is changed to name it.
/// </summary>
public abstract record ScriptReferenceLocator : ImageLocator;

/// <summary>
/// A layout of the files of a TRX game: where the game flow file is, where the pictures that the project owns are written, and the folders in which the game looks for a picture, in the
/// order in which it looks.
/// </summary>
/// <param name="GameflowFile">The game flow file, relative to the engine folder.</param>
/// <param name="WriteFolder">The folder that a new picture is written to, relative to the engine folder.</param>
/// <param name="SearchFolders">The folders in which the game looks for the picture that a name stands for, relative to the engine folder, in the order in which it looks.</param>
public sealed record GameflowLayout(string GameflowFile, string WriteFolder, IReadOnlyList<string> SearchFolders);

/// <summary>
/// A picture that a JSON game flow file names (TRX). The game flow is looked for in each layout in turn; the first layout whose game flow file exists is the layout of the project.
/// </summary>
/// <param name="JsonPath">
/// The path of the string in the JSON document: property names separated by dots; an array is entered by a filter in brackets that names properties and the values they must have, and
/// selects the first element that matches (<c>title.sequence[type=display_picture,legal=true].path</c>). A value is a string, <c>true</c>, <c>false</c> or a number.
/// </param>
/// <param name="Layouts">The layouts that the game accepts, the preferred one first.</param>
public sealed record GameflowJsonPathLocator(string JsonPath, IReadOnlyList<GameflowLayout> Layouts) : ScriptReferenceLocator;

/// <summary>
/// A picture that a call in a Lua script names (<c>Flow.SetIntroImagePath("Screens\\intro.jpg")</c>): the first string argument of the call.
/// </summary>
/// <param name="File">The script, relative to the script folder.</param>
/// <param name="Function">The function that is called, with its table (<c>Flow.SetIntroImagePath</c>).</param>
public sealed record LuaCallLocator(string File, string Function) : ScriptReferenceLocator;

/// <summary>
/// A picture that a property of a level in a Lua script names (<c>title.loadScreenFile = "Screens\\main.png"</c>).
/// </summary>
/// <param name="File">The script, relative to the script folder.</param>
/// <param name="Level">The name of the variable that holds the level; when the script has no such variable, the level that the first <c>Flow.AddLevel</c> call adds is meant.</param>
/// <param name="Property">The property.</param>
public sealed record LuaLevelPropertyLocator(string File, string Level, string Property) : ScriptReferenceLocator;
