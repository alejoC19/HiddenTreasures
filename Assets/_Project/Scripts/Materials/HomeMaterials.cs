using System;
using System.Collections.Generic;
using HuesoOxido.Economy;

namespace HuesoOxido.Materials
{
    /// <summary>Construir/mejorar la casa aportando materiales: con la receta completa, el dinero a pagar baja a la mitad. Logica pura.</summary>
    public sealed class HomeMaterials : IHomeMaterials
    {
        static readonly Dictionary<string, (string material, int amount)[]> Recipes = new Dictionary<string, (string, int)[]>
        {
            { "stage1", new[] { ("timber", 12), ("nails", 12), ("sheet_metal", 4) } },
            { "stage2", new[] { ("timber", 30), ("nails", 24), ("sheet_metal", 8) } },
            { HomeCatalog.Restoration, new[] { ("iron", 4), ("screws", 6) } },
            { HomeCatalog.Showcase, new[] { ("timber", 6), ("nails", 8) } },
        };

        readonly CampStore _store; readonly MaterialCatalog _cat;
        public HomeMaterials(CampStore store, MaterialCatalog cat) { _store = store; _cat = cat; }

        public static IEnumerable<string> Ids => Recipes.Keys;
        public static (string material, int amount)[] RecipeOf(string id) => Recipes.TryGetValue(id ?? "", out var r) ? r : null;

        MaterialCost CostOf(string id)
        {
            var c = new MaterialCost(); var r = RecipeOf(id); if (r != null) foreach (var (m, n) in r) c.Need(m, n); return c;
        }

        public bool HasRecipe(string id) => RecipeOf(id) != null;
        public bool CanAfford(string id) => HasRecipe(id) && _store.CanAfford(CostOf(id));

        public string Describe(string id)
        {
            var parts = new List<string>();
            var r = RecipeOf(id); if (r == null) return "";
            foreach (var (m, n) in r)
            {
                int have = _store.Available(m, Grade.Poor);
                parts.Add(n + " " + (_cat.TryGet(m, out var d) ? d.Name : m) + " (" + Math.Min(have, n) + "/" + n + ")");
            }
            return string.Join(", ", parts);
        }

        public bool Pay(string id)
            => HasRecipe(id) && _store.TryConsume(new MaterialRequest { OperationId = "home:" + id, Purpose = MaterialPurpose.BuildShelter, Target = id, Cost = CostOf(id) });
    }
}
