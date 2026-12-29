using System;
using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Materials
{
    /// <summary>Reparar la camioneta con materiales (logica pura): receta escalada por el danio, idempotente por id, gasta primero lo de menor calidad.</summary>
    public sealed class VehicleMaterialRepair
    {
        public static readonly (string material, int amount)[] BaseRecipe = { ("sheet_metal", 3), ("mech_parts", 2), ("screws", 4) };
        readonly CampStore _store; readonly VehicleCondition _cond; readonly MaterialCatalog _cat;
        public VehicleMaterialRepair(CampStore store, VehicleCondition cond, MaterialCatalog cat) { _store = store; _cond = cond; _cat = cat; }

        public RepairQuote Quote()
        {
            var q = new RepairQuote { Damage = _cond.Damage };
            if (!_cond.NeedsRepair) return q;
            foreach (var (m, n) in BaseRecipe)
            {
                int amount = Math.Max(1, (int)Math.Ceiling(n * q.Damage - 1e-4f));
                q.Cost.Need(m, amount);
                int have = _store.Available(m, Grade.Poor);
                if (have < amount) q.MissingLines.Add((_cat.TryGet(m, out var d) ? d.Name : m) + " " + have + "/" + amount);
            }
            q.CanAfford = _store.CanAfford(q.Cost);
            return q;
        }

        public bool Repair(string opId)
        {
            var q = Quote();
            if (!q.Needed || !q.CanAfford) return false;
            if (!_store.TryConsume(new MaterialRequest { OperationId = opId, Purpose = MaterialPurpose.RepairVehicle, Target = "vehicle", Cost = q.Cost })) return false;
            _cond.Repair();
            return true;
        }
    }
}
