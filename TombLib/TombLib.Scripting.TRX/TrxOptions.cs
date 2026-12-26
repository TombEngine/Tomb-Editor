using System;

namespace TombLib.Scripting.TRX;

/// <summary>
/// The typed options of a TRX language binding.
/// </summary>
/// <param name="EngineVersion">
/// The version of the TRX engine whose syntax the documents follow, which decides the removed-keyword diagnostics (from 4.8 on),
/// or <see langword="null"/> when it is not known; the binding then has no diagnostics.
/// </param>
public sealed record TrxOptions(Version? EngineVersion = null);
