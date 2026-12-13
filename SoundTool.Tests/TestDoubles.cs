#nullable enable

using SoundTool.Services;
using SoundTool.Settings;
using System;
using System.Collections.Generic;
using TombLib.WPF.Services.Abstract;

namespace SoundTool.Tests;

/// <summary>The settings of the program held in memory, for a test that must not touch a file; it counts the changes that were written.</summary>
internal sealed class MemorySoundToolSettings(SoundToolSettings? initial = null) : ISoundToolSettingsStore
{
    public SoundToolSettings Current { get; private set; } = initial ?? new SoundToolSettings();

    public int Updates { get; private set; }

    public void Update(Func<SoundToolSettings, SoundToolSettings> change)
    {
        Current = change(Current);
        Updates++;
    }
}

/// <summary>The dialogs of the program with the answers a test sets, and a count of the requests.</summary>
internal sealed class TestDialogs : ISoundToolDialogs
{
    public Queue<string?> Prompts { get; } = new();
    public string? SavePath { get; set; }
    public string? OpenPath { get; set; }
    public string? FolderPath { get; set; }
    public int OpenRequests { get; private set; }
    public int SaveRequests { get; private set; }
    public int PromptRequests { get; private set; }

    public string? OpenFile(string title, string filter, string? initialPath = null)
    {
        OpenRequests++;
        return OpenPath;
    }

    public string[] OpenSamples(string? initialDirectory = null) => [];

    public string? SaveFile(string title, string filter, string? initialPath = null)
    {
        SaveRequests++;
        return SavePath;
    }

    public string? SelectFolder(string title, string? initialPath = null) => FolderPath;

    public string? Prompt(string title, string label, string value = "")
    {
        PromptRequests++;
        return Prompts.Dequeue();
    }

    public void ShowOptions() { }
    public void ShowAbout() { }
    public void Close() { }
}

/// <summary>The message boxes of the program with the answer a test sets, and the texts that were shown.</summary>
internal sealed class TestMessages : IMessageService
{
    public int Answer { get; set; }
    public List<string> Errors { get; } = [];
    public List<string> Information { get; } = [];
    public int Confirmations { get; private set; }

    public void ShowInformation(string message, string caption = "Information") => Information.Add(message);
    public void ShowError(string message, string caption = "Error") => Errors.Add(message);

    public bool ShowConfirmation(string message, string caption = "Are you sure?", bool? defaultValue = null, bool isRisky = false)
    {
        Confirmations++;
        return true;
    }

    public T ShowConfirmation<T>(string message, string caption, T yesValue, T noValue,
        T? cancelValue = null, T? defaultValue = null, bool isRisky = false) where T : struct
    {
        Confirmations++;
        return (T)(object)Answer;
    }
}
