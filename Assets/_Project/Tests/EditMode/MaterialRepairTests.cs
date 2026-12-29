using HuesoOxido.Core;
using HuesoOxido.Materials;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class MaterialRepairTests
    {
        static (MaterialRepair rep, CampStore store, ToolBelt belt) New()
        {
            var cat = MaterialCatalog.Default(); var store = new CampStore(new MaterialStash("P", cat, 50f), new MaterialStash("C", cat));
            var belt = new ToolBelt(Loadout.GameStart());
            return (new MaterialRepair(store, belt, cat), store, belt);
        }
        static void Wear(ToolBelt b, int n) { for (int i = 0; i < n; i++) b.WearFromDig(EquipmentKind.Shovel, SoilKind.Rocky); }

        [Test]
        public void NoDamage_NoQuote_AndCostScalesWithDamage()
        {
            var t = New(); Assert.IsFalse(t.rep.Quote(EquipmentKind.Shovel).Needed);
            Wear(t.belt, 5); float d1 = 1f - t.belt.Durability(EquipmentKind.Shovel); Assert.Greater(d1, 0f);
            var q1 = t.rep.Quote(EquipmentKind.Shovel); Assert.IsTrue(q1.Needed);
            Wear(t.belt, 60);
            var q2 = t.rep.Quote(EquipmentKind.Shovel);
            int sum1 = 0, sum2 = 0; foreach (var l in q1.Cost.Lines) sum1 += l.amount; foreach (var l in q2.Cost.Lines) sum2 += l.amount;
            Assert.GreaterOrEqual(sum2, sum1); Assert.GreaterOrEqual(sum1, 2, "minimo 1 de cada material");
        }

        [Test]
        public void WithoutMaterials_CannotRepair_AndReportsMissing()
        {
            var t = New(); Wear(t.belt, 30);
            var q = t.rep.Quote(EquipmentKind.Shovel); Assert.IsFalse(q.CanAfford); Assert.IsNotEmpty(q.MissingLines);
            Assert.IsFalse(t.rep.Repair("op", EquipmentKind.Shovel)); Assert.Less(t.belt.Durability(EquipmentKind.Shovel), 1f);
        }

        [Test]
        public void Repair_ConsumesMaterials_RestoresTool_AndIsIdempotent()
        {
            var t = New(); Wear(t.belt, 30);
            t.store.Personal.Add("iron", Grade.Normal, 5); t.store.Shared.Add("screws", Grade.Good, 4);
            Assert.IsTrue(t.rep.Repair("op1", EquipmentKind.Shovel));
            Assert.AreEqual(1f, t.belt.Durability(EquipmentKind.Shovel));
            int ironLeft = t.store.Personal.Count("iron"), screwsLeft = t.store.Shared.Count("screws");
            Assert.Less(ironLeft, 5); Assert.Less(screwsLeft, 4);
            Assert.IsFalse(t.rep.Repair("op1", EquipmentKind.Shovel), "ya reparada: no hay nada que cobrar");
            Assert.AreEqual(ironLeft, t.store.Personal.Count("iron"));
        }

        [Test]
        public void UsesLowestGradeFirst()
        {
            var t = New(); Wear(t.belt, 30);
            t.store.Personal.Add("iron", Grade.Good, 5); t.store.Personal.Add("iron", Grade.Poor, 5); t.store.Personal.Add("screws", Grade.Normal, 4);
            t.rep.Repair("op", EquipmentKind.Shovel);
            Assert.AreEqual(5, t.store.Personal.Count("iron", Grade.Good), "lo bueno se conserva");
            Assert.Less(t.store.Personal.Count("iron", Grade.Poor), 5);
        }

        [Test]
        public void ToolsThatDoNotWearOut_HaveNoRecipe()
        {
            var t = New(); Assert.IsFalse(t.rep.Quote(EquipmentKind.Detector).Needed); Assert.IsFalse(t.rep.Repair("x", EquipmentKind.Brush));
        }
    }
}

namespace HuesoOxido.Tests
{
    /// <summary>Que toda receta de reparacion se pueda cumplir con cosas que el juego realmente entrega (chatarra y hallazgos reciclables).</summary>
    public sealed class RecipeReachabilityTests
    {
        [Test]
        public void EveryRepairIngredient_ComesFromSomeSalvageProfile()
        {
            var cat = HuesoOxido.Materials.MaterialCatalog.Default(); var lib = HuesoOxido.Materials.SalvageLibrary.Default(cat);
            var obtainable = new System.Collections.Generic.HashSet<string>();
            foreach (var p in lib.All) foreach (var c in p.Composition) obtainable.Add(c.material);
            foreach (var k in new[] { HuesoOxido.Core.EquipmentKind.Shovel, HuesoOxido.Core.EquipmentKind.Pick, HuesoOxido.Core.EquipmentKind.Trowel })
                foreach (var (m, _) in HuesoOxido.Materials.MaterialRepair.BaseRecipe(k)) Assert.IsTrue(obtainable.Contains(m), "no se obtiene: " + m + " (" + k + ")");
            foreach (var (m, _) in HuesoOxido.Materials.VehicleMaterialRepair.BaseRecipe) Assert.IsTrue(obtainable.Contains(m), "no se obtiene: " + m + " (vehiculo)");
        }
    }
}
