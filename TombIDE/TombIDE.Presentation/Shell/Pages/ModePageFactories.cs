using Nickelony.Toolkit.Localization;


namespace TombIDE.Presentation.Shell.Pages;

/// <summary>
/// The base of a factory whose mode of the sidebar shows the placeholder page of <see cref="ModePageViewModel"/> when it has nothing else to show.
/// </summary>
public abstract class ModePageFactoryBase : ISessionPageFactory
{
	private readonly Localizer _text;

	/// <summary>
	/// Creates the factory.
	/// </summary>
	/// <param name="text">The texts.</param>
	protected ModePageFactoryBase(Localizer text)
		=> _text = text;

	/// <inheritdoc/>
	public abstract string Id { get; }

	/// <inheritdoc/>
	public abstract string TitleKey { get; }

	/// <inheritdoc/>
	public abstract string? IconKey { get; }

	/// <inheritdoc/>
	public virtual string? SidebarLabelKey => TitleKey;

	/// <inheritdoc/>
	public virtual bool IsAvailableFor(ProjectSessionViewModel session) => true;

	/// <inheritdoc/>
	public virtual ShellPageViewModel Create(ProjectSessionViewModel session)
		=> new ModePageViewModel(session, _text[TitleKey], IconKey ?? string.Empty, GetContext(session), _text["TombIDE.Shell.ModePage.EmptyTitle"], _text["TombIDE.Shell.ModePage.EmptyText"])
		{
			HasHeading = HasHeading
		};

	/// <summary>
	/// Gets a value indicating whether the page of the mode has the heading band. The Scripting Studio fills the area and has none, so its placeholder has none either.
	/// </summary>
	protected virtual bool HasHeading => true;

	/// <summary>
	/// Gets the muted text after the heading.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <returns>The text, or an empty string.</returns>
	protected virtual string GetContext(ProjectSessionViewModel session)
		=> string.Empty;

	/// <summary>
	/// Gets the localizer of the factory, for the contexts of the modes.
	/// </summary>
	protected Localizer Text => _text;
}

/// <summary>The Scripting Studio: the page of a project that has a studio is the studio itself, and the page of a project that has none is the placeholder.</summary>
public sealed class ScriptPageFactory(Localizer text) : ModePageFactoryBase(text)
{
	/// <inheritdoc/>
	public override string Id => ShellPageIds.Script;

	/// <inheritdoc/>
	public override string TitleKey => "TombIDE.Shell.Modes.Script.Title";

	/// <inheritdoc/>
	public override string? SidebarLabelKey => "TombIDE.Shell.Modes.Script.Label";

	/// <inheritdoc/>
	public override string? IconKey => "Misc/ide-script";

	/// <inheritdoc/>
	public override ShellPageViewModel Create(ProjectSessionViewModel session)
		=> session.Studio is null ? base.Create(session) : new ScriptPageViewModel(session, Text[TitleKey]);

	/// <inheritdoc/>
	protected override bool HasHeading => false;
}
