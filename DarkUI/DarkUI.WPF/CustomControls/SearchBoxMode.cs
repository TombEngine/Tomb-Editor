namespace DarkUI.WPF.CustomControls;

/// <summary>When a <see cref="SearchBox"/> passes the typed text on to <see cref="SearchBox.SearchText"/>.</summary>
public enum SearchBoxMode
{
    /// <summary>The text goes on when the typing paused for <see cref="SearchBox.SearchDelay"/>.</summary>
    AsYouType,

    /// <summary>The text goes on when Enter is pressed; only an empty text goes on by itself.</summary>
    OnEnter
}
