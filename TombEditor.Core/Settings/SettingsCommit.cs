using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Settings;

namespace TombEditor.Settings;

/// <summary>
/// What a commit of values into the settings did.
/// </summary>
/// <param name="Result">How the write ended; <see cref="SettingsWriteOutcome.Saved"/> when nothing had to be written.</param>
/// <param name="Written">How many settings were written or reset.</param>
/// <param name="Skipped">One sentence for each value that the validation of its setting refuses, which was not written.</param>
public sealed record SettingsCommitResult(SettingsWriteResult Result, int Written, IReadOnlyList<string> Skipped);

/// <summary>
/// Writes a set of values of a dialog into the settings: a value that differs from the stored one is written, a value that is back at its default is removed, so the
/// files hold only what the user changed.
/// </summary>
public static class SettingsCommit
{
    /// <summary>
    /// Writes the values.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="values">The values.</param>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>What was written.</returns>
    public static async Task<SettingsCommitResult> WriteAsync(ISettings settings, IReadOnlyList<SettingValue> values, CancellationToken cancellationToken = default)
    {
        List<SettingValue> changed = [];
        List<SettingDescriptor> reset = [];
        List<string> skipped = [];

        foreach ((SettingDescriptor descriptor, object? value) in values)
        {
            if (descriptor.ValidateValue(value) is { } reason)
            {
                skipped.Add(descriptor.Id + ": " + reason);
                continue;
            }

            bool isSet = settings.IsSet(descriptor, SettingScopes.User);

            if (SettingValueComparer.AreEqual(value, descriptor.DefaultValue))
            {
                if (isSet)
                    reset.Add(descriptor);

                continue;
            }

            if (!isSet || !SettingValueComparer.AreEqual(settings.GetStoredValue(descriptor, SettingScopes.User), value))
                changed.Add(new SettingValue(descriptor, value));
        }

        var result = new SettingsWriteResult(SettingsWriteOutcome.Saved);

        if (changed.Count > 0)
            result = await settings.SetValuesAsync(changed, SettingScopes.User, cancellationToken).ConfigureAwait(false);

        if (result.Succeeded && reset.Count > 0)
            result = await settings.ResetValuesAsync(reset, SettingScopes.User, cancellationToken).ConfigureAwait(false);

        return new SettingsCommitResult(result, changed.Count + reset.Count, skipped);
    }
}
