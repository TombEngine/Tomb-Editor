using System;

namespace TombLib.Workbench.Settings;

/// <summary>
/// The declaration of one setting, without its value type: what the registry, the Options window and the store need to know (plan T43).
/// </summary>
/// <remarks>
/// A setting is declared once, as a <see cref="SettingDescriptor{T}"/>; the Options page, the control, the search text, the default and the
/// validation all come from the declaration. The id is the flat key in the JSON files (<c>editor.fontSize</c>, <c>classicScript.autocomplete</c>).
/// </remarks>
public abstract record SettingDescriptor
{
    private protected SettingDescriptor(string id, string category, LocalizedText title, LocalizedText description, SettingScopes scopes, SettingEditorHint? editor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(category);

        if (scopes == SettingScopes.None)
            throw new ArgumentException("A setting needs at least one scope.", nameof(scopes));

        Id = id;
        Category = category;
        Title = title;
        Description = description;
        Scopes = scopes;
        Editor = editor;
    }

    /// <summary>
    /// Gets the flat id, which is also the key in the JSON files.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the page of the Options window, as a path such as <c>Editor/Font</c>.
    /// </summary>
    public string Category { get; }

    /// <summary>
    /// Gets the title of the setting.
    /// </summary>
    public LocalizedText Title { get; }

    /// <summary>
    /// Gets the description, which the window shows under the control and searches.
    /// </summary>
    public LocalizedText Description { get; }

    /// <summary>
    /// Gets where a value can be stored.
    /// </summary>
    public SettingScopes Scopes { get; }

    /// <summary>
    /// Gets the hint for the control, or <see langword="null"/> to pick the control by the type of the value.
    /// </summary>
    public SettingEditorHint? Editor { get; }

    /// <summary>
    /// Gets the type of the value.
    /// </summary>
    public abstract Type ValueType { get; }

    /// <summary>
    /// Gets the default value as an object.
    /// </summary>
    public abstract object? DefaultValue { get; }

    /// <summary>
    /// Checks a value of the declared type.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The reason the value is not allowed, or <see langword="null"/> when it is.</returns>
    public abstract string? ValidateValue(object? value);
}

/// <summary>
/// The declaration of one setting of value type <typeparamref name="T"/> (plan T43).
/// </summary>
/// <typeparam name="T">The type of the value: a number, text, a Boolean, an enum or another type that JSON can carry.</typeparam>
public sealed record SettingDescriptor<T> : SettingDescriptor
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SettingDescriptor{T}"/> record.
    /// </summary>
    /// <param name="id">The flat id, such as <c>editor.fontSize</c>.</param>
    /// <param name="category">The page of the Options window, such as <c>Editor/Font</c>.</param>
    /// <param name="defaultValue">The value when no file has one.</param>
    /// <param name="title">The title.</param>
    /// <param name="description">The description.</param>
    /// <param name="scopes">Where a value can be stored.</param>
    /// <param name="editor">The hint for the control, or <see langword="null"/>.</param>
    /// <param name="validate">Returns the reason a value is not allowed, or <see langword="null"/> when it is; <see langword="null"/> allows every value of the type.</param>
    public SettingDescriptor(
        string id,
        string category,
        T defaultValue,
        LocalizedText title,
        LocalizedText description,
        SettingScopes scopes = SettingScopes.User,
        SettingEditorHint? editor = null,
        Func<T, string?>? validate = null)
        : base(id, category, title, description, scopes, editor)
    {
        Default = defaultValue;
        Validate = validate;

        if (validate?.Invoke(defaultValue) is { } reason)
            throw new ArgumentException($"The default of '{id}' is not allowed by its own validation: {reason}", nameof(defaultValue));
    }

    /// <summary>
    /// Gets the value when no file has one.
    /// </summary>
    public T Default { get; }

    /// <summary>
    /// Gets the validation, or <see langword="null"/> when every value of the type is allowed.
    /// </summary>
    public Func<T, string?>? Validate { get; }

    /// <inheritdoc/>
    public override Type ValueType => typeof(T);

    /// <inheritdoc/>
    public override object? DefaultValue => Default;

    /// <inheritdoc/>
    public override string? ValidateValue(object? value)
    {
        if (value is not T typed)
            return $"The value is not a {typeof(T).Name}.";

        return Validate?.Invoke(typed);
    }
}
