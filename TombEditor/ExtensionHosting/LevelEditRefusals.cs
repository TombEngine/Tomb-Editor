#nullable enable

using System;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.Wad.Catalog;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Says why an edit is refused.
/// </summary>
/// <param name="text">The texts of the program, or <see langword="null"/> for the ones of the current language.</param>
internal sealed class LevelEditRefusals(ILocalizationService? text = null)
{
    // Far beyond every level, and small enough for the heights to be added up and to be exact as the coordinates of a vertex.
    private const int MaxHeight = 1 << 20;

    private readonly ILocalizationService _text = text ?? new LocalizationService();

    /// <summary>Gets the words of a reason.</summary>
    /// <param name="reason">The key of the text.</param>
    /// <param name="arguments">What the text names.</param>
    /// <returns>The words.</returns>
    public string Describe(string reason, params object[] arguments)
        => _text.Format("~TombEditor.LevelEdits." + reason, arguments);

    /// <summary>Makes the refusal of a change.</summary>
    /// <param name="reason">The key of the text.</param>
    /// <param name="arguments">What the text names.</param>
    /// <returns>The exception to throw.</returns>
    public LevelEditRefusedException Create(string reason, params object[] arguments)
        => new(Describe(reason, arguments));

    /// <summary>Finds what keeps an extension from working with the files of the level at the moment.</summary>
    /// <param name="session">The open level, or <see langword="null"/>.</param>
    /// <param name="run">The run of the extension that asks, or <see langword="null"/>.</param>
    /// <param name="user">Tells what the user is in the middle of.</param>
    /// <returns>The kind and the words of the refusal, or <see langword="null"/> when nothing does.</returns>
    public (RefusalKind Kind, string Reason)? FindRefusal(LevelSession? session, ExtensionRun? run, IUserActivity user)
    {
        if (session is null)
            return (RefusalKind.NothingOpen, Describe("NoLevel"));

        if (run?.CanChange(session) == false)
            return (RefusalKind.NothingOpen, Describe("GroupOfOtherLevel"));

        if (run is { IsReadOnly: true })
            return (RefusalKind.NotPossible, Describe("BeforeBuild"));

        if (user.IsWindowOpen)
            return (RefusalKind.Busy, Describe("WindowOpen"));

        return user.IsDragging ? (RefusalKind.Busy, Describe("Dragging")) : null;
    }

    /// <summary>Refuses a value that its type does not have, such as one of a later version.</summary>
    /// <typeparam name="T">The type.</typeparam>
    /// <param name="value">The value, or <see langword="null"/> when none is given.</param>
    /// <exception cref="LevelEditRefusedException">There is no such value.</exception>
    public void CheckKnown<T>(T? value) where T : struct, Enum
    {
        // A value without a name, also one of flags with an unknown one among them, is written as a number.
        if (value is { } given && !char.IsLetter(given.ToString()[0]))
            throw Create("NoValue", typeof(T).Name, given);
    }

    /// <summary>Refuses heights that are too far away.</summary>
    /// <param name="heights">The heights.</param>
    /// <exception cref="LevelEditRefusedException">One is out of range.</exception>
    public void CheckHeights(CornerHeights heights)
    {
        if (heights.Highest > MaxHeight || heights.Lowest < -MaxHeight)
            throw Create("HeightRange", -MaxHeight, MaxHeight);
    }

    /// <summary>Refuses sectors that are not all in a room.</summary>
    /// <param name="sectors">The sectors.</param>
    /// <param name="room">The room, with the size that it has after the edit.</param>
    /// <returns>The sectors.</returns>
    /// <exception cref="LevelEditRefusedException">There are none, or one is outside.</exception>
    public RectangleInt2 CheckArea(SectorArea sectors, Room room)
    {
        // The size comes first, because the sum with a huge one would be past the last number.
        bool isInside = sectors.Width >= 1 && sectors.Length >= 1 && sectors.X >= 0 && sectors.Z >= 0 &&
            sectors.Width <= room.NumXSectors && sectors.Length <= room.NumZSectors &&
            sectors.X <= room.NumXSectors - sectors.Width && sectors.Z <= room.NumZSectors - sectors.Length;

        return isInside
            ? new RectangleInt2(sectors.X, sectors.Z, sectors.X + sectors.Width - 1, sectors.Z + sectors.Length - 1)
            : throw Create("SectorOutside", room.NumXSectors, room.NumZSectors);
    }

    /// <summary>Refuses a size that no room can have. An old room can be larger than the engine takes: it need not shrink, but it does not grow either.</summary>
    /// <param name="size">The size that the room gets.</param>
    /// <param name="present">The size that it has, or 0 for a new one.</param>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="allowOversized">Whether the room can be larger than the engine takes.</param>
    /// <exception cref="LevelEditRefusedException">The room is too small or too large.</exception>
    public void CheckRoomSize(VectorInt2 size, VectorInt2 present, LevelSettings settings, bool allowOversized)
    {
        const int smallest = RoomResize.MinDimensions;
        const int highest = RoomResize.MaxOversizedDimensions;
        int largest = Math.Min(RoomResize.MaxDimensions(settings.Engine.LimitOf(Limit.RoomDimensions), allowOversized), highest);

        if (size.X < smallest || size.Y < smallest || size.X > Math.Max(largest, present.X) || size.Y > Math.Max(largest, present.Y))
            throw largest < highest ? Create("RoomSizeOfEngine", smallest, largest, highest) : Create("RoomSize", smallest, largest);
    }
}
