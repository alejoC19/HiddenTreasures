using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using HuesoOxido.Collection;
using HuesoOxido.Core;
using HuesoOxido.Economy;
using HuesoOxido.Inventory;

namespace HuesoOxido.UI
{
    /// <summary>
    /// Mochila y baul del vehiculo como cuadricula de ranuras, al estilo de Minecraft: se levanta un objeto con un clic, se lo suelta en otra
    /// ranura (o intercambia con el que haya) y asi se ordena la mochila; clic derecho lo pasa al otro contenedor; soltarlo fuera del panel lo tira
    /// al suelo. La mochila tiene peso y ranuras limitados (se compran mas grandes en el mostrador, con nivel y dinero). Tab, E o Esc cierran.
    /// Arte: ranuras de Kenney (CC0), iconos de game-icons.net (CC BY 3.0).
    /// </summary>
    public sealed class InventoryView : MonoBehaviour
    {
        const int Columns = 6;
        const float Cell = 70f, Gap = 6f;

        InventoryModel _backpack;
        IInventoryActions _actions;
        IItemLookup _lookup;
        CollectionLog _collection;
        TradingService _trade;
        GameObject _root;
        RectTransform _packGrid, _trunkGrid;
        Text _packTitle, _packStats, _trunkTitle, _trunkHint, _detail, _message;
        RectTransform _packBar;
        Image _packBarBack;
        Image _heldIcon;
        string _held, _selected;
        float _messageUntil;
        bool _dirty, _open;

        public bool IsOpen => _open;

        public void Initialize(Transform canvas, InventoryModel backpack, IInventoryActions actions, IItemLookup lookup,
                               CollectionLog collection, TradingService trade)
        {
            _backpack = backpack; _actions = actions; _lookup = lookup; _collection = collection; _trade = trade;

            var dim = UiFactory.Panel(canvas, "InventoryView", new Color(0f, 0f, 0f, 0.6f));
            _root = dim.gameObject;
            UiFactory.Stretch(dim.rectTransform);
            var outside = _root.AddComponent<SlotCell>();                       // clic fuera del panel con un objeto en la mano = tirarlo
            outside.Clicked = b => { if (b == PointerEventData.InputButton.Left && _held != null) DropHeld(); };

            var panel = UiFactory.Panel(dim.transform, "Panel", UiFactory.PanelColor);
            UiFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 760f));
            panel.gameObject.AddComponent<SlotCell>();                          // el panel "come" los clics para que no cuenten como fuera

            var title = UiFactory.Label(panel.transform, "MOCHILA", 34, UiFactory.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -14f), new Vector2(400f, 48f));
            var hint = UiFactory.Label(panel.transform, "CLIC: LEVANTAR / SOLTAR   ·   CLIC DERECHO: PASAR AL OTRO LADO   ·   TAB / E / ESC: CERRAR", 15, UiFactory.Muted, TextAnchor.MiddleRight);
            UiFactory.Place(hint.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -22f), new Vector2(820f, 30f));
            hint.horizontalOverflow = HorizontalWrapMode.Overflow;

            // --- Mochila (izquierda)
            _packTitle = UiFactory.Label(panel.transform, "", 24, UiFactory.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Place(_packTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -70f), new Vector2(440f, 34f));
            _packBar = UiFactory.Bar(panel.transform, "PackBar", UiFactory.Accent, out _packBarBack);
            UiFactory.Place(_packBarBack.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -108f), new Vector2(438f, 16f));
            _packStats = UiFactory.Label(panel.transform, "", 17, UiFactory.Muted, TextAnchor.MiddleLeft);
            UiFactory.Place(_packStats.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -130f), new Vector2(440f, 26f));
            _packGrid = UiFactory.Rect("PackGrid", panel.transform);
            UiFactory.Place(_packGrid, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -166f), new Vector2(Columns * (Cell + Gap), 560f));

            // --- Baul (centro)
            _trunkTitle = UiFactory.Label(panel.transform, "", 24, UiFactory.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Place(_trunkTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(516f, -70f), new Vector2(440f, 34f));
            _trunkHint = UiFactory.Label(panel.transform, "", 17, UiFactory.Muted, TextAnchor.UpperLeft);
            UiFactory.Place(_trunkHint.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(516f, -108f), new Vector2(420f, 80f));
            _trunkGrid = UiFactory.Rect("TrunkGrid", panel.transform);
            UiFactory.Place(_trunkGrid, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(516f, -166f), new Vector2(Columns * (Cell + Gap), 560f));

            // --- Detalle (derecha)
            var detailPanel = UiFactory.Panel(panel.transform, "Detail", UiFactory.DarkPanel);
            UiFactory.Place(detailPanel.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -70f), new Vector2(290f, 650f));
            _detail = UiFactory.Label(detailPanel.transform, "", 18, UiFactory.TextColor);
            UiFactory.Stretch(_detail.rectTransform);
            _detail.rectTransform.offsetMin = new Vector2(16f, 12f); _detail.rectTransform.offsetMax = new Vector2(-16f, -12f);

            _message = UiFactory.Label(panel.transform, "", 20, UiFactory.Bad, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Place(_message.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(900f, 34f));

            // Icono del objeto que lleva el cursor
            _heldIcon = UiFactory.Panel(dim.transform, "Held", Color.white);
            UiFactory.Place(_heldIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Cell * 0.8f, Cell * 0.8f));
            _heldIcon.raycastTarget = false; _heldIcon.preserveAspect = true;
            _heldIcon.gameObject.SetActive(false);

            backpack.Changed += MarkDirty;
            actions.Trunk.Changed += MarkDirty;
            _collection.Changed += MarkDirty;
            _root.SetActive(false);
        }

        void OnDestroy()
        {
            if (_backpack != null) _backpack.Changed -= MarkDirty;
            if (_actions != null && _actions.Trunk != null) _actions.Trunk.Changed -= MarkDirty;
            if (_collection != null) _collection.Changed -= MarkDirty;
        }

        void MarkDirty() { _dirty = true; }

        public void Open() { _open = true; _held = null; _root.SetActive(true); _dirty = true; }
        public void Close() { _open = false; _held = null; _heldIcon.gameObject.SetActive(false); _root.SetActive(false); }

        void Update()
        {
            if (!_open) return;
            if (_dirty) { _dirty = false; Rebuild(); }
            // el objeto levantado sigue al cursor
            if (_held != null)
            {
                var mouse = Mouse.current;
                if (mouse != null)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_root.transform, mouse.position.ReadValue(), null, out var local);
                    _heldIcon.rectTransform.anchoredPosition = local + new Vector2(0f, 0f);
                }
            }
            if (_message.text.Length > 0 && Time.unscaledTime > _messageUntil) _message.text = "";
        }

        /// <summary>Solo para la herramienta de comprobacion en modo edicion (sin Update): reconstruye y, si se pide, pone un objeto en la mano.</summary>
        public void PreviewRefresh(string held = null)
        {
            _held = held; _dirty = false;
            Rebuild();
            if (held != null) _heldIcon.rectTransform.anchoredPosition = new Vector2(120f, -40f);
        }

        void Say(string text) { _message.text = text; _messageUntil = Time.unscaledTime + 2.5f; }

        // ------------------------------------------------------------------ dibujo

        void Rebuild()
        {
            UiFactory.Clear(_packGrid);
            UiFactory.Clear(_trunkGrid);
            bool near = _actions.TrunkReachable;
            var trunk = _actions.Trunk;

            _packTitle.text = _actions.BackpackName.ToUpperInvariant();
            UiFactory.SetBar(_packBar, _backpack.LoadFraction, _backpack.LoadFraction > 0.85f ? UiFactory.Bad : UiFactory.Accent);
            _packStats.text = _backpack.TotalWeight.ToString("0.0") + " / " + _backpack.CapacityKg.ToString("0.0") + " kg   ·   " + _backpack.Items.Count + " / " + _backpack.MaxSlots + " ranuras";
            BuildGrid(_packGrid, _backpack, _backpack.MaxSlots, true);

            _trunkTitle.text = "BAÚL DEL VEHÍCULO";
            if (near)
            {
                _trunkHint.text = trunk.TotalWeight.ToString("0.0") + " / " + trunk.CapacityKg.ToString("0.0") + " kg   ·   " + trunk.Items.Count + " / " + trunk.MaxSlots + " ranuras";
                BuildGrid(_trunkGrid, trunk, trunk.MaxSlots, false);
            }
            else _trunkHint.text = "Acercate al vehículo para guardar o tomar objetos.";

            if (_held != null && _backpack.Find(_held) == null && trunk.Find(_held) == null) _held = null;
            RefreshHeld();
            RefreshDetail();
        }

        void RefreshHeld()
        {
            var item = _held != null ? (_backpack.Find(_held) ?? _actions.Trunk.Find(_held)) : null;
            if (item == null) { _heldIcon.gameObject.SetActive(false); return; }
            _heldIcon.sprite = UiSkin.Icon(ToolIcons.OfItem(item.DefinitionId));
            _heldIcon.color = new Color(1f, 1f, 1f, 0.95f);
            _heldIcon.gameObject.SetActive(_heldIcon.sprite != null);
            _heldIcon.transform.SetAsLastSibling();
        }

        void BuildGrid(RectTransform grid, InventoryModel model, int slots, bool isPack)
        {
            for (int i = 0; i < slots; i++)
            {
                int idx = i;
                var item = i < model.Items.Count ? model.Items[i] : null;
                var cell = UiFactory.Panel(grid, "Slot" + i, Color.white);
                cell.sprite = UiSkin.Get("Kit/square_grey");
                int col = i % Columns, row = i / Columns;
                UiFactory.Place(cell.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(col * (Cell + Gap), -row * (Cell + Gap)), new Vector2(Cell, Cell));

                bool isHeld = item != null && item.Uid == _held;
                bool isSelected = item != null && item.Uid == _selected;
                if (item == null) cell.color = new Color(0.55f, 0.58f, 0.52f, 0.55f);
                else
                {
                    _lookup.TryGet(item.DefinitionId, out var info);
                    var rc = info != null ? RarityStyle.ColorOf(info.Rarity) : Color.white;
                    cell.color = Color.Lerp(Color.white, rc, 0.55f);
                    if (isSelected) cell.sprite = UiSkin.Get("Kit/square_yellow");
                    var icon = UiFactory.Panel(cell.transform, "Icon", new Color(0.13f, 0.11f, 0.09f, isHeld ? 0.35f : 1f));
                    icon.sprite = UiSkin.Icon(ToolIcons.OfItem(item.DefinitionId));
                    UiFactory.Region(icon.rectTransform, 0.16f, 0.16f, 0.84f, 0.84f);
                    icon.preserveAspect = true; icon.raycastTarget = false;
                }
                var sc = cell.gameObject.AddComponent<SlotCell>();
                sc.Clicked = b => OnCellClick(b, model, idx, isPack);
                sc.Entered = () => { if (item != null && _selected != item.Uid) { _selected = item.Uid; RefreshDetail(); } };
            }
        }

        // ------------------------------------------------------------------ interaccion

        void OnCellClick(PointerEventData.InputButton button, InventoryModel model, int index, bool isPack)
        {
            var item = index < model.Items.Count ? model.Items[index] : null;
            bool near = _actions.TrunkReachable;
            if (button == PointerEventData.InputButton.Right)
            {
                // pasar rapido al otro lado (mochila <-> baul)
                if (item == null) return;
                if (!near) { Say("Acercate al vehículo para usar el baúl"); return; }
                MoveAcross(item.Uid, isPack);
                return;
            }
            if (button != PointerEventData.InputButton.Left) return;

            if (_held == null)
            {
                if (item != null) { _held = item.Uid; _selected = item.Uid; _dirty = true; }
                return;
            }
            // Hay un objeto en la mano: soltarlo, intercambiarlo o pasarlo al otro contenedor
            var src = _backpack.Find(_held) != null ? _backpack : _actions.Trunk;
            if (src == model)
            {
                if (item != null && item.Uid != _held) model.Swap(_held, item.Uid);
                else model.MoveToIndex(_held, index);
                _held = null; _dirty = true;
                return;
            }
            string uid = _held;
            if (item != null) { Say("Soltalo en una ranura libre"); return; }
            if (src == _backpack) _actions.MoveToTrunk(uid); else _actions.TakeFromTrunk(uid);
            if (model.Find(uid) == null) { Say(model == _backpack ? "No entra: peso o ranuras de la mochila" : "No entra en el baúl"); return; }
            model.MoveToIndex(uid, index);
            _held = null; _dirty = true;
        }

        void MoveAcross(string uid, bool fromPack)
        {
            if (fromPack) _actions.MoveToTrunk(uid); else _actions.TakeFromTrunk(uid);
            bool moved = fromPack ? _actions.Trunk.Find(uid) != null : _backpack.Find(uid) != null;
            if (!moved) Say(fromPack ? "No entra en el baúl" : "No entra: peso o ranuras de la mochila");
            _held = null; _dirty = true;
        }

        void DropHeld()
        {
            var uid = _held; _held = null;
            if (uid != null && _backpack.Find(uid) != null) _actions.Drop(uid);
            else if (uid != null) Say("Pasalo a la mochila para tirarlo");
            _dirty = true;
        }

        void RefreshDetail()
        {
            var item = _selected != null ? (_backpack.Find(_selected) ?? _actions.Trunk.Find(_selected)) : null;
            if (item == null || !_lookup.TryGet(item.DefinitionId, out var info))
            {
                _detail.text = "<color=#" + UiFactory.Hex(UiFactory.Muted) + ">Pasá el mouse sobre un objeto para ver su detalle.\n\nCada mochila aguanta un peso y una cantidad de objetos: en el mostrador del campamento comprás una más grande cuando tengas el nivel y el dinero.</color>";
                return;
            }
            var sb = new StringBuilder();
            sb.AppendLine("<b><size=24><color=#" + UiFactory.Hex(RarityStyle.ColorOf(info.Rarity)) + ">" + info.DisplayName + "</color></size></b>");
            sb.AppendLine(RarityStyle.NameOf(info.Rarity) + " · " + RarityStyle.NameOf(info.Category));
            sb.AppendLine();
            sb.AppendLine(info.Description);
            sb.AppendLine();
            sb.AppendLine("Peso: " + info.WeightKg.ToString("0.0#") + " kg");
            sb.AppendLine("Estado: " + Mathf.RoundToInt(item.Condition * 100f) + "%");
            sb.AppendLine("Valor estimado: $" + _trade.PriceOf(item));
            int times = _collection.TimesFound(info.Id);
            if (times > 1) sb.AppendLine("Encontrados: " + times + (_collection.IsDisplayed(info.Id) ? "  (duplicado)" : ""));
            sb.AppendLine();
            sb.AppendLine("<color=#" + UiFactory.Hex(info.IsFiction ? UiFactory.Accent : UiFactory.Muted) + ">"
                          + (info.IsFiction ? "FICCIÓN: " : "Fuente: ") + info.SourceNote + "</color>");
            _detail.text = sb.ToString();
        }
    }
}
