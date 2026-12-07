namespace DarkUI.WPF.Theming;

/// <summary>The kind of a problem that was found while reading or resolving a theme.</summary>
public enum ThemeIssueKind
{
    /// <summary>The text of the theme file is not valid JSON.</summary>
    InvalidJson,

    /// <summary>The <c>darkui</c> member is present but is not an object.</summary>
    InvalidSection,

    /// <summary>The <c>type</c> of the theme is not one of the known theme types.</summary>
    InvalidType,

    /// <summary>A name in the <c>darkui</c> object is not a token of the table.</summary>
    UnknownToken,

    /// <summary>A value in the <c>darkui</c> object is not a colour.</summary>
    InvalidColor,

    /// <summary>The rules of some tokens read each other in a cycle.</summary>
    RuleCycle,

    /// <summary>The <c>textRendering</c> value of the <c>darkui</c> object is not auto, grayscale, cleartype or aliased; the theme renders text as auto.</summary>
    InvalidTextRendering,

    /// <summary>The <c>base</c> value of the <c>darkui</c> object is not the id of a built-in theme; the keys that the file leaves out take VS Code's defaults.</summary>
    UnknownBase
}

/// <summary>A problem that was found while reading or resolving a theme. It never stops the theme from loading.</summary>
/// <param name="Kind">The kind of the problem.</param>
/// <param name="Subject">The name that the problem is about, such as a token name or a member name.</param>
/// <param name="Message">A description of the problem.</param>
public sealed record ThemeIssue(ThemeIssueKind Kind, string Subject, string Message);
