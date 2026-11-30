using System;
using System.Collections.Generic;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Chatarra que aparece al excavar una señal. En una busqueda real casi todo es basura. Datos puros: NO estan en
    /// <see cref="DefaultItems"/> a proposito, para no cambiar el catalogo, el guardado ni la tienda hasta aprobar su conexion.
    /// </summary>
    public static class JunkItems
    {
        public const string Prefix = "junk_";

        static Dictionary<string, string> _names;

        /// <summary>Nombre visible de una chatarra por su id; null si no es chatarra.</summary>
        public static string NameOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_names == null)
            {
                _names = new Dictionary<string, string>();
                foreach (var s in Specs()) _names[s.Id] = s.DisplayName;
            }
            return _names.TryGetValue(id, out var n) ? n : null;
        }

        public static List<ItemSpec> Specs()
        {
            const string note = "Chatarra comun: la mayoria de las señales de un detector no son tesoros.";
            return new List<ItemSpec>
            {
                new ItemSpec("junk_tin_can", "Lata oxidada", "Una lata aplastada por los años. No vale nada.", note, false, Rarity.Common, FindCategory.History, 0.2f, 1),
                new ItemSpec("junk_bottle_cap", "Tapa de botella", "Tapa corona de metal. Basura moderna.", note, false, Rarity.Common, FindCategory.History, 0.01f, 1),
                new ItemSpec("junk_barbed_wire", "Alambre de púas", "Un trozo retorcido de alambre de una cerca vieja.", note, false, Rarity.Common, FindCategory.History, 0.3f, 1),
                new ItemSpec("junk_shell_casing", "Casquillo vacío", "Casquillo de un cartucho disparado hace mucho.", note, false, Rarity.Common, FindCategory.History, 0.02f, 2),
                new ItemSpec("junk_foil", "Papel de aluminio", "Un arrugado trozo de aluminio. Suena como una buena señal, pero no lo es.", note, false, Rarity.Common, FindCategory.History, 0.01f, 0),
                new ItemSpec("junk_bolt", "Tornillo oxidado", "Tornillo de maquinaria. Hierro común.", note, false, Rarity.Common, FindCategory.History, 0.05f, 1),
                new ItemSpec("junk_fish_hook", "Anzuelo roto", "Un anzuelo perdido por algún pescador.", note, false, Rarity.Common, FindCategory.History, 0.01f, 1),
                new ItemSpec("junk_pull_tab", "Anilla de lata", "La anilla de una lata de bebida.", note, false, Rarity.Common, FindCategory.History, 0.005f, 0),
            };
        }
    }

    /// <summary>
    /// Decide que hay bajo una señal: chatarra (la mayoria) o un hallazgo. Determinista con un Random con semilla.
    /// Logica pura; todavia NO esta conectada a <c>WorldBuilder</c>.
    /// </summary>
    public static class SiteLoot
    {
        /// <summary>Probabilidad base de que una señal sea chatarra. Punto de partida: se ajusta jugando.</summary>
        public const float DefaultJunkChance = 0.70f;

        public static bool IsJunkId(string id) => id != null && id.StartsWith(JunkItems.Prefix, StringComparison.Ordinal);

        public static bool IsJunk(IItemInfo info) => info != null && info.Id != null && info.Id.StartsWith(JunkItems.Prefix, StringComparison.Ordinal);

        public static IItemInfo Roll(Random rng, IReadOnlyList<IItemInfo> treasures, IReadOnlyList<IItemInfo> junk, float junkChance = DefaultJunkChance)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (treasures == null || treasures.Count == 0) throw new ArgumentException("Sin hallazgos", nameof(treasures));
            if (junk == null || junk.Count == 0) throw new ArgumentException("Sin chatarra", nameof(junk));
            junkChance = Math.Max(0f, Math.Min(1f, junkChance));
            if (rng.NextDouble() < junkChance) return junk[rng.Next(junk.Count)];
            return LootTable.Pick(treasures, rng);
        }
    }
}
