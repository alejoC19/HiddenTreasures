using System;
using System.Collections.Generic;

namespace HuesoOxido.Materials
{
    public sealed class MaterialRow
    {
        public string Id, Name; public MaterialGroup Group; public Grade Grade; public int Personal, Shared; public float UnitKg;
    }

    public sealed class MaterialsView
    {
        public float PersonalKg, PersonalCapKg, SharedKg; public int PersonalTotal, SharedTotal;
        public List<MaterialRow> Rows = new List<MaterialRow>();
    }

    /// <summary>Arma lo que muestra la pantalla de materiales (logica pura): filas ordenadas por grupo y nombre, con lo que hay en la mochila y en el campamento.</summary>
    public static class MaterialsPresenter
    {
        public static string GroupName(MaterialGroup g)
        {
            switch (g)
            {
                case MaterialGroup.Metal: return "Metales";
                case MaterialGroup.Component: return "Componentes";
                case MaterialGroup.Construction: return "Construcción";
                case MaterialGroup.CeramicGlass: return "Cerámica y vidrio";
                case MaterialGroup.Textile: return "Textiles";
                case MaterialGroup.Electronic: return "Electrónica";
                default: return "Orgánicos";
            }
        }

        public static string GradeName(Grade g) => g == Grade.Good ? "buena" : (g == Grade.Poor ? "pobre" : "normal");

        public static MaterialsView Build(CampStore store, MaterialCatalog cat)
        {
            var v = new MaterialsView
            {
                PersonalKg = store.Personal.TotalWeightKg, PersonalCapKg = store.Personal.CapacityKg, SharedKg = store.Shared.TotalWeightKg,
                PersonalTotal = store.Personal.Total, SharedTotal = store.Shared.Total,
            };
            foreach (var def in cat.All)
                for (int g = 0; g < 3; g++)
                {
                    int p = store.Personal.Count(def.Id, (Grade)g), s = store.Shared.Count(def.Id, (Grade)g);
                    if (p + s > 0) v.Rows.Add(new MaterialRow { Id = def.Id, Name = def.Name, Group = def.Group, Grade = (Grade)g, Personal = p, Shared = s, UnitKg = def.UnitWeightKg });
                }
            v.Rows.Sort((a, b) =>
            {
                int c = a.Group.CompareTo(b.Group); if (c != 0) return c;
                c = string.Compare(a.Name, b.Name, StringComparison.CurrentCulture); return c != 0 ? c : b.Grade.CompareTo(a.Grade);
            });
            return v;
        }
    }
}
