using System;
using System.IO;
using System.Linq;
using TombLib.Forms.ViewModels;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LuaProperties;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Test
{
    [TestClass]
    public class MoveableBehaviourTests
    {
        private const TRVersion.Game Game = TRVersion.Game.TombEngine;
        private const int Dog = 131;
        private const int Dragon = 232;
        private static readonly WadMoveableId Slot = new(1200);

        [AssemblyInitialize]
        public static void LoadCatalogs(TestContext context)
        {
            TrCatalog.LoadCatalog(Path.Combine(AppContext.BaseDirectory, "Catalogs", "Engines"));
        }

        private static string GetValue(MoveableBehaviour view, string key) =>
            view.GetValue(view.Definitions.Single(definition => definition.InternalName == key));

        private static WadMoveable DogModel()
        {
            var model = new WadMoveable(Slot) { BehaviourID = Dog };
            model.LuaProperties["HitPoints"] = "40";
            return model;
        }

        [TestMethod]
        public void AssignmentResetsOnlyTheChangingLayerAndNeverRestoresInactiveValues()
        {
            var model = DogModel();
            var item = new MoveableInstance { WadObjectId = Slot, PropertiesBehaviourID = Dog, LuaName = "boss_1", Ocb = 7 };
            item.LuaProperties["HitPoints"] = "55";
            item.LuaProperties["Behaviour"] = "42";
            item.LuaProperties["DamageType"] = "3";
            item.LuaProperties["HitEffect"] = "4";
            var sibling = (MoveableInstance)item.Clone();

            MoveableBehaviour.Assign(model, item, Dog);
            Assert.AreEqual("55", GetValue(MoveableBehaviour.Resolve(model, item), "HitPoints"));
            MoveableBehaviour.Assign(model, item, Dragon);
            var dragon = MoveableBehaviour.Resolve(model, item);
            Assert.AreEqual("300", GetValue(dragon, "HitPoints"));
            Assert.AreEqual("0", GetValue(dragon, "DamageType"));
            Assert.AreEqual("0", GetValue(dragon, "HitEffect"));
            Assert.AreEqual("42", item.LuaProperties["Behaviour"]);
            Assert.AreEqual("ANIMATING1 (DRAGON_FRONT)", MoveableBehaviour.DisplayName(model, Game, item));
            Assert.AreEqual("ANIMATING1 (DOG)", MoveableBehaviour.DisplayName(model, Game));
            Assert.AreEqual("55", sibling.LuaProperties["HitPoints"]);
            Assert.AreEqual("boss_1", item.LuaName);
            Assert.AreEqual((short)7, item.Ocb);

            item.LuaProperties["BackSegmentSlot"] = "1201";
            MoveableBehaviour.Assign(model, item, null);
            Assert.AreEqual("40", GetValue(MoveableBehaviour.Resolve(model, item), "HitPoints"));
            MoveableBehaviour.Assign(model, item, Dragon);
            Assert.AreEqual("-1", GetValue(MoveableBehaviour.Resolve(model, item), "BackSegmentSlot"));
            MoveableBehaviour.Assign(model, item, -1);
            Assert.AreEqual("ANIMATING1", MoveableBehaviour.DisplayName(model, Game, item));

            MoveableBehaviour.Assign(model, Dragon);
            Assert.AreEqual("300", GetValue(MoveableBehaviour.Resolve(model), "HitPoints"));
            MoveableBehaviour.Assign(model, Dog);
            Assert.AreEqual("18", GetValue(MoveableBehaviour.Resolve(model), "HitPoints"));
        }

        [TestMethod]
        public void PlacementUndoRestoresSelectionTagAndValuesTogether()
        {
            var model = DogModel();
            var item = new MoveableInstance { WadObjectId = Slot, PropertiesBehaviourID = Dog };
            item.LuaProperties["HitPoints"] = "55";
            var undo = new UndoManager(4);
            int notifications = 0;
            undo.Push(new BehaviourUndo(model, item, () => true, () => notifications++));
            MoveableBehaviour.Assign(model, item, Dragon);
            undo.Undo();
            Assert.IsNull(item.BehaviourID);
            Assert.AreEqual(Dog, item.PropertiesBehaviourID);
            Assert.AreEqual("55", item.LuaProperties["HitPoints"]);
            undo.Redo();
            Assert.AreEqual(Dragon, item.BehaviourID);
            Assert.IsFalse(item.LuaProperties.HasProperties);
            Assert.AreEqual(2, notifications);
        }

        [TestMethod]
        public void ObjectIDOffersAllSlotsAndPreservesUnknownValues()
        {
            var definition = new LuaPropertyDefinition { InternalName = "AnyLink", DisplayName = "Any Link", Type = LuaPropertyType.ObjectID, DefaultValue = "-1" };
            var row = new LuaPropertyRowViewModel(definition, "99999");
            Assert.AreEqual(-1, row.ObjectIDs.First().Key);
            Assert.AreEqual(99999, row.IntValue);
            Assert.AreEqual(99999, row.ObjectIDs.Last().Key);
            CollectionAssert.AreEquivalent(TrCatalog.GetAllMoveables(Game).Keys.Select(id => (int)id).ToArray(),
                row.ObjectIDs.Skip(1).SkipLast(1).Select(slot => slot.Key).ToArray());
            row.IntValue = 0;
            Assert.AreEqual("0", row.BoxedValue);
            row.ResetToDefault();
            Assert.AreEqual(-1, row.IntValue);
        }

        [TestMethod]
        public void GridDefaultAndResetAreDifferentAndValuesAreIndependent()
        {
            var model = DogModel();
            model.LuaProperties["DamageType"] = "3";
            var item = new MoveableInstance { WadObjectId = Slot };
            var view = MoveableBehaviour.Resolve(model, item);
            var grid = new LuaPropertyGridViewModel();
            grid.Load(view.Definitions, view.LocalOverrides, view.WadOverrides);
            Assert.IsFalse(item.LuaProperties.HasProperties);
            var damage = grid.Properties.Single(row => row.Definition.InternalName == "DamageType");
            var effect = grid.Properties.Single(row => row.Definition.InternalName == "HitEffect");
            Assert.AreEqual(3, damage.EnumIndex);
            effect.EnumIndex = 4;
            damage.EnumIndex = 0;
            Assert.AreEqual("0", item.LuaProperties["DamageType"]);
            damage.ResetToDefault();
            Assert.AreEqual(3, damage.EnumIndex);
            Assert.IsNull(item.LuaProperties["DamageType"]);
            Assert.AreEqual("4", item.LuaProperties["HitEffect"]);
        }

        [TestMethod]
        public void WadRoundTripAndTransferPreserveAssignmentAndDeepCopy()
        {
            var source = DogModel();
            var wad = new Wad2 { GameVersion = Game };
            wad.Add(Slot, source);
            wad.Add(new WadMoveableId(1201), new WadMoveable(Slot) { BehaviourID = 0 });
            wad.Add(new WadMoveableId(1202), new WadMoveable(Slot));
            source.LuaProperties["HitPoints"] = "100";
            using var stream = new MemoryStream();
            Wad2Writer.SaveToStream(wad, stream);
            var saved = Wad2Loader.LoadFromStream(new MemoryStream(stream.ToArray()), "test.wad2");
            Assert.AreEqual(Dog, saved.Moveables[Slot].BehaviourID);
            Assert.AreEqual("40", saved.Moveables[Slot].LuaProperties["HitPoints"]);
            Assert.AreEqual(0, saved.Moveables[new WadMoveableId(1201)].BehaviourID);
            Assert.AreEqual(-1, saved.Moveables[new WadMoveableId(1202)].BehaviourID);
        }

        [TestMethod]
        public void ClipboardAndProjectRoundTripPreserveAllPlacementChoices()
        {
            var level = Level.CreateSimpleLevel(Game);
            int?[] choices = { null, -1, 0, Dog, Dragon };
            foreach (int? choice in choices)
            {
                var item = new MoveableInstance { WadObjectId = Slot, BehaviourID = choice, PropertiesBehaviourID = Dog };
                item.LuaProperties["HitPoints"] = "55";
                level.Rooms[0].AddObject(level, item);
            }

            using var clipboard = new MemoryStream();
            Prj2Writer.SaveToPrj2OnlyObjects(clipboard, level, level.Rooms[0].Objects);
            var copied = Prj2Loader.LoadFromPrj2OnlyObjects("test.prj2", level, new MemoryStream(clipboard.ToArray()), new Prj2Loader.Settings());
            CollectionAssert.AreEqual(choices, copied.Objects.OfType<MoveableInstance>().Select(item => item.BehaviourID).ToArray());

            using var project = new MemoryStream();
            Prj2Writer.SaveToPrj2(project, level);
            var reopened = Prj2Loader.LoadFromPrj2("test.prj2", new MemoryStream(project.ToArray()), new ProgressReporterSimple(), default, new Prj2Loader.Settings());
            var items = reopened.Rooms[0].Objects.OfType<MoveableInstance>().ToList();
            CollectionAssert.AreEqual(choices, items.Select(item => item.BehaviourID).ToArray());
            Assert.IsTrue(items.All(item => item.PropertiesBehaviourID == Dog && item.LuaProperties["HitPoints"] == "55"));
            Assert.IsFalse(reopened.Settings.HasUnknownData);
        }

        [TestMethod]
        public void FirstWadWinsAndExternalChangesResetOnlyStaleOverrides()
        {
            string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.wad2");
            try
            {
                var wad = new Wad2 { GameVersion = Game };
                wad.Add(Slot, DogModel());
                Wad2Writer.SaveToFile(wad, file);
                var level = Level.CreateSimpleLevel(Game);
                var settings = level.Settings;
                var item = new MoveableInstance { WadObjectId = Slot, PropertiesBehaviourID = Dog };
                item.LuaProperties["HitPoints"] = "55";
                var pinned = (MoveableInstance)item.Clone();
                pinned.BehaviourID = Dog;
                settings.Wads.Add(new ReferencedWad(settings, file));
                settings.Wads.Add(new ReferencedWad(settings, file));
                MoveableBehaviour.Assign(settings.Wads[1].Wad.Moveables[Slot], Dragon);
                Assert.IsFalse(MoveableBehaviour.Reconcile(settings, item));
                settings.Wads.Reverse();
                var view = MoveableBehaviour.Resolve(settings.WadTryGetMoveable(Slot), item);
                Assert.AreEqual("300", GetValue(view, "HitPoints"));
                Assert.AreEqual("55", item.LuaProperties["HitPoints"]);
                settings.Wads.Insert(0, new ReferencedWad());
                Assert.IsFalse(MoveableBehaviour.Reconcile(settings, item));
                settings.Wads.RemoveAt(0);
                Assert.IsTrue(MoveableBehaviour.Reconcile(settings, item));
                Assert.IsFalse(item.LuaProperties.HasProperties);
                Assert.IsFalse(MoveableBehaviour.Reconcile(settings, pinned));
                Assert.AreEqual("55", pinned.LuaProperties["HitPoints"]);
            }
            finally
            {
                File.Delete(file);
            }
        }
    }
}
