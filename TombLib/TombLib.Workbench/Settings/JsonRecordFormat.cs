using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace TombLib.Workbench.Settings;

/// <summary>What a program knows about its settings file, for its <see cref="JsonRecordStore{T}"/>.</summary>
/// <typeparam name="T">The record of the settings.</typeparam>
public sealed record JsonRecordFormat<T> where T : class
{
    /// <summary>Gets the name of the program, for the warnings.</summary>
    public required string ProgramName { get; init; }

    /// <summary>Gets the maker of the default settings.</summary>
    public required Func<T> CreateDefaults { get; init; }

    /// <summary>Gets the step that every read and every change goes through: it replaces the values that make no sense.</summary>
    public required Func<T, T> Normalize { get; init; }

    /// <summary>
    /// Gets the steps that bring an older file up to the current shape. The version of the file is the number of steps; the first step takes a file that was written before it
    /// carried a version.
    /// </summary>
    public required IReadOnlyList<Action<JsonObject>> Upgrades { get; init; }

    /// <summary>Gets the names of the lists that a merge with another instance treats as sets: it keeps the entries that each instance added, and not only the list of the one that saved last.</summary>
    public IReadOnlyList<string> SetValuedProperties { get; init; } = [];

    /// <summary>
    /// Gets the step that moves a damaged file aside, so that the user keeps it. It throws an <see cref="System.IO.IOException"/> or an
    /// <see cref="UnauthorizedAccessException"/> when the file cannot be moved.
    /// </summary>
    public required Action<string> SetAside { get; init; }
}
