using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TestSupport;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LuaProperties;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF.Services.Abstract;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.Features.Dialogs.LuaProperties;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The Lua properties that an extension reads from the objects of a wad and changes.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class WadLuaPropertyEditsTests
{
    private static readonly WadSlot s_moveable = new(WadObjectKind.Moveable, WadFixture.RichMoveableId);
    private static readonly LuaPropertyObjectKey s_key = new(ObjectKind.Moveable, WadFixture.RichMoveableId);

    private List<LuaPropertyDefinition>? _before;

    [TestInitialize]
    public void GiveTheMoveableProperties()
    {
        Dictionary<LuaPropertyObjectKey, List<LuaPropertyDefinition>> catalog = LuaPropertyCatalog.GetCatalog(TRVersion.Game.TombEngine);

        _before = catalog.GetValueOrDefault(s_key);
        catalog[s_key] =
        [
            new LuaPropertyDefinition { InternalName = "speed", DisplayName = "Speed", Description = "How fast it walks.", Type = LuaPropertyType.Int, DefaultValue = "5", MinValue = 0, MaxValue = 10 },
            new LuaPropertyDefinition { InternalName = "blood", DisplayName = "Blood", Type = LuaPropertyType.Color, DefaultValue = "TEN.Color(1,2,3)" },
            new LuaPropertyDefinition { InternalName = "mood", DisplayName = "Mood", Type = LuaPropertyType.Enum, DefaultValue = "0", EnumValues = ["Calm", "Angry"] }
        ];
    }

    [TestCleanup]
    public void RestoreTheCatalog()
    {
        Dictionary<LuaPropertyObjectKey, List<LuaPropertyDefinition>> catalog = LuaPropertyCatalog.GetCatalog(TRVersion.Game.TombEngine);

        if (_before is null)
            _ = catalog.Remove(s_key);
        else
            catalog[s_key] = _before;
    }

    [TestMethod]
    public async Task TheValuesAreAsFromTheWindow_AndOneStep()
    {
        using ToolScope scope = Open(), byHand = Open();
        OpenWads wads = ActivatorUtilities.CreateInstance<OpenWads>(scope.Services, scope.CreateNotices());
        Wad2 wad = scope.Wads.Destination;
        byte[] before = WadBytes.Save(wad);
        string shown = WadTextDump.Dump(wad);

        var window = new LuaPropertiesWindowViewModel(byHand.Workspace.Destination!, new WadMoveableId(WadFixture.RichMoveableId), byHand.Services.GetRequiredService<ILocalizationService>());
        window.PropertyGrid.Properties[0].IntValue = 9;
        window.PropertyGrid.Properties[1].BoxedValue = "TEN.Color(255,0,0)";

        WadEditOutcome outcome = Apply(scope, ("speed", " 9 "), ("blood", "TEN.Color(255, 0, 0)"), ("mood", "0"));

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        CollectionAssert.AreEqual(WadBytes.Save(byHand.Wads.Destination), WadBytes.Save(wad));

        IReadOnlyList<WadLuaProperty> read = (await wads.ReadLuaPropertiesAsync(WadPlace.Destination, s_moveable))!;
        CollectionAssert.AreEqual(new[] { ("speed", "5", "9"), ("blood", "TEN.Color(1,2,3)", "TEN.Color(255,0,0)"), ("mood", "0", null) }, read.Select(static value => (value.Property.Name, value.Property.Default, value.Value)).ToArray());
        CollectionAssert.AreEqual(new[] { "Calm", "Angry" }, read[2].Property.Choices.ToArray());
        CollectionAssert.AreEqual(new[] { "How fast it walks.", string.Empty, string.Empty }, read.Select(static value => value.Property.Description).ToArray());
        Assert.AreEqual(0, (await wads.ReadLuaPropertiesAsync(WadPlace.Destination, new WadSlot(WadObjectKind.SpriteSequence, WadFixture.SpriteSequenceId)))!.Count);
        Assert.IsNull(await wads.ReadLuaPropertiesAsync(WadPlace.Destination, new WadSlot(WadObjectKind.Moveable, 999)));

        Assert.AreEqual(OutcomeKind.Unchanged, Apply(scope, ("speed", "9")).Kind);
        UndoRedo.AssertExact(scope, shown, before);

        Assert.AreEqual(OutcomeKind.Done, Apply(scope, ("speed", null), ("blood", null)).Kind);
        CollectionAssert.AreEqual(before, WadBytes.Save(wad));
    }

    [TestMethod]
    public void AWrongValueOrProperty_IsRefusedAndNothingIsDone()
    {
        using ToolScope scope = Open();
        byte[] before = WadBytes.Save(scope.Wads.Destination);

        foreach ((string Name, string? Value) wrong in new (string, string?)[] { ("speed", "11"), ("speed", "5.5"), ("blood", "TEN.Color(300,0,0)"), ("blood", "TEN.Color(1,2,3) * 2"), ("mood", "2"), ("Speed", "1"), ("height", null) })
        {
            WadEditOutcome outcome = Apply(scope, ("mood", "1"), wrong);

            Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NotPossible, 0), (outcome.Kind, outcome.Refusal, outcome.RefusedChange), wrong.ToString());
        }

        scope.Wads.Destination.GameVersion = TRVersion.Game.TR4;
        Assert.AreEqual(RefusalKind.NotPossible, Apply(scope, ("speed", "1")).Refusal, "Another engine has no properties.");
        scope.Wads.Destination.GameVersion = TRVersion.Game.TombEngine;

        CollectionAssert.AreEqual(before, WadBytes.Save(scope.Wads.Destination));
    }

    private static WadEditOutcome Apply(ToolScope scope, params (string Name, string? Value)[] values)
        => scope.CreateEdits("Enemies").Apply("Properties", new SetLuaProperties(s_moveable, values.GroupBy(static value => value.Name).ToDictionary(static group => group.Key, static group => group.Last().Value)));

    private static ToolScope Open()
    {
        Wad2 wad = WadFixture.Create();
        wad.GameVersion = TRVersion.Game.TombEngine;

        return new ToolScope { Wads = { Destination = wad } };
    }
}
