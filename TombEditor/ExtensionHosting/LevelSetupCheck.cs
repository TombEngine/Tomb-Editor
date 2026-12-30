#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TombEditor.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks the settings that a change gives the level, and writes them into the settings that the level gets.
/// </summary>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class LevelSetupCheck(LevelEditRefusals refusals)
{
    // What an engine can have no use for.
    private static readonly (string Name, Func<LevelSetup, object?> Get)[] s_engineValues =
    [
        (nameof(LevelSetup.ScriptDirectory), static setup => setup.ScriptDirectory),
        (nameof(LevelSetup.LuaScript), static setup => setup.LuaScript),
        (nameof(LevelSetup.Font), static setup => setup.Font),
        (nameof(LevelSetup.Sky), static setup => setup.Sky),
        (nameof(LevelSetup.ExtraSprites), static setup => setup.ExtraSprites),
        (nameof(LevelSetup.SampleFolders), static setup => setup.SampleFolders),
        (nameof(LevelSetup.QuickStart), static setup => setup.QuickStart),
        (nameof(LevelSetup.ExtraBlendModes), static setup => setup.ExtraBlendModes),
        (nameof(LevelSetup.ExtraReverbs), static setup => setup.ExtraReverbs),
        (nameof(LevelSetup.PacksTexturesTightly), static setup => setup.PacksTexturesTightly),
        (nameof(LevelSetup.PacksFloorDataTightly), static setup => setup.PacksFloorDataTightly),
        (nameof(LevelSetup.Has32BitLight), static setup => setup.Has32BitLight),
        (nameof(LevelSetup.DithersTextures), static setup => setup.DithersTextures),
        (nameof(LevelSetup.CompressesTextures), static setup => setup.CompressesTextures),
        (nameof(LevelSetup.RemapsAnimatedTextures), static setup => setup.RemapsAnimatedTextures),
        (nameof(LevelSetup.SortsRooms), static setup => setup.SortsRooms),
        (nameof(LevelSetup.LaraType), static setup => setup.LaraType),
        (nameof(LevelSetup.Weather), static setup => setup.Weather),
        (nameof(LevelSetup.TextureDepth), static setup => setup.TextureDepth),
        (nameof(LevelSetup.ConvertsFlybys), static setup => setup.ConvertsFlybys),
        (nameof(LevelSetup.HasFlipGroups), static setup => setup.HasFlipGroups)
    ];

    /// <summary>Checks a change and writes it.</summary>
    /// <param name="setup">The change.</param>
    /// <param name="next">The settings that the level gets.</param>
    /// <exception cref="LevelEditRefusedException">The level cannot have one of the values.</exception>
    public void Apply(LevelSetup setup, LevelSettings next)
    {
        if (setup.Engine is { } name)
            LevelSetupValues.WriteEngine(EngineSpec.All.FirstOrDefault(spec => EngineCatalog.GetName(spec.Version) == name) ?? throw refusals.Create("NoEngine", name), next);

        LevelSetup now = LevelSetupValues.Read(next);

        foreach ((string value, Func<LevelSetup, object?> get) in s_engineValues)
        {
            if (get(setup) is not null && get(now) is null)
                throw refusals.Create("NoSetup", value);
        }

        CheckNumbers(setup, now);
        CheckKinds(setup);
        CheckMovement(setup.Movement, next);

        CheckTwice(nameof(LevelSetup.IncludedSounds), setup.IncludedSounds ?? []);
        CheckTwice(nameof(LevelSetup.MergedStatics), setup.MergedStatics?.Select(static entry => entry.Slot) ?? []);

        HashSet<uint> merged = [.. now.MergedStatics?.Select(static entry => entry.Slot) ?? []];

        if (setup.MergedStatics?.FirstOrDefault(entry => !merged.Contains(entry.Slot) && next.WadTryGetStatic(new WadStaticId(entry.Slot)) is null) is { } missing)
            throw refusals.Create("SlotMissing", missing.Slot);

        LevelSetupValues.Write(setup, next);
    }

    private void CheckNumbers(LevelSetup setup, LevelSetup now)
    {
        const float brightest = ObjectRules.MaxTint;

        if (setup.AmbientLight is { } light && light != now.AmbientLight && !Enumerable.Range(0, 3).All(index => light[index] is >= 0 and <= brightest))
            throw refusals.Create("ColorRange", brightest);

        if (setup.TexturePadding is { } padding && padding != now.TexturePadding && padding is < 0 or > OptionRules.MaxTexturePadding)
            throw refusals.Create("SettingRange", nameof(LevelSetup.TexturePadding), 0, OptionRules.MaxTexturePadding);

        if (setup.SampleRate is { } rate && rate != 0 && rate != now.SampleRate && !OptionRules.SampleRates.Contains(rate))
            throw refusals.Create("SampleRate", string.Join(", ", OptionRules.SampleRates));

        if (setup.IncludedSounds?.Any(static sound => sound < 0) == true)
            throw refusals.Create("SoundRange");
    }

    private void CheckKinds(LevelSetup setup)
    {
        CheckKind(nameof(LevelSetup.LightQuality), setup.LightQuality, setup.LightQuality != LevelLightQuality.Default);
        CheckKind(nameof(LevelSetup.LaraType), setup.LaraType);
        CheckKind(nameof(LevelSetup.Weather), setup.Weather);
        CheckKind(nameof(LevelSetup.TextureDepth), setup.TextureDepth);
    }

    private void CheckKind<T>(string name, T? value, bool isPossible = true) where T : struct, Enum
    {
        if (value is { } given && (!isPossible || !Enum.IsDefined(given)))
            throw refusals.Create("SetupValue", name, given);
    }

    private void CheckMovement(LevelMovement? movement, LevelSettings next)
    {
        if (movement is null)
            return;

        LaraRules rules = next.Engine.Lara;

        if (movement.CanCrawl is not null && !rules.CanCrawl)
            throw refusals.Create("NoSetup", nameof(LevelMovement.CanCrawl));

        // A level that is judged without crawling ignores the height for it.
        MovementProfile profile = LevelSetupValues.GetProfile(movement);
        MovementProfile used = profile.ForGame(next.GameVersion, movement.CanCrawl);

        if (used.FindProblems() is [var problem, ..] && profile != next.MovementProfile)
            throw refusals.Create("Movement", problem);
    }

    private void CheckTwice<T>(string name, IEnumerable<T> values) where T : IFormattable
    {
        HashSet<T> seen = [];

        foreach (T value in values)
        {
            if (!seen.Add(value))
                throw refusals.Create("SetupTwice", name, value.ToString(null, CultureInfo.InvariantCulture));
        }
    }
}
