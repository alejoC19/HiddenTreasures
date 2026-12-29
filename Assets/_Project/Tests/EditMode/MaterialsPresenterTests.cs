using System.Linq;
using HuesoOxido.Materials;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class MaterialsPresenterTests
    {
        static (CampStore store, MaterialCatalog cat) New()
        {
            var cat = MaterialCatalog.Default();
            return (new CampStore(new MaterialStash("Personal", cat, 6f), new MaterialStash("Campamento", cat)), cat);
        }

        [Test]
        public void EmptyStore_HasNoRows()
        {
            var t = New(); var v = MaterialsPresenter.Build(t.store, t.cat);
            Assert.AreEqual(0, v.Rows.Count); Assert.AreEqual(6f, v.PersonalCapKg);
        }

        [Test]
        public void Rows_ShowPersonalAndSharedPerGrade_SortedByGroup()
        {
            var t = New(); var all = t.cat.All.ToList();
            var a = all.First(d => d.Group == MaterialGroup.Metal); var b = all.First(d => d.Group != MaterialGroup.Metal);
            t.store.Personal.Add(b.Id, Grade.Normal, 2); t.store.Shared.Add(a.Id, Grade.Good, 3); t.store.Personal.Add(a.Id, Grade.Poor, 1);
            var v = MaterialsPresenter.Build(t.store, t.cat);
            Assert.AreEqual(3, v.Rows.Count);
            Assert.AreEqual(MaterialGroup.Metal, v.Rows[0].Group);
            Assert.AreEqual(Grade.Good, v.Rows[0].Grade); Assert.AreEqual(3, v.Rows[0].Shared); Assert.AreEqual(0, v.Rows[0].Personal);
            Assert.AreEqual(3, v.SharedTotal); Assert.AreEqual(3, v.PersonalTotal);
        }

        [Test]
        public void Deposit_MovesFromPersonalToShared_AndRowFollows()
        {
            var t = New(); var def = t.cat.All.First();
            t.store.Personal.Add(def.Id, Grade.Normal, 4);
            Assert.AreEqual(CampStore.Result.Done, t.store.Deposit("op1", def.Id, Grade.Normal, 3));
            var r = MaterialsPresenter.Build(t.store, t.cat).Rows.Single();
            Assert.AreEqual(1, r.Personal); Assert.AreEqual(3, r.Shared);
            Assert.AreEqual(CampStore.Result.AlreadyDone, t.store.Deposit("op1", def.Id, Grade.Normal, 3), "mismo id = no se repite");
            Assert.AreEqual(3, MaterialsPresenter.Build(t.store, t.cat).Rows.Single().Shared);
        }
    }
}
