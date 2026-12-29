#nullable enable

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using TombEditor.Notifications;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor;

/// <summary>
/// The objects, sectors and rooms that the editor copies and pastes, on the clipboard of the system and in a drag.
/// </summary>
/// <remarks>
/// They travel as a byte array under the full name of their type. .NET has no binary serializer for other types any more: a copied object of a type of the editor would leave only the
/// error of the serializer on the clipboard, so that nothing could be pasted, not even in the window that copied it.
/// </remarks>
internal static class ClipboardHelper
{
    private const int ReadAttempts = 10;
    private static readonly TimeSpan ReadPause = TimeSpan.FromMilliseconds(25);

    /// <summary>
    /// Returns whether the clipboard holds data the editor can paste. A busy clipboard counts as "nothing to paste"
    /// instead of throwing (reading it can fail while another program is using it).
    /// </summary>
    public static bool CanPaste(bool roomMode, bool includeSectors)
    {
        try
        {
            if (roomMode)
                return Contains<RoomClipboardData>();

            return Contains<ObjectClipboardData>()
                || includeSectors && Contains<SectorsClipboardData>();
        }
        catch (ExternalException)
        {
            return false;
        }
    }

    /// <summary>Returns whether the clipboard holds sectors. A busy clipboard counts as one without, as for <see cref="CanPaste"/>.</summary>
    public static bool HoldsSectors()
    {
        try
        {
            return Contains<SectorsClipboardData>();
        }
        catch (ExternalException)
        {
            return false;
        }
    }

    /// <summary>Puts data on the clipboard, where it stays when the editor closes.</summary>
    /// <param name="data">The data.</param>
    public static void Copy<T>(T data) where T : class, IClipboardData<T>
        => Clipboard.SetDataObject(CreateDataObject(data), true);

    /// <summary>Copies text to the clipboard, or tells the user in a popup that another program holds it.</summary>
    /// <param name="notifications">Shows the popup.</param>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when the clipboard holds the text.</returns>
    public static bool TryCopyText(INotificationService notifications, string text)
        => TryCopyText(notifications, text, ClipboardText.TrySetText);

    internal static bool TryCopyText(INotificationService notifications, string text, Func<string, bool> copy)
    {
        if (copy(text))
            return true;

        notifications.Notify("Another program is using the clipboard, so nothing was copied. Try it again.", PopupType.Warning);

        return false;
    }

    /// <summary>Tells whether the clipboard holds data of a type.</summary>
    public static bool Contains<T>() where T : class, IClipboardData<T>
        => Clipboard.ContainsData(typeof(T).FullName);

    /// <summary>Gets the data of a type from the clipboard.</summary>
    /// <returns>The data, or <see langword="null"/> when the clipboard holds none that this editor can read.</returns>
    /// <remarks>While another program has the clipboard open, the system gives nothing and no error. The clipboard still says that it holds the data, so this tries again for a moment.</remarks>
    public static T? Get<T>() where T : class, IClipboardData<T>
        => Get<T>(Clipboard.GetDataObject);

    internal static T? Get<T>(Func<IDataObject?> readClipboard) where T : class, IClipboardData<T>
    {
        string format = typeof(T).FullName!;

        for (int attempt = 1; ; attempt++)
        {
            IDataObject? dataObject = readClipboard();

            if (dataObject?.GetData(format) is byte[] bytes)
                return FromBytes<T>(bytes);

            if (attempt == ReadAttempts || dataObject?.GetDataPresent(format) != true)
                return null;

            Thread.Sleep(ReadPause);
        }
    }

    /// <summary>Gets the data of a type from a data object, the one of the clipboard or of a drag.</summary>
    /// <param name="dataObject">The data object, or <see langword="null"/> for none.</param>
    /// <returns>The data, or <see langword="null"/> when the data object holds none that this editor can read.</returns>
    public static T? Get<T>(IDataObject? dataObject) where T : class, IClipboardData<T>
        => dataObject?.GetData(typeof(T).FullName) is byte[] bytes ? FromBytes<T>(bytes) : null;

    /// <summary>Makes the data object that carries data to the clipboard or in a drag.</summary>
    /// <param name="data">The data.</param>
    /// <returns>The data object.</returns>
    public static DataObject CreateDataObject<T>(T data) where T : class, IClipboardData<T>
        => new(typeof(T), ToBytes(data));

    /// <summary>Writes data to bytes.</summary>
    /// <param name="data">The data.</param>
    /// <returns>The bytes that <see cref="FromBytes{T}"/> reads.</returns>
    internal static byte[] ToBytes<T>(T data) where T : class, IClipboardData<T>
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
            data.Write(writer);

        return stream.ToArray();
    }

    /// <summary>Reads data from bytes.</summary>
    /// <param name="bytes">The bytes that <see cref="ToBytes{T}"/> wrote.</param>
    /// <returns>The data, or <see langword="null"/> when the bytes end too early, as those of another version of the editor can.</returns>
    internal static T? FromBytes<T>(byte[] bytes) where T : class, IClipboardData<T>
    {
        using var reader = new BinaryReader(new MemoryStream(bytes));

        try
        {
            return T.Read(reader);
        }
        catch (EndOfStreamException)
        {
            return null;
        }
    }

    /// <summary>Writes a byte array, after its length.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="bytes">The byte array.</param>
    internal static void WriteByteArray(BinaryWriter writer, byte[] bytes)
    {
        writer.Write(bytes.Length);
        writer.Write(bytes);
    }

    /// <summary>Reads the byte array that <see cref="WriteByteArray"/> wrote.</summary>
    /// <param name="reader">The reader.</param>
    /// <returns>The byte array.</returns>
    /// <exception cref="EndOfStreamException">The bytes end before the byte array does.</exception>
    internal static byte[] ReadByteArray(BinaryReader reader)
    {
        int length = reader.ReadInt32();
        byte[] bytes = reader.ReadBytes(length);

        return bytes.Length == length ? bytes : throw new EndOfStreamException();
    }
}
