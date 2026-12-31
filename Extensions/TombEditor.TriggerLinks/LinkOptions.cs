using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombEditor.TriggerLinks;

/// <summary>
/// The options of the user.
/// </summary>
internal sealed class LinkOptions
{
    private readonly IExtensionOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="LinkOptions"/> class.
    /// </summary>
    /// <param name="options">Keeps the values.</param>
    /// <param name="texts">The texts of the extension.</param>
    public LinkOptions(IExtensionOptions options, IExtensionTexts texts)
    {
        _options = options;

        var which = new OptionSection(texts["which"]) { IsFolded = false };
        var look = new OptionSection(texts["look"]) { IsFolded = false };

        AllModes = CreateSwitch("allModes", which);
        OnlyTriggers = CreateSwitch("onlyTriggers", which);
        OnlyRoom = CreateSwitch("onlyRoom", which);
        Arrow = CreateSwitch("arrow", look, isOn: true);
        SchemeColor = CreateSwitch("schemeColor", look, isOn: true);

        // The color of the triggers in the usual color scheme. The one of the scheme of the user takes its place as soon as the program is ready.
        Color = new ColorOption("color", texts["color"], new Vector3(200.0f, 0.0f, 200.0f) / 255.0f) { Description = texts["colorDescription"], Section = look, DisabledBy = SchemeColor };

        SwitchOption CreateSwitch(string name, OptionSection section, bool isOn = false)
            => new(name, texts[name], isOn) { Description = texts[name + "Description"], Section = section };
    }

    /// <summary>Gets the switch of the command, which is not among the options that the user sees.</summary>
    public SwitchOption Draw { get; } = new("draw", "draw", Default: true) { IsOnPage = false };

    /// <summary>Gets the option that shows the links in all modes, not only in the one for the geometry.</summary>
    public SwitchOption AllModes { get; }

    /// <summary>Gets the option that shows nothing for a selected object.</summary>
    public SwitchOption OnlyTriggers { get; }

    /// <summary>Gets the option that leaves out the links into other rooms and from them.</summary>
    public SwitchOption OnlyRoom { get; }

    /// <summary>Gets the option for the head of the arrow.</summary>
    public SwitchOption Arrow { get; }

    /// <summary>Gets the option that takes the color from the color scheme of the program.</summary>
    public SwitchOption SchemeColor { get; }

    /// <summary>Gets the color for the time when the color scheme does not count.</summary>
    public ColorOption Color { get; }

    /// <summary>Gets whether <see cref="Color"/> is one that the user has seen in use, so it stays as it is.</summary>
    public SwitchOption HasOwnColor { get; } = new("hasOwnColor", "hasOwnColor") { IsOnPage = false };

    /// <summary>Gets all options in the order of the page.</summary>
    public IReadOnlyList<ExtensionOption> All => [Draw, AllModes, OnlyTriggers, OnlyRoom, Arrow, SchemeColor, Color, HasOwnColor];

    /// <summary>Gets whether the links are drawn.</summary>
    public bool IsOn => _options.Get(Draw);

    /// <summary>
    /// Gets the options as they are now.
    /// </summary>
    /// <param name="triggerColor">The color of the triggers in the color scheme.</param>
    /// <returns>The values.</returns>
    public LinkSettings Read(Vector3 triggerColor) => new(_options.Get(SchemeColor) ? triggerColor : _options.Get(Color))
    {
        InAllModes = _options.Get(AllModes),
        OnlyFromTriggers = _options.Get(OnlyTriggers),
        OnlyInRoom = _options.Get(OnlyRoom),
        HasArrow = _options.Get(Arrow)
    };

    /// <summary>
    /// Lets the color of the user begin with the one of the color scheme: the option follows the scheme until its color is in use for the first time, and again after the user has reset the options.
    /// </summary>
    /// <param name="triggerColor">The color of the triggers in the color scheme.</param>
    /// <returns>A task that ends when the option has the color.</returns>
    public async Task FollowSchemeAsync(Vector3 triggerColor)
    {
        bool isInUse = !_options.Get(SchemeColor);

        // The defaults of the page do not reach an option that is not on it, but they take the color away.
        bool isReset = !isInUse && _options.Get(Color) == Color.Default;

        if (_options.Get(HasOwnColor) && !isReset)
            return;

        if (isInUse)
            await _options.SetAsync(HasOwnColor, true);
        else
            await _options.SetAsync([OptionValue.Create(HasOwnColor, false), OptionValue.Create(Color, triggerColor)]);
    }

    /// <summary>Turns the links on or off.</summary>
    /// <returns>A task that ends when it is done.</returns>
    public Task ToggleAsync()
        => _options.SetAsync(Draw, !IsOn);

    /// <summary>
    /// Calls a method when an option has changed.
    /// </summary>
    /// <param name="handler">The method.</param>
    public void Follow(Func<Task> handler)
        => _options.Changed += _ => handler();
}

/// <summary>
/// Which links are shown, and how.
/// </summary>
/// <param name="Color">The color.</param>
internal sealed record LinkSettings(Vector3 Color)
{
    /// <summary>Gets whether they are there in every mode of the 3D view.</summary>
    public bool InAllModes { get; init; }

    /// <summary>Gets whether a selected object has none, unless it is a volume with events.</summary>
    public bool OnlyFromTriggers { get; init; }

    /// <summary>Gets whether both ends have to be in the selected room.</summary>
    public bool OnlyInRoom { get; init; }

    /// <summary>Gets whether they are arrows.</summary>
    public bool HasArrow { get; init; } = true;
}
