#nullable enable

using Microsoft.Extensions.DependencyInjection;
using TombEditor.Commands;

namespace TombEditor.Composition;

/// <summary>
/// Gives the entries of the interactive command table, which is built once for the program and has no container, the class that holds the body of a command, from the session of the level that the
/// command runs on.
/// </summary>
internal static class CommandServices
{
    /// <summary>Gets a service of the level session.</summary>
    /// <typeparam name="T">The service.</typeparam>
    /// <param name="args">The arguments of the command.</param>
    /// <returns>The service.</returns>
    public static T Get<T>(CommandArgs args) where T : class
        => args.Session.Services.GetRequiredService<T>();
}
