using System;
using System.Linq;
using HuesoOxido.Core;
using HuesoOxido.Inventory;
using HuesoOxido.Materials;
using HuesoOxido.SaveSystem;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class MaterialsTests
    {
        static readonly MaterialCatalog Cat = MaterialCatalog.Default();
        static readonly SalvageLibrary Lib = SalvageLibrary.Default(Cat);

        static InventoryModel Pack(params (string uid, string id, float cond)[] items)
        {
            var lk = new TestLookup(); foreach (var i in items) lk.Add(i.id, 0.2f, 1);
            var inv = new InventoryModel("p", 50f, lk);
            foreach (var i in items) inv.TryAdd(new ItemInstance(i.uid, i.id, i.cond));
            return inv;
        }

        [Test]
        public void Catalog_CoversAllSevenGroups_WithValidWeightsAndLimits()
        {
            foreach (MaterialGroup g in Enum.GetValues(typeof(MaterialGroup))) Assert.IsTrue(Cat.All.Any(d => d.Group == g), g.ToString());
            foreach (var d in Cat.All) { Assert.Greater(d.UnitWeightKg, 0f, d.Id); Assert.GreaterOrEqual(d.StackLimit, 1); }
            Assert.AreEqual(Cat.Count, Cat.All.Select(d => d.Id).Distinct().Count());
        }

        [Test]
        public void Stash_RespectsStackLimit_AndNeverLosesOrInventsUnits()
        {
            var s = new MaterialStash("t", Cat);
            int lim = 60;
            Assert.AreEqual(50, s.Add("iron", Grade.Normal, 50));
            Assert.AreEqual(10, s.Add("iron", Grade.Normal, 50));      // solo caben 10 mas
            Assert.AreEqual(lim, s.Count("iron", Grade.Normal));
            Assert.AreEqual(0, s.Add("iron", Grade.Normal, 1));
            Assert.AreEqual(5, s.Add("iron", Grade.Good, 5));           // otro grado, otra pila
            Assert.AreEqual(0, s.Add("no_existe", Grade.Normal, 5));
            Assert.AreEqual(0, s.Add("iron", Grade.Normal, -3));
            Assert.IsTrue(s.TryRemove("iron", Grade.Normal, 20)); Assert.IsFalse(s.TryRemove("iron", Grade.Normal, 99));
            Assert.AreEqual(40, s.Count("iron", Grade.Normal));
        }

        [Test]
        public void Stash_WeightCapacity_LimitsAdditions()
        {
            var s = new MaterialStash("t", Cat, 1.0f);            // 1 kg
            int got = s.Add("iron", Grade.Normal, 60);            // 0.25 kg c/u -> 4
            Assert.AreEqual(4, got);
            Assert.AreEqual(1.0f, s.TotalWeightKg, 1e-4f);
            Assert.AreEqual(0, s.Add("iron", Grade.Good, 1));
            s.SetCapacity(2f); Assert.AreEqual(4, s.Add("iron", Grade.Good, 10));
        }

        [Test]
        public void Stash_SnapshotRestore_RoundTrips_AndRejectsGarbage()
        {
            var a = new MaterialStash("a", Cat); a.Add("copper", Grade.Good, 7); a.Add("nails", Grade.Poor, 150);
            var b = new MaterialStash("b", Cat);
            Assert.AreEqual(0, b.Restore(a.Snapshot()));
            Assert.AreEqual(7, b.Count("copper", Grade.Good)); Assert.AreEqual(150, b.Count("nails", Grade.Poor));
            var bad = new[] { ("iron", 1, 10), ("fantasma", 1, 5), ("iron", 9, 4), ("iron", 0, -2), ("nails", 1, 99999) };
            var c = new MaterialStash("c", Cat);
            Assert.Greater(c.Restore(bad), 0);
            Assert.AreEqual(10, c.Count("iron", Grade.Normal)); Assert.AreEqual(0, c.Count("fantasma"));
            Assert.AreEqual(200, c.Count("nails", Grade.Normal));      // recortado al tope
        }

        [Test]
        public void Salvage_YieldDependsOnConditionAndMethod_Deterministically()
        {
            Lib.TryGet("junk_barbed_wire", out var p);
            int Sum(float cond, SalvageMethod m) => SalvageRules.Preview(p, new ItemInstance("u1", "junk_barbed_wire", cond), m).Sum(x => x.amount);
            Assert.GreaterOrEqual(Sum(1f, SalvageMethod.Workshop), Sum(1f, SalvageMethod.WithTools));
            Assert.GreaterOrEqual(Sum(1f, SalvageMethod.WithTools), Sum(1f, SalvageMethod.ByHand));
            Assert.GreaterOrEqual(Sum(1f, SalvageMethod.Workshop), Sum(0.1f, SalvageMethod.Workshop));
            Assert.LessOrEqual(Sum(1f, SalvageMethod.Workshop), 4);                    // nunca mas que la composicion
            var x1 = SalvageRules.Preview(p, new ItemInstance("zz", "junk_barbed_wire", 0.5f), SalvageMethod.WithTools);
            var x2 = SalvageRules.Preview(p, new ItemInstance("zz", "junk_barbed_wire", 0.5f), SalvageMethod.WithTools);
            CollectionAssert.AreEqual(x1, x2);
            Assert.AreEqual(Grade.Poor, SalvageRules.MethodGrade(SalvageMethod.ByHand, 1f));
            Assert.AreEqual(Grade.Good, SalvageRules.MethodGrade(SalvageMethod.Workshop, 0.9f));
            Assert.AreEqual(Grade.Normal, SalvageRules.MethodGrade(SalvageMethod.Workshop, 0.1f));
        }

        [Test]
        public void Salvage_NotEverythingIsRecyclable()
        {
            Assert.IsFalse(Lib.TryGet("junk_pull_tab", out _)); Assert.IsFalse(Lib.TryGet("junk_fish_hook", out _));
            var inv = Pack(("a", "junk_pull_tab", 1f)); var st = new MaterialStash("s", Cat);
            var r = new SalvageService(Lib, new OperationLedger()).Salvage("op1", inv, "a", SalvageMethod.Workshop, st);
            Assert.AreEqual(SalvageOutcome.NotSalvageable, r.Outcome);
            Assert.IsTrue(inv.Contains("a"), "lo no reciclable no se destruye");
        }

        [Test]
        public void Salvage_IsIdempotent_NoDuplication()
        {
            var inv = Pack(("a", "junk_tin_can", 1f)); var st = new MaterialStash("s", Cat); var svc = new SalvageService(Lib, new OperationLedger());
            var r1 = svc.Salvage("op-A", inv, "a", SalvageMethod.Workshop, st);
            int steel = st.Count("steel");
            Assert.AreEqual(SalvageOutcome.Done, r1.Outcome); Assert.Greater(steel, 0); Assert.IsFalse(inv.Contains("a"));
            Assert.AreEqual(SalvageOutcome.AlreadyDone, svc.Salvage("op-A", inv, "a", SalvageMethod.Workshop, st).Outcome);
            Assert.AreEqual(steel, st.Count("steel"));
            // mismo objeto con otra operacion: ya no existe
            Assert.AreEqual(SalvageOutcome.NotFound, svc.Salvage("op-B", inv, "a", SalvageMethod.Workshop, st).Outcome);
            Assert.AreEqual(steel, st.Count("steel"));
        }

        [Test]
        public void Salvage_NoRoom_KeepsTheItem()
        {
            var inv = Pack(("a", "junk_tin_can", 1f)); var st = new MaterialStash("s", Cat, 0.1f);     // no cabe ni una unidad de acero
            var r = new SalvageService(Lib, new OperationLedger()).Salvage("op", inv, "a", SalvageMethod.Workshop, st);
            Assert.AreEqual(SalvageOutcome.NoRoom, r.Outcome); Assert.IsTrue(inv.Contains("a")); Assert.AreEqual(0, st.Total);
        }

        [Test]
        public void Advisor_WarnsAboutHistoricalPieces_AndShowsPreview()
        {
            var key = new ItemInstance("k", "medieval_key", 0.8f);
            var o = SalvageAdvisor.Options(Lib, key, SalvageMethod.WithTools, 5f, 0.3f);
            Assert.IsTrue(o.Any(x => x.Advice == SalvageAdvice.Salvage && x.HistoricalWarning));
            var can = SalvageAdvisor.Options(Lib, new ItemInstance("c", "junk_tin_can", 1f), SalvageMethod.ByHand, 5f, 0.1f);
            Assert.IsTrue(can.Any(x => x.Advice == SalvageAdvice.Salvage && !x.HistoricalWarning && x.Preview.Count > 0));
            var heavy = SalvageAdvisor.Options(Lib, key, SalvageMethod.ByHand, 0.1f, 0.5f);
            Assert.IsTrue(heavy.Any(x => x.Advice == SalvageAdvice.TakeToCamp));
            var none = SalvageAdvisor.Options(Lib, new ItemInstance("p", "junk_pull_tab", 1f), SalvageMethod.ByHand, 5f, 0.01f);
            Assert.IsTrue(none.Any(x => x.Advice == SalvageAdvice.NotUseful));
        }

        [Test]
        public void SalvageProfiles_OnlyReferenceKnownMaterials()
        {
            foreach (var p in Lib.All) foreach (var (m, n) in p.Composition) { Assert.IsTrue(Cat.Has(m), p.ItemId + ":" + m); Assert.Greater(n, 0); }
        }

        [Test]
        public void CampStore_MovesBetweenPersonalAndShared_Idempotently()
        {
            var cs = new CampStore(new MaterialStash("p", Cat), new MaterialStash("c", Cat));
            cs.Personal.Add("copper", Grade.Normal, 10);
            Assert.AreEqual(CampStore.Result.Done, cs.Deposit("d1", "copper", Grade.Normal, 6));
            Assert.AreEqual(CampStore.Result.AlreadyDone, cs.Deposit("d1", "copper", Grade.Normal, 6));
            Assert.AreEqual(4, cs.Personal.Count("copper")); Assert.AreEqual(6, cs.Shared.Count("copper"));
            Assert.AreEqual(CampStore.Result.NotEnough, cs.Deposit("d2", "copper", Grade.Normal, 50));
            Assert.AreEqual(CampStore.Result.Done, cs.Withdraw("w1", "copper", Grade.Normal, 2));
            Assert.AreEqual(10, cs.Personal.Count("copper") + cs.Shared.Count("copper"), "nada se crea ni se pierde");
        }

        [Test]
        public void Consumers_PayOnceThroughTheInterface_WithoutKnowingTheDetector()
        {
            var cs = new CampStore(new MaterialStash("p", Cat), new MaterialStash("c", Cat));
            cs.Personal.Add("steel", Grade.Normal, 3); cs.Shared.Add("steel", Grade.Good, 4); cs.Shared.Add("nails", Grade.Poor, 20);
            IMaterialSource src = cs;
            var cost = new MaterialCost().Need("steel", 6).Need("nails", 10);
            Assert.IsTrue(src.CanAfford(cost));
            var req = new MaterialRequest { OperationId = "rep1", Purpose = MaterialPurpose.RepairTool, Target = "pico", Cost = cost };
            Assert.IsTrue(src.TryConsume(req));
            Assert.AreEqual(1, cs.Available("steel", Grade.Poor));
            Assert.IsTrue(src.TryConsume(req), "repetir la operacion no cobra dos veces");
            Assert.AreEqual(1, cs.Available("steel", Grade.Poor));
            Assert.IsFalse(src.TryConsume(new MaterialRequest { OperationId = "rep2", Cost = new MaterialCost().Need("steel", 5) }));
            Assert.AreEqual(1, cs.Available("steel", Grade.Poor), "si no alcanza no se gasta nada");
            Assert.IsFalse(src.CanAfford(new MaterialCost().Need("steel", 1, Grade.Good) .Need("steel", 99)));
        }

        static SaveBundle Bundle(CampStore ms)
        {
            var l = new TestLookup();
            return new SaveBundle
            {
                Wallet = new HuesoOxido.Economy.Wallet(0), Backpack = new InventoryModel("m", 8f, l), Trunk = new InventoryModel("b", 40f, l),
                Upgrades = new HuesoOxido.Economy.UpgradeService(HuesoOxido.Economy.DefaultUpgrades.Create()),
                Permits = new HuesoOxido.Economy.PermitService(new[] { HuesoOxido.Economy.PermitService.ForestRuins }),
                Collection = new HuesoOxido.Collection.CollectionLog(), Energy = new HuesoOxido.Survival.EnergyModel(100f),
                Clock = new HuesoOxido.Survival.GameClock(17f, 1), Weather = new HuesoOxido.Survival.WeatherModel(7), Fuel = new HuesoOxido.Core.FuelTank(40f),
                Quests = new HuesoOxido.Core.QuestManager(), Materials = ms,
            };
        }

        [Test]
        public void SaveRoundTrip_KeepsMaterials_ThroughTheRealCodec()
        {
            var ms = new CampStore(new MaterialStash("p", Cat), new MaterialStash("c", Cat));
            ms.Personal.Add("glass", Grade.Good, 5); ms.Shared.Add("timber", Grade.Normal, 3);
            var data = new SaveData(); GameSaveCodec.Capture(data, Bundle(ms));
            var back = SaveMigrator.Migrate(data);
            var ms2 = new CampStore(new MaterialStash("p", Cat), new MaterialStash("c", Cat));
            GameSaveCodec.Restore(back, Bundle(ms2));
            Assert.AreEqual(5, ms2.Personal.Count("glass", Grade.Good)); Assert.AreEqual(3, ms2.Shared.Count("timber", Grade.Normal));
        }

        [Test]
        public void OldSaves_WithoutMaterialsBlock_LoadWithEmptyStores()
        {
            var old = SaveMigrator.Migrate(new SaveData { Materials = null });
            Assert.IsNotNull(old.Materials); Assert.IsFalse(old.Materials.Has);
            var ms = new CampStore(new MaterialStash("p", Cat), new MaterialStash("c", Cat)); ms.Personal.Add("iron", Grade.Normal, 1);
            GameSaveCodec.Restore(old, Bundle(ms));
            Assert.AreEqual(0, ms.Personal.Total); Assert.AreEqual(0, ms.Shared.Total);
        }

        [Test]
        public void SaveWithoutMaterialsInTheBundle_StillWorks()
        {
            var b = Bundle(null); var d = new SaveData();
            GameSaveCodec.Capture(d, b); Assert.IsFalse(d.Materials.Has);
            GameSaveCodec.Restore(SaveMigrator.Migrate(d), Bundle(null));
        }
    }
}
