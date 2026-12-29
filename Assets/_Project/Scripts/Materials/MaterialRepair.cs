using System;
using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Materials
{
    public sealed class RepairQuote
    {
        public EquipmentKind Kind; public float Damage; public MaterialCost Cost = new MaterialCost(); public bool CanAfford;
        public bool Needed => Damage > 0.001f && Cost.Lines.Count > 0;
        public List<string> MissingLines = new List<string>();
    }

    /// <summary>
    /// Reparar herramientas con materiales en lugar de dinero (logica pura). La receta base se escala con el desgaste (minimo 1 de cada cosa);
    /// se gasta primero lo de menor calidad y lo personal; la operacion es idempotente por id (no se cobra dos veces).
    /// </summary>
    public sealed class MaterialRepair
    {
        readonly CampStore _store; readonly ToolBelt _belt; readonly MaterialCatalog _cat;
        public MaterialRepair(CampStore store, ToolBelt belt, MaterialCatalog cat) { _store = store; _belt = belt; _cat = cat; }

        /// <summary>Receta de una reparacion completa (desgaste 100%).</summary>
        public static (string material, int amount)[] BaseRecipe(EquipmentKind k)
        {
            switch (k)
            {
                case EquipmentKind.Shovel: return new[] { ("iron", 3), ("screws", 2) };
                case EquipmentKind.Pick: return new[] { ("steel", 3), ("screws", 2) };
                case EquipmentKind.Trowel: return new[] { ("iron", 1), ("screws", 2) };
                default: return new (string, int)[0];
            }
        }

        public RepairQuote Quote(EquipmentKind k)
        {
            var q = new RepairQuote { Kind = k, Damage = ToolBelt.WearsOut(k) ? 1f - _belt.Durability(k) : 0f };
            if (q.Damage <= 0.001f) return q;
            foreach (var (m, n) in BaseRecipe(k))
            {
                int amount = Math.Max(1, (int)Math.Ceiling(n * q.Damage - 1e-4f));
                q.Cost.Need(m, amount);
                int have = _store.Available(m, Grade.Poor);
                if (have < amount) q.MissingLines.Add((_cat.TryGet(m, out var d) ? d.Name : m) + " " + have + "/" + amount);
            }
            q.CanAfford = q.Needed && _store.CanAfford(q.Cost);
            return q;
        }

        public static string Describe(RepairQuote q, MaterialCatalog cat)
        {
            var parts = new List<string>();
            foreach (var (m, _, n) in q.Cost.Lines) parts.Add(n + " " + (cat.TryGet(m, out var d) ? d.Name : m));
            return string.Join(", ", parts);
        }

        public bool Repair(string opId, EquipmentKind k)
        {
            var q = Quote(k);
            if (!q.Needed || !q.CanAfford) return false;
            if (!_store.TryConsume(new MaterialRequest { OperationId = opId, Purpose = MaterialPurpose.RepairTool, Target = k.ToString(), Cost = q.Cost })) return false;
            _belt.Repair(k);
            return true;
        }
    }
}
