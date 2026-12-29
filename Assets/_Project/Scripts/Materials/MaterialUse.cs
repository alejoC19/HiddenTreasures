using System;
using System.Collections.Generic;

namespace HuesoOxido.Materials
{
    public enum MaterialPurpose { RepairTool, RepairVehicle, Craft, BuildShelter, CampStructure, Maintenance }

    /// <summary>Coste en materiales. El consumidor (reparar, fabricar, construir) solo conoce esto, no el detectorismo.</summary>
    public sealed class MaterialCost
    {
        public readonly List<(string material, Grade minGrade, int amount)> Lines = new List<(string, Grade, int)>();
        public MaterialCost Need(string material, int amount, Grade minGrade = Grade.Poor) { Lines.Add((material, minGrade, amount)); return this; }
    }

    public sealed class MaterialRequest
    {
        public string OperationId;
        public MaterialPurpose Purpose;
        public string Target;       // que se repara/fabrica/construye
        public MaterialCost Cost;
    }

    /// <summary>Fuente de materiales que pueden consumir los sistemas futuros (reserva personal, del campamento, o ambas).</summary>
    public interface IMaterialSource
    {
        bool CanAfford(MaterialCost cost);
        /// <summary>Todo o nada e idempotente por OperationId.</summary>
        bool TryConsume(MaterialRequest request);
    }

    /// <summary>Reserva personal + reserva compartida del campamento. Mover entre ellas es idempotente y atomico; el servidor sera la autoridad en multiplayer.</summary>
    public sealed class CampStore : IMaterialSource
    {
        public MaterialStash Personal { get; }
        public MaterialStash Shared { get; }
        readonly OperationLedger _ledger;
        public CampStore(MaterialStash personal, MaterialStash shared, OperationLedger ledger = null)
        { Personal = personal; Shared = shared; _ledger = ledger ?? new OperationLedger(); }

        public enum Result { Done, AlreadyDone, NotEnough, NoRoom }

        public Result Deposit(string opId, string material, Grade g, int amount) => Move(opId, Personal, Shared, material, g, amount);
        public Result Withdraw(string opId, string material, Grade g, int amount) => Move(opId, Shared, Personal, material, g, amount);

        Result Move(string opId, MaterialStash from, MaterialStash to, string material, Grade g, int amount)
        {
            if (_ledger.Contains(opId)) return Result.AlreadyDone;
            if (!from.Has(material, g, amount)) return Result.NotEnough;
            if (to.RoomFor(material, g) < amount) return Result.NoRoom;
            from.TryRemove(material, g, amount); to.Add(material, g, amount);
            _ledger.Record(opId, "moved");
            return Result.Done;
        }

        public int Available(string material, Grade minGrade)
        {
            int t = 0;
            for (int g = (int)minGrade; g < 3; g++) t += Personal.Count(material, (Grade)g) + Shared.Count(material, (Grade)g);
            return t;
        }

        public bool CanAfford(MaterialCost cost)
        {
            foreach (var (m, min, n) in cost.Lines) if (Available(m, min) < n) return false;
            return true;
        }

        public bool TryConsume(MaterialRequest req)
        {
            if (req == null || req.Cost == null) return false;
            if (_ledger.Contains(req.OperationId)) return true;      // ya se consumio: no se cobra dos veces
            if (!CanAfford(req.Cost)) return false;
            foreach (var (m, min, n) in req.Cost.Lines)
            {
                int left = n;
                // se gasta primero lo de menor calidad que cumpla, y primero lo personal
                for (int g = (int)min; g < 3 && left > 0; g++)
                    foreach (var st in new[] { Personal, Shared })
                    {
                        int take = Math.Min(left, st.Count(m, (Grade)g));
                        if (take > 0) { st.TryRemove(m, (Grade)g, take); left -= take; }
                    }
            }
            _ledger.Record(req.OperationId, "consumed");
            return true;
        }
    }
}
