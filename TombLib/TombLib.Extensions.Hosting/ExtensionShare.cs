using System;
using System.Collections.Generic;
using System.Reflection;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// What an extension that runs shares with those that use it.
/// </summary>
/// <param name="Library">The library with the shared types. The users get this one and no copy of it, or the types on both sides would differ.</param>
/// <param name="Services">The objects by the interfaces of the library under which they are shared.</param>
public sealed record ExtensionShare(Assembly Library, IReadOnlyDictionary<Type, object> Services);
