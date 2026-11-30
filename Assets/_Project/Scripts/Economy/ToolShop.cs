using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Economy
{
    public sealed class ToolRow
    {
        public string Id, Name, Description;
        public int Cost;
        public bool Owned, CanBuy;
    }

    public sealed class RepairRow
    {
        public EquipmentKind Kind;
        public string Name;
        public float Durability;
        public int Cost;
        public bool CanPay;
    }

    /// <summary>
    /// Tienda de herramientas del mostrador: compra piezas del equipo que usa la barra de herramientas y repara las gastadas.
    /// Usa el <see cref="Loadout"/>, el <see cref="ToolBelt"/> y el <see cref="Wallet"/> del juego. Logica pura.
    /// </summary>
    public sealed class ToolShop
    {
        static readonly EquipmentKind[] Sold =
        {
            EquipmentKind.Trowel, EquipmentKind.Pick, EquipmentKind.Brush, EquipmentKind.Pinpointer, EquipmentKind.Compass,
            EquipmentKind.Flashlight, EquipmentKind.WorkLight, EquipmentKind.Camera,
        };

        readonly Loadout _loadout;
        readonly ToolBelt _belt;
        readonly Wallet _wallet;

        public ToolShop(Loadout loadout, ToolBelt belt, Wallet wallet) { _loadout = loadout; _belt = belt; _wallet = wallet; }

        public int Money => _wallet.Money;

        static bool IsSold(EquipmentDef d)
        {
            if (d == null || d.Cost <= 0) return false;
            foreach (var k in Sold) if (k == d.Kind) return true;
            return false;
        }

        public List<ToolRow> Rows()
        {
            var rows = new List<ToolRow>();
            foreach (var d in DefaultEquipment.All)
            {
                if (!IsSold(d)) continue;
                bool owned = _loadout.Owns(d.Id);
                // una linterna basica ya no sirve si se tiene la potente
                if (d.Kind == EquipmentKind.Flashlight && d.Tier == 1 && _loadout.Owns("eq_flashlight_2")) continue;
                rows.Add(new ToolRow { Id = d.Id, Name = d.Name, Description = d.Description, Cost = d.Cost, Owned = owned, CanBuy = !owned && _wallet.Money >= d.Cost });
            }
            return rows;
        }

        public bool Buy(string id)
        {
            var d = DefaultEquipment.Get(id);
            if (!IsSold(d) || _loadout.Owns(id)) return false;
            if (!_wallet.TrySpend(d.Cost)) return false;
            _loadout.Grant(id);
            if (d.Kind == EquipmentKind.Flashlight) { _loadout.Equip(id); _belt.RechargeFull(); }    // la mejor linterna reemplaza a la basica
            else if (!Loadout.Exclusive(d.Kind, out _)) _loadout.Equip(id);
            return true;
        }

        public List<RepairRow> Repairs()
        {
            var rows = new List<RepairRow>();
            foreach (var kind in new[] { EquipmentKind.Shovel, EquipmentKind.Trowel, EquipmentKind.Pick })
            {
                string id = _loadout.OwnedIdOfKind(kind);
                if (id == null || _belt.Durability(kind) >= 1f) continue;
                int cost = _belt.RepairCost(kind);
                rows.Add(new RepairRow { Kind = kind, Name = DefaultEquipment.Get(id).Name, Durability = _belt.Durability(kind), Cost = cost, CanPay = _wallet.Money >= cost });
            }
            return rows;
        }

        public bool Repair(EquipmentKind kind)
        {
            if (!ToolBelt.WearsOut(kind) || _loadout.OwnedIdOfKind(kind) == null || _belt.Durability(kind) >= 1f) return false;
            int cost = _belt.RepairCost(kind);
            if (!_wallet.TrySpend(cost)) return false;
            _belt.Repair(kind);
            return true;
        }
    }
}
