#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Utils;

namespace TombLib.LevelData
{
    public static class TRVersion
    {
        public enum Game : long
        {
            TR1 = 1,
            TR2 = 2,
            TR3 = 3,
            TR4 = 4,
            TR5 = 5,
            TR1X = 11,
            TR2X = 12,
            TR3X = 13,
            TRNG = 16,
            TRNGCE = 17,
            TombEngine = 18,
        }

        /// <summary>
        /// Returns the native (non-TRX, non-NG) variant of the game version, if applicable.
        /// </summary>
        public static Game Native(this Game ver) => ver switch
        {
            Game.TR1X => Game.TR1,
            Game.TR2X => Game.TR2,
            Game.TR3X => Game.TR3,
            Game.TRNG or Game.TRNGCE => Game.TR4,
            _ => ver
        };

        /// <summary>
        /// Returns <see langword="true"/> for TRNG and the engines built on it (TRNG Community Edition), which share its level format,
        /// its triggers and parameters, its plugins and its script.
        /// </summary>
        public static bool IsNG(this Game ver)
            => ver is Game.TRNG or Game.TRNGCE;

        /// <summary>
        /// Returns all game versions, including TRX variants and the NG engines.
        /// </summary>
        public static List<Game> AllVersions => Enum.GetValues<Game>().ToList();

        /// <summary>
        /// Returns only the original game versions, excluding TRX variants and the NG engines.
        /// </summary>
        public static List<Game> NativeVersions => new()
        {
            Game.TR1, Game.TR2, Game.TR3, Game.TR4, Game.TR5, Game.TombEngine
        };

        // Checks for features supported by the game version

        public static bool UsesMainSfx(this Game ver)
            => ver is Game.TR2 or Game.TR3;

        public static bool Supports16BitDithering(this Game ver)
            => ver.Native() is > Game.TR1 and < Game.TombEngine;

        public static bool SupportsFontAndSkySettings(this Game ver)
            => ver.Native() >= Game.TR4;

        public static bool SupportsReverberation(this Game ver)
            => ver >= Game.TR3;

        public static bool SupportsLensflare(this Game ver)
            => ver.Native() >= Game.TR4;

        public static bool SupportsClimbing(this Game ver)
            => ver != Game.TR1;

        public static bool SupportsMonkeySwing(this Game ver)
            => ver >= Game.TR3;

        public static bool SupportsLockedCameras(this Game ver)
            => ver >= Game.TR4;

        public static bool SupportsSplits(this Game ver)
            => ver >= Game.TR3;

        public static bool IsTRX(this Game ver)
            => ver == Game.TR1X || ver == Game.TR2X || ver == Game.TR3X;
    }

    // Only for TR5+
    public enum Tr5LaraType : byte
    {
        Normal = 0,
        Catsuit = 3,
        Divesuit = 4,
        Invisible = 6
    }

    // Only for TR5+
    public enum Tr5WeatherType : byte
    {
        Normal = 0,
        Rain = 1,
        Snow = 2
    }

    // Only for TRX
    public enum TrxTextureBitDepth : byte
    {
        Default,
        Bit8,
        Bit16,
        Bit32,
    }

    // Only for TEN
    public enum ShatterType : short
    {
        None = 0,
        Fragment = 1,
        Explode = 2
    }

    public static class TextureFootStep
    {
        public enum Type : byte
        {
            Mud = 0,
            Snow = 1,
            Sand = 2,
            Gravel = 3,
            Ice = 4,
            Water = 5,
            Stone = 6,
            Wood = 7,
            Metal = 8,
            Marble = 9,
            Grass = 10,
            Concrete = 11,
            OldWood = 12,
            OldMetal = 13,

            Custom1 = 14, // Can be used in TRNG with FLEP
            Custom2 = 15,

            Custom3 = 16, // TEN only!
            Custom4 = 17,
            Custom5 = 18,
            Custom6 = 19,
            Custom7 = 20,
            Custom8 = 21,

            Count
        }

        // Helper UI function which gets the names of all available footstep sounds
        // according to selected game version.

        public static List<string> GetNames(TRVersion.Game version) =>
            GetNames(new LevelSettings() { GameVersion = version });

        public static List<string> GetNames(LevelSettings settings)
        {
            var result = new List<string>();

            foreach (Type sound in Enum.GetValues(typeof(Type)))
                result.Add(sound.ToString().SplitCamelcase());

            // Delete new values in case legacy engine is used
            if (settings.GameVersion != TRVersion.Game.TombEngine)
                result = result.Where(e => !e.Contains("Custom") || e == "Custom 1" || e == "Custom 2").ToList();

            return result.Where(e => e != "Count").ToList();
        }
    }

    public static class StringEnums
    {
        public static readonly List<string> NGRoomTypes = new List<string>()
        {
            "Rain 1",
            "Rain 2",
            "Rain 3",
            "Rain 4",
            "Snow 1",
            "Snow 2",
            "Snow 3",
            "Snow 4"
        };

        public static readonly List<string> ReverberationTypes = new List<string>()
        {
            "None",
            "Small",
            "Medium",
            "Large",
            "Pipe",
        };

        public static readonly List<string> ExtraReverberationTypes = new List<string>()
        {
            "None",
            "Default",
            "Generic",
            "Padded Cell",
            "Room",
            "Bathroom",
            "Living Room",
            "Stone Room",
            "Auditorium",
            "Concert Hall",
            "Cave",
            "Arena",
            "Hangar",
            "Carpeted Hallway",
            "Hallway",
            "Stone Corridor",
            "Alley",
            "Forest",
            "City",
            "Mountains",
            "Quarry",
            "Plain",
            "Parking Lot",
            "Sewer Pipe",
            "Underwater",
            "Small Room",
            "Medium Room",
            "Large Room",
            "Medium Hall",
            "Large Hall",
            "Plate",
            "Custom 1",
            "Custom 2",
            "Custom 3",
            "Custom 4",
            "Custom 5",
            "Custom 6",
            "Custom 7",
            "Custom 8",
            "Custom 9",
            "Custom 10",
            "Custom 11",
            "Custom 12",
            "Custom 13",
            "Custom 14",
            "Custom 15",
            "Custom 16"
        };

    }
}
