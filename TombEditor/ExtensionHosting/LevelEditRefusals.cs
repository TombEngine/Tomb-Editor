#nullable enable

using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Says why an edit is refused.
/// </summary>
/// <param name="text">The texts of the program, or <see langword="null"/> for the ones of the current language.</param>
internal sealed class LevelEditRefusals(ILocalizationService? text = null)
{
    private readonly ILocalizationService _text = text ?? new LocalizationService();

    /// <summary>Gets the words of a reason.</summary>
    /// <param name="reason">The key of the text.</param>
    /// <param name="arguments">What the text names.</param>
    /// <returns>The words.</returns>
    public string Describe(string reason, params object[] arguments)
        => _text.Format("~TombEditor.LevelEdits." + reason, arguments);

    /// <summary>Makes the refusal of a change.</summary>
    /// <param name="reason">The key of the text.</param>
    /// <param name="arguments">What the text names.</param>
    /// <returns>The exception to throw.</returns>
    public LevelEditRefusedException Create(string reason, params object[] arguments)
        => new(Describe(reason, arguments));
}
