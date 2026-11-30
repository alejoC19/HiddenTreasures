using System;
using UnityEngine;
using HuesoOxido.Core;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Maneja la barra de herramientas con el teclado: 2 enciende/apaga la linterna, 3 a 9 eligen herramienta, la rueda del mouse las recorre.
    /// (La tecla 1, la brujula, la maneja <c>WatchCompassView</c>.) Ademas gasta la bateria de la linterna, la recarga en el campamento
    /// y la hace brillar como un foco pegado a la camara. La logica esta en <see cref="ToolBelt"/>; esto solo la conecta al juego.
    /// </summary>
    public sealed class ToolBeltController : MonoBehaviour
    {
        static string[] Names => ToolBelt.SlotNames;

        /// <summary>Personaje: se le dice que herramienta de excavar lleva en la mano.</summary>
        public Player.PlaceholderCharacter Character { get; set; }
        DigTool? _lastHeld;

        GameInput _input;
        ToolBelt _belt;
        Loadout _loadout;
        Action<string> _toast;
        Func<bool> _onFoot, _inCamp;
        Light _light;
        EquipmentKind? _lastActive;
        bool _warnedLow, _wasOn;

        public void Initialize(GameInput input, ToolBelt belt, Loadout loadout, Transform cameraTransform, Action<string> toast, Func<bool> onFoot, Func<bool> inCamp)
        {
            _input = input; _belt = belt; _loadout = loadout; _toast = toast; _onFoot = onFoot; _inCamp = inCamp;
            var go = new GameObject("Flashlight");
            go.transform.SetParent(cameraTransform, false);
            go.transform.localPosition = new Vector3(0.12f, -0.1f, 0.15f);
            _light = go.AddComponent<Light>();
            _light.type = LightType.Spot; _light.spotAngle = 62f; _light.innerSpotAngle = 28f;
            _light.color = new Color(1f, 0.96f, 0.84f); _light.shadows = LightShadows.None;
            _light.enabled = false;
            _lastActive = _belt.Active;
        }

        void Update()
        {
            if (_input == null || _belt == null) return;
            if (!_input.UiMode)
            {
                int slot = _input.HotbarSlotPressed;
                if (slot == 1) ToggleLight();
                else if (slot >= 2 && _onFoot()) Select(slot);
                int scroll = _input.ToolScroll;
                if (scroll != 0 && _onFoot()) CycleHand(scroll);

                _belt.Tick(Time.deltaTime);
                if (_inCamp() && _belt.BatterySeconds < _belt.BatteryCapacity() - 1f)
                {
                    _belt.RechargeFull(); _warnedLow = false;
                    _toast("Linterna recargada en el campamento");
                }
            }
            Watch();
            ApplyLight();
            if (Character != null)
            {
                var held = DigTechnique.ToolFor(_belt.Active);
                if (held != _lastHeld) { _lastHeld = held; Character.HeldTool = held; if (held.HasValue) Character.SetDigTool(held.Value); }
            }
        }

        void Select(int slot)
        {
            var kind = ToolBelt.Slots[slot];
            switch (_belt.AvailabilityOfSlot(slot))
            {
                case ToolAvailability.Locked: _toast("No tenés " + Names[slot].ToLowerInvariant() + " (se compra en el mostrador del campamento)"); return;
                case ToolAvailability.Broken: _toast(Names[slot] + " rota: repará en el mostrador del campamento"); return;
            }
            if (_belt.ActiveSlot == slot) { _belt.Holster(); _toast("Manos libres"); return; }   // pulsar la misma tecla guarda la herramienta
            if (_belt.TrySelect(slot)) _toast(Names[slot] + " en mano");
        }

        void CycleHand(int dir)
        {
            for (int i = 0; i < ToolBelt.Slots.Length; i++)
            {
                if (!_belt.Cycle(dir)) return;
                if (_belt.ActiveSlot >= 2) { _toast(Names[_belt.ActiveSlot] + " en mano"); return; }
            }
        }

        void ToggleLight()
        {
            if (!_loadout.Has(EquipmentKind.Flashlight)) { _toast("No tenés linterna"); return; }
            if (_belt.BatterySeconds <= 0f) { _toast("La linterna no tiene batería: se recarga en el campamento"); return; }
            _toast(_belt.ToggleLight() ? "Linterna encendida" : "Linterna apagada");
        }

        /// <summary>Avisos de lo que pasa solo: bateria baja, linterna agotada, herramienta rota.</summary>
        void Watch()
        {
            if (_belt.LightOn && _belt.BatterySeconds < 60f && !_warnedLow) { _warnedLow = true; _toast("La linterna tiene poca batería"); }
            if (_belt.BatterySeconds > 90f) _warnedLow = false;
            if (_wasOn && !_belt.LightOn && _belt.BatterySeconds <= 0f) _toast("Linterna sin batería");
            _wasOn = _belt.LightOn;
            var now = _belt.Active;
            if (_lastActive.HasValue && !now.HasValue && ToolBelt.WearsOut(_lastActive.Value) && _belt.AvailabilityOf(_lastActive.Value) == ToolAvailability.Broken)
                _toast("Se rompió: " + Names[Array.IndexOf(ToolBelt.Slots, _lastActive.Value)].ToLowerInvariant() + ". Repará en el mostrador");
            _lastActive = now;
        }

        void ApplyLight()
        {
            bool on = _belt.LightOn && _loadout.Has(EquipmentKind.Flashlight);
            _light.enabled = on;
            if (!on) return;
            int tier = Mathf.Max(1, _loadout.TierOf(EquipmentKind.Flashlight));
            _light.range = tier >= 2 ? 34f : 24f;
            float intensity = tier >= 2 ? 8f : 5.5f;
            if (_belt.BatterySeconds < 45f) intensity *= 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 37f));   // parpadea al final
            _light.intensity = intensity;
        }
    }
}
