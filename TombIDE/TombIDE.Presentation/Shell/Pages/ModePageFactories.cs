using Nickelony.Toolkit.Localization;


namespace TombIDE.Presentation.Shell.Pages;

/// <summary>
/// The factory of a mode page: one class and one registration for each mode of the sidebar, in the order that the sidebar shows them. The first registered one makes the page that a new
/// session starts on.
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
	/// Gets a value indicating whether the page of the mode has the heading band. The Scripting Studio fills the area and has none (design V07), so its placeholder has none either.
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

/// <summary>The Level Manager, the mode that a new session starts on ("Level Manager", "4 levels").</summary>
public sealed class LevelManagerPageFactory(Localizer text) : ModePageFactoryBase(text)
{
	/// <inheritdoc/>
	public override string Id => ShellPageIds.Levels;

	/// <inheritdoc/>
	public override string TitleKey => "TombIDE.Shell.Modes.Levels.Title";

	/// <inheritdoc/>
	public override string? SidebarLabelKey => "TombIDE.Shell.Modes.Levels.Label";

	/// <inheritdoc/>
	public override string? IconKey => "ide-master-30";

	/// <inheritdoc/>
	protected override string GetContext(ProjectSessionViewModel session)
	{
		int count = session.Session.Project.Document.Levels.Count;

		return Text.Format(count == 1 ? "TombIDE.Shell.Modes.Levels.ContextOne" : "TombIDE.Shell.Modes.Levels.Context", count);
	}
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
	public override string? IconKey => "ide-script-30";

	/// <inheritdoc/>
	public override ShellPageViewModel Create(ProjectSessionViewModel session)
		=> session.Studio is null ? base.Create(session) : new ScriptPageViewModel(session, Text[TitleKey]);

	/// <inheritdoc/>
	protected override bool HasHeading => false;
}

/// <summary>The Plugin Manager, offered for the engines that have plugins.</summary>
public sealed class PluginManagerPageFactory(Localizer text) : ModePageFactoryBase(text)
{
	/// <inheritdoc/>
	public override string Id => ShellPageIds.Plugins;

	/// <inheritdoc/>
	public override string TitleKey => "TombIDE.Shell.Modes.Plugins.Title";

	/// <inheritdoc/>
	public override string? SidebarLabelKey => "TombIDE.Shell.Modes.Plugins.Label";

	/// <inheritdoc/>
	public override string? IconKey => "ide-plugin-30";

	/// <inheritdoc/>
	public override bool IsAvailableFor(ProjectSessionViewModel session)
		=> session.Features.SupportsPlugins;
}

/// <summary>The Utilities.</summary>
public sealed class UtilitiesPageFactory(Localizer text) : ModePageFactoryBase(text)
{
	/// <inheritdoc/>
	public override string Id => ShellPageIds.Utilities;

	/// <inheritdoc/>
	public override string TitleKey => "TombIDE.Shell.Modes.Utilities.Title";

	/// <inheritdoc/>
	public override string? SidebarLabelKey => "TombIDE.Shell.Modes.Utilities.Label";

	/// <inheritdoc/>
	public override string? IconKey => "ide-projectmanager";
}
