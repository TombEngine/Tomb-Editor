#nullable enable

using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using TombLib.IO;
using TombLib.Utils;

namespace TombLib.AgentNotes;

/// <summary>
/// The notes for agents while a user edits them: the text of the box, what the file held when it was read last, and what happened to the file since.
/// </summary>
/// <remarks>
/// <para>
/// The text that something else wrote into the file is taken over at once while the box holds nothing of its own. Once the user changed the text, the document tells of the outside change
/// (<see cref="HasOutsideChange"/>) and does not write until the user chose one of the two texts, with <see cref="KeepText"/> or <see cref="LoadFile"/>.
/// </para>
/// <para>
/// The file is made only when there is something to write. The document belongs to one thread; it does not watch the file itself, so the view calls <see cref="Refresh"/> when the file changed.
/// </para>
/// </remarks>
public sealed class AgentNotesDocument : INotifyPropertyChanged
{
    private const string LevelFiles = "*.prj2";
    private const string BackupEnding = ".backup.prj2";

    private string? _ownerFile;
    private string _text = string.Empty;
    private string _savedText = string.Empty;
    private byte[]? _savedContent;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentNotesDocument"/> class with the text of the file.
    /// </summary>
    /// <param name="owner">What the notes are about.</param>
    /// <param name="ownerFile">The level file or the project file; empty for a level that was never saved.</param>
    public AgentNotesDocument(AgentNotesOwner owner, string? ownerFile)
    {
        Owner = owner;
        _ownerFile = ownerFile;

        Refresh();
    }

    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gets what the notes are about.</summary>
    public AgentNotesOwner Owner { get; }

    /// <summary>Gets the full path of the notes, or <see langword="null"/> for a level that was never saved and so has no folder.</summary>
    public string? FilePath { get; private set; }

    /// <summary>Gets a value indicating whether the text can be edited: the notes have a folder, and the file could be read.</summary>
    public bool CanEdit => FilePath is not null && Problem is null;

    /// <summary>Gets why the file could not be read, or <see langword="null"/>.</summary>
    public string? Problem { get; private set; }

    /// <summary>Gets a value indicating whether other levels use the same file: they are in the same folder.</summary>
    public bool IsSharedWithLevels { get; private set; }

    /// <summary>Gets a value indicating whether the notes of a level are the notes of a project too: the project file is in the same folder.</summary>
    public bool IsSharedWithProject { get; private set; }

    /// <summary>Gets a value indicating whether something else changed the file while the text had changes of the user.</summary>
    public bool HasOutsideChange { get; private set; }

    /// <summary>Gets a value indicating whether a save would write something.</summary>
    public bool HasChanges
        => FilePath is not null && _text != _savedText && !(_savedContent is null && string.IsNullOrWhiteSpace(_text));

    /// <summary>Gets or sets the text of the box.</summary>
    public string Text
    {
        get => _text;
        set
        {
            if (_text == value)
                return;

            _text = value;

            Raise();
            Raise(nameof(HasChanges));
        }
    }

    /// <summary>
    /// Reads the file again. Its text comes into the box, unless the user changed the text of the box: then the document tells of the outside change.
    /// </summary>
    public void Refresh()
    {
        FilePath = AgentNotesFile.PathBeside(_ownerFile);
        FindSharing();

        // The text stays while the folder is gone: the folder of a project that is renamed comes back under its new name.
        if (FilePath is null || !TryReadContent(out byte[]? content))
        {
            RaiseAll();
            return;
        }

        if (AreEqual(content, _savedContent))
            HasOutsideChange = false;
        else if (HasChanges && AgentNotesFile.Decode(content) != _text)
            HasOutsideChange = true;
        else
            TakeOver(content);

        RaiseAll();
    }

    /// <summary>Follows the level file or the project file to another place, and reads the notes there.</summary>
    /// <param name="ownerFile">The level file or the project file.</param>
    public void MoveTo(string? ownerFile)
    {
        if (_ownerFile == ownerFile)
            return;

        _ownerFile = ownerFile;

        Refresh();
    }

    /// <summary>Keeps the text of the user after an outside change: the next save replaces the file.</summary>
    public void KeepText()
    {
        if (TryReadContent(out byte[]? content))
        {
            _savedContent = content;
            _savedText = AgentNotesFile.Decode(content);
            HasOutsideChange = false;
        }

        RaiseAll();
    }

    /// <summary>Drops the text of the user and takes the one of the file.</summary>
    public void LoadFile()
    {
        if (TryReadContent(out byte[]? content))
            TakeOver(content);

        RaiseAll();
    }

    /// <summary>
    /// Writes the text into the file, when it changed. A file that something else changed since it was read is not replaced.
    /// </summary>
    /// <returns><see langword="true"/> when the file holds the text now or there was nothing to write; <see langword="false"/> when the user has to choose first (<see cref="HasOutsideChange"/>).</returns>
    /// <exception cref="IOException">The file cannot be read or written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file is read-only, or the rights are missing.</exception>
    public bool Save()
    {
        if (!HasChanges || FilePath is not { } path)
            return true;

        string text = _text;

        if (!AreEqual(AgentNotesFile.ReadContent(path), _savedContent))
        {
            Refresh();

            // The outside change can be the same text, or a text that was taken over.
            return !HasOutsideChange;
        }

        byte[] content = Encoding.UTF8.GetBytes(text);

        SafeFileWriter.Write(path, stream => stream.Write(content));

        _savedContent = content;
        _savedText = text;

        RaiseAll();

        return true;
    }

    private static bool AreEqual(byte[]? left, byte[]? right)
        => left is null || right is null ? left == right : left.AsSpan().SequenceEqual(right);

    private void TakeOver(byte[]? content)
    {
        _savedContent = content;
        _savedText = AgentNotesFile.Decode(content);
        _text = _savedText;
        HasOutsideChange = false;
    }

    private bool TryReadContent(out byte[]? content)
    {
        content = null;
        Problem = null;

        try
        {
            if (FilePath is not null)
                content = AgentNotesFile.ReadContent(FilePath);

            return true;
        }
        catch (Exception exception) when (AgentNotesFile.IsFileProblem(exception))
        {
            Problem = exception.Message;

            return false;
        }
    }

    private void FindSharing()
    {
        string? folder = Path.GetDirectoryName(FilePath);

        IsSharedWithLevels = AgentNotesFile.FirstFile(folder, LevelFiles, IsNoOtherLevel) is not null;
        IsSharedWithProject = Owner == AgentNotesOwner.Level && AgentNotesFile.FindProjectIn(folder) is not null;
    }

    // The backups that Tomb Editor writes beside a level are no levels of their own.
    private bool IsNoOtherLevel(string file)
        => file.EndsWith(BackupEnding, StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetFileName(file), Path.GetFileName(_ownerFile), StringComparison.OrdinalIgnoreCase);

    private void Raise([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    // An empty name stands for every property.
    private void RaiseAll()
        => Raise(string.Empty);
}
