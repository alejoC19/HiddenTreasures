using System;
using System.Collections.Generic;

namespace HuesoOxido.Core
{
    public enum ToolAvailability { Locked, Broken, Ready, Empty }

    /// <summary>
    /// Barra de herramientas del explorador (teclas 1 a 9 / futuro menu radial): una herramienta activa, desgaste de las de excavar
    /// y bateria de la linterna. Se construye SOBRE <see cref="Loadout"/> (no duplica el equipo). Logica pura; todavia NO conectada al juego.
    /// </summary>
    public sealed class ToolBelt
    {
        public const int SlotCount = 9;

        /// <summary>Distribucion inicial (el jugador la cambia en el menu de herramientas): 1 brujula, 2 linterna, 3 detector, 4 pala, 5 minipala, 6 pico, 7 cepillo, 8 localizador, 9 camara.</summary>
        public static readonly EquipmentKind[] DefaultLayout =
        {
            EquipmentKind.Compass, EquipmentKind.Flashlight, EquipmentKind.Detector, EquipmentKind.Shovel, EquipmentKind.Trowel,
            EquipmentKind.Pick, EquipmentKind.Brush, EquipmentKind.Pinpointer, EquipmentKind.Camera,
        };

        /// <summary>Todo lo que se puede poner en una ranura (la lampara de excavacion no tiene ranura por defecto: se elige en el menu).</summary>
        public static readonly EquipmentKind[] Assignable =
        {
            EquipmentKind.Compass, EquipmentKind.Flashlight, EquipmentKind.Detector, EquipmentKind.Shovel, EquipmentKind.Trowel,
            EquipmentKind.Pick, EquipmentKind.Brush, EquipmentKind.Pinpointer, EquipmentKind.Camera, EquipmentKind.WorkLight,
        };

        public static string NameOfKind(EquipmentKind k)
        {
            switch (k)
            {
                case EquipmentKind.Compass: return "Brújula";
                case EquipmentKind.Flashlight: return "Linterna";
                case EquipmentKind.Detector: return "Detector";
                case EquipmentKind.Shovel: return "Pala";
                case EquipmentKind.Trowel: return "Minipala";
                case EquipmentKind.Pick: return "Pico";
                case EquipmentKind.Brush: return "Cepillo";
                case EquipmentKind.Pinpointer: return "Localizador";
                case EquipmentKind.Camera: return "Cámara";
                case EquipmentKind.WorkLight: return "Lámpara";
                default: return k.ToString();
            }
        }

        /// <summary>Herramienta que se lleva en la mano (se elige y queda activa). Las demas (brujula, linterna, lampara) se usan al pulsar su tecla.</summary>
        public static bool IsHandTool(EquipmentKind k) =>
            k == EquipmentKind.Detector || k == EquipmentKind.Shovel || k == EquipmentKind.Trowel || k == EquipmentKind.Pick
            || k == EquipmentKind.Brush || k == EquipmentKind.Pinpointer || k == EquipmentKind.Camera;

        public static bool IsAssignable(EquipmentKind k) => Array.IndexOf(Assignable, k) >= 0;

        public const float BatterySecondsPerTier = 600f;

        readonly Loadout _loadout;
        readonly EquipmentKind?[] _layout = new EquipmentKind?[SlotCount];
        readonly Dictionary<EquipmentKind, float> _durability = new Dictionary<EquipmentKind, float>();

        public event Action Changed;
        /// <summary>Indice de ranura activa, -1 = nada en la mano.</summary>
        public int ActiveSlot { get; private set; } = -1;
        public EquipmentKind? Active => ActiveSlot >= 0 ? _layout[ActiveSlot] : null;
        public bool LightOn { get; private set; }
        public float BatterySeconds { get; private set; }

        public ToolBelt(Loadout loadout)
        {
            _loadout = loadout ?? throw new ArgumentNullException(nameof(loadout));
            ResetLayout();
            BatterySeconds = BatteryCapacity();
        }

        // ---- Distribucion de las ranuras (la elige el jugador) ----
        public EquipmentKind? KindAt(int slot) => slot >= 0 && slot < SlotCount ? _layout[slot] : null;

        /// <summary>El explorador tiene (compro o recibio) esa herramienta.</summary>
        public bool Owns(EquipmentKind k) => _loadout.OwnedIdOfKind(k) != null;

        /// <summary>Tipo de cada ranura (null = vacia), en orden.</summary>
        public EquipmentKind?[] Layout() => (EquipmentKind?[])_layout.Clone();

        public int SlotOf(EquipmentKind k)
        {
            for (int i = 0; i < SlotCount; i++) if (_layout[i] == k) return i;
            return -1;
        }

        public void ResetLayout()
        {
            for (int i = 0; i < SlotCount; i++) _layout[i] = DefaultLayout[i];
            ActiveSlot = -1;
            Changed?.Invoke();
        }

        /// <summary>
        /// Pone una herramienta en una ranura (o la vacia con null). Solo se pueden poner las que se tienen. Una herramienta ocupa una sola
        /// ranura: si ya estaba en otra, intercambian lugares. La herramienta en mano se guarda si cambia de lugar.
        /// </summary>
        public bool Assign(int slot, EquipmentKind? kind)
        {
            if (slot < 0 || slot >= SlotCount) return false;
            if (kind.HasValue && (!IsAssignable(kind.Value) || _loadout.OwnedIdOfKind(kind.Value) == null)) return false;
            if (_layout[slot] == kind) return true;
            if (kind.HasValue)
            {
                int other = SlotOf(kind.Value);
                if (other >= 0) _layout[other] = _layout[slot];   // intercambio (o queda vacia si la ranura destino estaba vacia)
            }
            _layout[slot] = kind;
            ActiveSlot = -1;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Distribucion para el guardado: el tipo de cada ranura ("" = vacia).</summary>
        public string[] LayoutSnapshot()
        {
            var r = new string[SlotCount];
            for (int i = 0; i < SlotCount; i++) r[i] = _layout[i].HasValue ? _layout[i].Value.ToString() : "";
            return r;
        }

        /// <summary>Restaura la distribucion guardada; si falta o no es valida, queda la inicial. Sin tipos repetidos.</summary>
        public void RestoreLayout(IList<string> saved)
        {
            if (saved == null || saved.Count != SlotCount) { ResetLayout(); return; }
            var seen = new HashSet<EquipmentKind>();
            var layout = new EquipmentKind?[SlotCount];
            for (int i = 0; i < SlotCount; i++)
            {
                if (!string.IsNullOrEmpty(saved[i]) && Enum.TryParse(saved[i], out EquipmentKind k) && IsAssignable(k) && seen.Add(k)) layout[i] = k;
            }
            Array.Copy(layout, _layout, SlotCount);
            ActiveSlot = -1;
            Changed?.Invoke();
        }

        public static bool WearsOut(EquipmentKind k) => k == EquipmentKind.Shovel || k == EquipmentKind.Pick || k == EquipmentKind.Trowel;

        public float Durability(EquipmentKind k) => _durability.TryGetValue(k, out var d) ? d : 1f;

        public ToolAvailability AvailabilityOf(EquipmentKind k)
        {
            if (_loadout.OwnedIdOfKind(k) == null) return ToolAvailability.Locked;
            return WearsOut(k) && Durability(k) <= 0f ? ToolAvailability.Broken : ToolAvailability.Ready;
        }

        public ToolAvailability AvailabilityOfSlot(int slot)
        {
            if (slot < 0 || slot >= SlotCount) return ToolAvailability.Locked;
            return _layout[slot].HasValue ? AvailabilityOf(_layout[slot].Value) : ToolAvailability.Empty;
        }

        /// <summary>Selecciona una ranura (0..8). Equipa la pieza poseida; si es de las exclusivas (pala/pico, linterna) cambia a esa.</summary>
        public bool TrySelect(int slot)
        {
            if (AvailabilityOfSlot(slot) != ToolAvailability.Ready) return false;
            var kind = _layout[slot].Value;
            string id = _loadout.OwnedIdOfKind(kind);
            if (!_loadout.IsEquipped(id) && !_loadout.Equip(id)) return false;
            ActiveSlot = slot;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Guarda la herramienta (las manos libres).</summary>
        public void Holster() { if (ActiveSlot < 0) return; ActiveSlot = -1; Changed?.Invoke(); }

        /// <summary>Siguiente herramienta de mano disponible en la direccion dada (rueda del mouse); salta vacias, bloqueadas y las que no se llevan en la mano.</summary>
        public bool Cycle(int direction)
        {
            if (direction == 0) return false;
            int step = direction > 0 ? 1 : -1;
            int start = ActiveSlot < 0 ? (step > 0 ? -1 : SlotCount) : ActiveSlot;
            for (int i = 1; i <= SlotCount; i++)
            {
                int sl = ((start + step * i) % SlotCount + SlotCount) % SlotCount;
                if (sl != ActiveSlot && _layout[sl].HasValue && IsHandTool(_layout[sl].Value) && TrySelect(sl)) return true;
            }
            return false;
        }

        // ---- Desgaste y reparacion ----
        public static float WearFor(EquipmentKind k, SoilKind soil)
        {
            float w = soil == SoilKind.Soft ? 0.01f : (soil == SoilKind.Rocky ? 0.05f : 0.03f);
            return k == EquipmentKind.Trowel ? w * 2f : (k == EquipmentKind.Pick ? w * 0.6f : w);   // la minipala es fragil; el pico, resistente
        }

        public void WearFromDig(EquipmentKind k, SoilKind soil)
        {
            if (!WearsOut(k) || _loadout.OwnedIdOfKind(k) == null) return;
            float d = Math.Max(0f, Durability(k) - WearFor(k, soil));
            _durability[k] = d;
            if (d <= 0f && Active == k) ActiveSlot = -1;   // se rompe en la mano
            Changed?.Invoke();
        }

        /// <summary>Costo de reparar en el campamento: proporcional al daño y al precio de la herramienta (minimo 1 si hay daño).</summary>
        public int RepairCost(EquipmentKind k)
        {
            var def = DefaultEquipment.Get(_loadout.OwnedIdOfKind(k));
            float damage = 1f - Durability(k);
            if (def == null || damage <= 0f) return 0;
            return Math.Max(1, (int)Math.Round(def.Cost * 0.5f * damage));
        }

        /// <summary>Herramienta de excavar elegida en la mano (null si lleva otra cosa): la tecla 4/5/6 pide ESA herramienta.</summary>
        public DigTool? PreferredDigTool() => DigTechnique.ToolFor(Active);

        /// <summary>Estado de desgaste para el guardado: solo lo que no esta nuevo.</summary>
        public List<KeyValuePair<EquipmentKind, float>> DurabilitySnapshot() => new List<KeyValuePair<EquipmentKind, float>>(_durability);

        public void RestoreState(IEnumerable<KeyValuePair<EquipmentKind, float>> durability, float batterySeconds)
        {
            _durability.Clear();
            if (durability != null) foreach (var kv in durability) if (WearsOut(kv.Key)) _durability[kv.Key] = Math.Max(0f, Math.Min(1f, kv.Value));
            BatterySeconds = Math.Max(0f, Math.Min(BatteryCapacity(), batterySeconds < 0f ? BatteryCapacity() : batterySeconds));
            if (BatterySeconds <= 0f) LightOn = false;
            Changed?.Invoke();
        }

        public void Repair(EquipmentKind k) { if (_durability.Remove(k)) Changed?.Invoke(); }

        // ---- Linterna ----
        public float BatteryCapacity()
        {
            int tier = _loadout.TierOf(EquipmentKind.Flashlight);
            if (tier == 0) tier = DefaultEquipment.Get(_loadout.OwnedIdOfKind(EquipmentKind.Flashlight))?.Tier ?? 1;
            return BatterySecondsPerTier * tier;
        }

        public bool ToggleLight()
        {
            if (!_loadout.Has(EquipmentKind.Flashlight) || BatterySeconds <= 0f) { LightOn = false; return false; }
            LightOn = !LightOn;
            Changed?.Invoke();
            return LightOn;
        }

        /// <summary>Avanza el tiempo: la linterna encendida gasta bateria y se apaga sola al agotarse.</summary>
        public void Tick(float dt)
        {
            if (!LightOn || dt <= 0f) return;
            BatterySeconds = Math.Max(0f, BatterySeconds - dt);
            if (BatterySeconds <= 0f) { LightOn = false; Changed?.Invoke(); }
        }

        /// <summary>Recarga en el campamento. Si se mejoro la linterna, la capacidad sube.</summary>
        public void RechargeFull() { BatterySeconds = BatteryCapacity(); Changed?.Invoke(); }
    }
}
