using System;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Ends the run of a command that the program cannot run now, before it does anything.
/// </summary>
/// <param name="reason">Why.</param>
internal sealed class ProgramBusyException(string reason) : Exception(reason);
