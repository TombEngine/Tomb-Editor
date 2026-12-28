using TombEditor.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// A tool that an extension has added. There is one instance for each tool, so two are the same tool when they are the same instance.
/// </summary>
/// <param name="extension">The name of the extension, which the user sees.</param>
/// <param name="tool">What the extension says about the tool.</param>
public sealed class ExtensionTool(string extension, LevelTool tool)
{
    /// <summary>Gets the name of the extension, which the user sees.</summary>
    public string Extension => extension;

    /// <summary>Gets what the extension says about the tool.</summary>
    public LevelTool Tool => tool;
}
