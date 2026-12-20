#nullable enable

using Nickelony.Toolkit.MessageBox;
using SoundTool.Services;
using SoundTool.Settings;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace SoundTool.Tests;

/// <summary>The settings of the program held in memory, for a test that must not touch a file; it counts the changes that were written.</summary>
internal sealed class MemorySoundToolSettings(SoundToolSettings? initial = null) : ISoundToolSettingsStore
{
    public SoundToolSettings Current { get; private set; } = initial ?? new SoundToolSettings();

    public int Updates { get; private set; }

    public event EventHandler? Changed;

    public void Update(Func<SoundToolSettings, SoundToolSettings> change)
    {
        Current = change(Current);
        Updates++;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool ReadEarlierAgentSwitch()
        => false;
}

/// <summary>
/// The dialogs of the program with the answers a test sets, and a count of the requests. A strict instance fails on every request, which is how a test
/// proves that a command of the kind Action or Query never opens a dialog.
/// </summary>
internal sealed class TestDialogs : ISoundToolDialogs
{
    public Queue<string?> Prompts { get; } = new();
    public string? SavePath { get; set; }
    public string? OpenPath { get; set; }
    public string? FolderPath { get; set; }
    public string[] SamplePaths { get; set; } = [];
    public bool Strict { get; set; }
    public int Calls { get; private set; }
    public int OpenRequests { get; private set; }
    public int SaveRequests { get; private set; }
    public int PromptRequests { get; private set; }

    public string? OpenFile(string title, string filter, string? initialPath = null)
    {
        Count();
        OpenRequests++;
        return OpenPath;
    }

    public string[] OpenSamples(string? initialDirectory = null)
    {
        Count();
        return SamplePaths;
    }

    public string? SaveFile(string title, string filter, string? initialPath = null)
    {
        Count();
        SaveRequests++;
        return SavePath;
    }

    public string? SelectFolder(string title, string? initialPath = null)
    {
        Count();
        return FolderPath;
    }

    public string? Prompt(string title, string label, string value = "")
    {
        Count();
        PromptRequests++;
        return Prompts.Dequeue();
    }

    public void ShowOptions() => Count();
    public void ShowAbout() => Count();
    public void Close() => Count();

    private void Count()
    {
        Calls++;

        if (Strict)
            throw new InvalidOperationException("A dialog was asked for.");
    }
}

/// <summary>
/// The message boxes of the program with the answer a test sets, and the texts that were shown, for both services that show them (the one of the program and the one of the
/// workbench, which the agent bridge uses). A strict instance fails on every call.
/// </summary>
internal sealed class TestMessages : IMessageService, IMessageBoxService
{
    public int Answer { get; set; }
    public bool Strict { get; set; }
    public int Calls { get; private set; }
    public List<string> Errors { get; } = [];
    public List<string> Information { get; } = [];
    public int Confirmations { get; private set; }

    /// <summary>Runs inside every error box, as the messages that arrive while a box is open do.</summary>
    public Action? OnError { get; set; }

    public void ShowInformation(string message, string caption = "Information")
    {
        Count();
        Information.Add(message);
    }

    public void ShowError(string message, string caption = "Error")
    {
        Count();
        Errors.Add(message);
        OnError?.Invoke();
    }

    public bool ShowConfirmation(string message, string caption = "Are you sure?", bool? defaultValue = null, bool isRisky = false)
    {
        Count();
        Confirmations++;
        return true;
    }

    public T ShowConfirmation<T>(string message, string caption, T yesValue, T noValue,
        T? cancelValue = null, T? defaultValue = null, bool isRisky = false) where T : struct
    {
        Count();
        Confirmations++;
        return (T)(object)Answer;
    }

    public Task<MessageBoxOutcome> ShowAsync(
        string message,
        string? caption = null,
        MessageBoxButtons buttons = MessageBoxButtons.OK,
        MessageBoxIcon icon = MessageBoxIcon.None,
        MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None,
        CancellationToken cancellationToken = default)
    {
        if (icon == MessageBoxIcon.Error)
            ShowError(message, caption ?? string.Empty);
        else
            ShowInformation(message, caption ?? string.Empty);

        return Task.FromResult(MessageBoxOutcome.OK);
    }

    public Task<TOutcome> ShowAsync<TOutcome>(string message, string? caption, MessageBoxIcon icon, IReadOnlyList<MessageBoxButton<TOutcome>> buttons, CancellationToken cancellationToken = default)
        where TOutcome : struct
        => throw new InvalidOperationException("A box with buttons of its own was asked for.");

    public Task<MessageBoxPromptResult> PromptAsync(
        string message,
        string? caption = null,
        MessageBoxPromptOptions? prompt = null,
        MessageBoxIcon icon = MessageBoxIcon.Question,
        CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("A prompt was asked for.");

    private void Count()
    {
        Calls++;

        if (Strict)
            throw new InvalidOperationException("A message box was asked for.");
    }
}

/// <summary>A clipboard in memory that a test can make fail or fill with a payload of its choice.</summary>
internal sealed class FakeSoundClipboard : ISoundClipboard
{
    public byte[]? Data { get; set; }
    public Exception? SetFailure { get; set; }
    public Exception? GetFailure { get; set; }

    public void SetSound(byte[] data)
    {
        if (SetFailure is not null)
            throw SetFailure;

        Data = data;
    }

    public byte[]? GetSound()
        => GetFailure is not null ? throw GetFailure : Data;
}

/// <summary>A player that counts the plays and can be made to fail.</summary>
internal sealed class FakeSoundPlayer : ISoundPlayer
{
    public Exception? PlayFailure { get; set; }
    public Exception? StopFailure { get; set; }
    public int Plays { get; private set; }
    public int Stops { get; private set; }

    public void Play(Level level, WadSoundInfo sound)
    {
        if (PlayFailure is not null)
            throw PlayFailure;

        Plays++;
    }

    public void Stop()
    {
        if (StopFailure is not null)
            throw StopFailure;

        Stops++;
    }
}

/// <summary>The question that asks the user before an agent runs a command, answered by a test.</summary>
internal sealed class FakeAgentPrompt : IAgentApprovalPrompt
{
    public AgentApprovalDecision Decision { get; set; } = AgentApprovalDecision.AllowForSession;

    public List<AgentApprovalRequest> Requests { get; } = [];

    public Task<AgentApprovalDecision> AskAsync(AgentApprovalRequest request, CancellationToken cancellationToken)
    {
        lock (Requests)
            Requests.Add(request);

        return Task.FromResult(Decision);
    }
}
