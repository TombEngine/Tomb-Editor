using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.Settings;

/// <summary>
/// Typed access to the effective value of every setting, with change notifications (plan T43).
/// </summary>
/// <remarks>
/// <para>
/// The effective value of a setting is the project value when the project file has a valid one and the setting allows the project scope, else the
/// user value when the user file has a valid one, else the default of the descriptor. A value of the wrong type, or one that the validation of the
/// setting refuses, is ignored and logged; the next scope or the default takes over, and the file keeps the value so the user can fix it.
/// </para>
/// <para>
/// Change notifications can arrive on any thread (a reload runs on a pool thread); a handler that touches a view marshals itself.
/// </para>
/// </remarks>
public interface ISettings
{
    /// <summary>
    /// Raised once for each setting whose effective value changed, after a write or a reload.
    /// </summary>
    event EventHandler<SettingChangedEventArgs>? SettingChanged;

    /// <summary>
    /// Gets the effective value of a setting.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="descriptor">The declaration of the setting.</param>
    /// <returns>The project value, the user value or the default.</returns>
    T Get<T>(SettingDescriptor<T> descriptor);

    /// <summary>
    /// Gets a value indicating whether a project file takes part, so a setting can be written to <see cref="SettingScopes.Project"/>.
    /// </summary>
    bool HasProjectScope { get; }

    /// <summary>
    /// Gets the effective value of a setting without its type, for a window that edits every setting alike.
    /// </summary>
    /// <param name="descriptor">The declaration of the setting.</param>
    /// <returns>The project value, the user value or the default.</returns>
    object? GetValue(SettingDescriptor descriptor);

    /// <summary>
    /// Gets what the file of one scope holds for a setting, without the other scope and the default.
    /// </summary>
    /// <param name="descriptor">The declaration of the setting.</param>
    /// <param name="scope"><see cref="SettingScopes.User"/> or <see cref="SettingScopes.Project"/>.</param>
    /// <returns>The stored value, or <see langword="null"/> when the file has no usable value (<see cref="IsSet"/> tells a stored <see langword="null"/> apart).</returns>
    object? GetStoredValue(SettingDescriptor descriptor, SettingScopes scope);

    /// <summary>
    /// Writes a value of a setting without its type (the value is validated against the declaration, as <see cref="SetAsync{T}"/> does).
    /// </summary>
    /// <param name="descriptor">The declaration of the setting.</param>
    /// <param name="value">The new value, of the type of the setting.</param>
    /// <param name="scope"><see cref="SettingScopes.User"/> or <see cref="SettingScopes.Project"/>; the setting has to allow it.</param>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>How the write ended.</returns>
    Task<SettingsWriteResult> SetValueAsync(SettingDescriptor descriptor, object? value, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes several settings of one scope in one write: the file is written once, the values are validated first and either all of them are written or none, and the
    /// change events are raised once for the whole batch. A toggle of two settings that belong together (the spaces and the tabs of the whitespace) uses it, so the
    /// listeners do not see the half of the change.
    /// </summary>
    /// <param name="values">The settings and their new values (each validated as <see cref="SetValueAsync"/> validates).</param>
    /// <param name="scope"><see cref="SettingScopes.User"/> or <see cref="SettingScopes.Project"/>; every setting has to allow it.</param>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>How the write ended; nothing is in force unless it <see cref="SettingsWriteResult.Succeeded"/>.</returns>
    Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<SettingValue> values, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default);

    /// <summary>
    /// Determines whether a store holds a valid value of a setting.
    /// </summary>
    /// <param name="descriptor">The declaration of the setting.</param>
    /// <param name="scope"><see cref="SettingScopes.User"/> or <see cref="SettingScopes.Project"/>.</param>
    /// <returns><see langword="true"/> when the file of the scope has a usable value, even one that equals the default (the Options window marks a setting by its value, not by this).</returns>
    bool IsSet(SettingDescriptor descriptor, SettingScopes scope);

    /// <summary>
    /// Writes a value of a setting.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="descriptor">The declaration of the setting.</param>
    /// <param name="value">The new value.</param>
    /// <param name="scope"><see cref="SettingScopes.User"/> or <see cref="SettingScopes.Project"/>; the setting has to allow it.</param>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>How the write ended; nothing is in force unless it <see cref="SettingsWriteResult.Succeeded"/>.</returns>
    Task<SettingsWriteResult> SetAsync<T>(SettingDescriptor<T> descriptor, T value, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the value of a setting from the file of a scope, so the next scope or the default takes over.
    /// </summary>
    /// <param name="descriptor">The declaration of the setting.</param>
    /// <param name="scope"><see cref="SettingScopes.User"/> or <see cref="SettingScopes.Project"/>.</param>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>How the write ended.</returns>
    Task<SettingsWriteResult> ResetAsync(SettingDescriptor descriptor, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the values of several settings from the file of one scope in one write, so the next scope or the default takes over for each: the file is written once, and the
    /// change events are raised once for the whole batch. A setting that has no value in the file stays as it is.
    /// </summary>
    /// <param name="descriptors">The settings to reset; every one has to allow the scope.</param>
    /// <param name="scope"><see cref="SettingScopes.User"/> or <see cref="SettingScopes.Project"/>.</param>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>How the write ended; nothing is in force unless it <see cref="SettingsWriteResult.Succeeded"/>.</returns>
    Task<SettingsWriteResult> ResetValuesAsync(IReadOnlyList<SettingDescriptor> descriptors, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the files again, which picks up hand edits, and raises <see cref="SettingChanged"/> for each setting that changed.
    /// </summary>
    /// <param name="cancellationToken">A token that cancels the read.</param>
    /// <returns>A task that completes when the values are current and the events are raised.</returns>
    Task ReloadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Subscribes to the changes of one setting.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="descriptor">The declaration of the setting.</param>
    /// <param name="handler">Called with the new effective value, once per change.</param>
    /// <returns>A handle that ends the subscription.</returns>
    IDisposable Subscribe<T>(SettingDescriptor<T> descriptor, Action<T> handler);
}

/// <summary>
/// Describes a change of the effective value of a setting.
/// </summary>
public sealed class SettingChangedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SettingChangedEventArgs"/> class.
    /// </summary>
    /// <param name="id">The flat id of the setting.</param>
    public SettingChangedEventArgs(string id)
        => Id = id;

    /// <summary>
    /// Gets the flat id of the setting.
    /// </summary>
    public string Id { get; }
}
