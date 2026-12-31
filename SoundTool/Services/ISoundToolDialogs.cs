#nullable enable

namespace SoundTool.Services;

/// <summary>Provides file selection and modal UI for the sound catalog editor.</summary>
public interface ISoundToolDialogs
{
    string? OpenFile(string title, string filter, string? initialPath = null);
    string[] OpenSamples(string? initialDirectory = null);
    string? SaveFile(string title, string filter, string? initialPath = null);
    string? SelectFolder(string title, string? initialPath = null);
    string? Prompt(string title, string label, string value = "");
    bool ShowOptions();
    void ShowAbout();

    /// <summary>Closes the main window, which asks about unsaved changes.</summary>
    /// <returns><see langword="false"/> when the user kept it open.</returns>
    bool Close();
}
