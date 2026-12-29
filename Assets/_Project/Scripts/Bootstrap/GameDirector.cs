using System;
using System.Collections.Generic;
using UnityEngine;
using HuesoOxido.Collection;
using HuesoOxido.Detection;
using HuesoOxido.Discovery;
using HuesoOxido.Materials;
using HuesoOxido.Digging;
using HuesoOxido.Economy;
using HuesoOxido.Interaction;
using HuesoOxido.Inventory;
using HuesoOxido.SaveSystem;
using HuesoOxido.UI;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Reglas de la partida que cruzan sistemas: hallazgos, desmayo, dormir, combustible, mejoras, guardado.
    /// Conecta eventos de los sistemas entre si; ningun sistema conoce a otro.
    /// </summary>
    public sealed class GameDirector : MonoBehaviour
    {
        GameContext _c;
        GameServices _s;
        readonly List<WorldPickup> _pickups = new List<WorldPickup>();
        readonly Dictionary<string, bool> _initialHints = new Dictionary<string, bool>();
        readonly System.Random _rng = new System.Random(Environment.TickCount);
        Material _dirt;
        Vector3 _faintSpot;
        bool _faintMarkerActive;
        bool _wasInCamp = true;
        float _lastAutosave;
        /// <summary>Sitios excavados en otros ecosistemas: se conservan en el guardado aunque este mundo no los contenga.</summary>
        readonly HashSet<string> _otherSites = new HashSet<string>();
        FindCardData _pendingCard;
        int _worldSeed = 1337;
        /// <summary>true si este mundo ya se jugo o se cargo una partida: una partida nueva necesita regenerarlo con otra semilla de sitios.</summary>
        bool _worldDirty;
        int _leadDay = -1;
        SalvageLibrary _salvage;
        public void SetWorldSeed(int seed) { _worldSeed = seed; }

        public IInventoryActions InventoryActions { get; private set; }
        public ISessionActions Session { get; private set; }
        public IMenuActions Menu { get; private set; }

        // ---------- Montaje ----------
        public void Prepare(GameContext ctx)
        {
            _c = ctx; _s = ctx.Services;
            InventoryActions = new InventoryActionsImpl(this);
            Session = new SessionActionsImpl(this);
            Menu = new MenuActionsImpl(this);
        }

        public void Begin()
        {
            _dirt = MaterialUtil.Lit(new Color(0.3f, 0.21f, 0.12f), 0.05f);
            foreach (var site in _c.World.Sites.Sites) _initialHints[site.SiteId] = site.HasHint;

            _c.Dig.FragmentsRecovered += (piece, found) =>
            {
                _s.Fragments.Record(piece.Uid, found);
                var set = _s.Fragments.Get(piece.Uid);
                if (set != null && !set.Complete) _s.Notifier.Post("Pieza rota: recuperaste " + set.Found + " de " + set.Count + " trozos. Excavar con más cuidado salva más.");
            };
            _c.Dig.FindUnearthed += OnFound;
            _c.Dig.Stroke += _ => _s.Tutorial.Report(TutorialStep.Dig);
            _c.Dig.FindUnearthed += (_, __) => _s.Tutorial.Report(TutorialStep.Find);
            _s.Trade.Sold += (_, __) => _s.Tutorial.Report(TutorialStep.Sell);
            _tutorialLast = _c.Player != null ? _c.Player.transform.position : Vector3.zero;
            _c.Dig.FindUnearthed += (_, item) => { if (!SiteLoot.IsJunkId(item.DefinitionId)) _c.PlayerState.Machine.NotifyFind(); };
            AddRelicMarkers();
            // La tarjeta de hallazgo aparece al terminar de limpiar la pieza (tras recoger y cepillar).
            _c.PlayerState.Machine.Changed += (from, to) =>
            {
                if (from == PlayerAction.Cleaning && _pendingCard != null) { _c.FindCard.Show(_pendingCard); _pendingCard = null; }
            };
            _s.Quests.Completed += OnQuestCompleted;
            _s.Pack.Changed += ApplyUpgrades;
            _s.Progress.LevelUp += OnLevelUp;
            _s.Progress.LevelReached += OnLevelReached;
            _s.Home.Changed += () => { var hv = _c.World.HomeRoot != null ? _c.World.HomeRoot.GetComponent<HomeVisual>() : null; if (hv != null) hv.Show(_s.Home.Stage); ApplyHomeInterior(); };
            _s.Trade.Sold += OnSold;
            if (!_s.Quests.HasQuest) _s.Quests.Start(QuestManager.RelicHunt());
            // La tierra que sale y el pozo los maneja GroundMarks (particulas con la foto de suelo); ya no hay cubitos.
            _c.Services.Energy.Exhausted += OnExhausted;
            _c.EnergyComp.HardLanding += loss => _s.Notifier.Post("Caída fuerte: perdiste " + Mathf.RoundToInt(loss) + " de energía");
            _s.Upgrades.Changed += ApplyUpgrades;
            _c.Vehicle.DriverChanged += driving =>
            {
                if (driving) _s.Notifier.Post("V: cambiar la cámara (cabina / exterior)");
                _c.Sensor.enabled = !driving;
                _c.Detector.DetectorEnabled = !driving;
            };

            WireInteractables();
            ApplyHomeInterior();
            _c.Map.AddMarker(new MapMarker
            {
                Label = "Objetos caídos", Color = new Color(1f, 0.4f, 0.3f), Position = () => _faintSpot,
                Visible = () => _faintMarkerActive && _pickups.Exists(p => p != null),
            });

            _c.Save.Register(new SaveParticipant(this));
            _c.Save.Message += _s.Notifier.Post;
            ApplyUpgrades();
            _salvage = SalvageLibrary.Default(_s.MaterialCatalog);
            _s.Leads.LeadUnlockedEvent += id => _s.Notifier.Post("Nueva pista en tu libreta: " + LeadTitle(id));
            _s.Leads.ZoneOpened += id => _s.Notifier.Post("Nueva zona de exploración abierta.");
            float lastCond = _s.VehicleState.Value;
            _s.VehicleState.Changed += () =>
            {
                float v = _s.VehicleState.Value;
                if (v < lastCond && ((lastCond > 0.55f && v <= 0.55f) || (lastCond > 0.25f && v <= 0.25f)))
                    _s.Notifier.Post("La camioneta quedó " + _s.VehicleState.Label + ": se repara en el mostrador.");
                lastCond = v;
            };

            var mode = BiomeSelection.ConsumeMode();
            if (mode == StartMode.Continue && _c.Save.Load())
            {
                _c.Ui.CloseAll();
                _c.Save.Save();   // fija el ecosistema actual en el guardado
                _s.Notifier.Post("Llegaste a " + _c.World.Biome.Name + ".");
            }
            else if (mode == StartMode.NewGame) { NewGame(); _c.Ui.CloseAll(); }
            else _c.Ui.OpenMainMenu();
            _lastAutosave = Time.time;
        }

        /// <summary>Viaja a otro ecosistema: guarda, regenera el mundo con su perfil y retoma la partida en su campamento.</summary>
        public void TravelTo(string biomeId)
        {
            var target = Biomes.ById(biomeId);
            if (target == _c.World.Biome) { _s.Notifier.Post("Ya estás en " + target.Name + "."); return; }
            if (!target.IsDefault && !_s.Permits.Owns(target.PermitId)) { _s.Notifier.Post("Te falta el permiso: " + target.Name); return; }
            if (_c.Vehicle.HasDriver) _c.Vehicle.ExitVehicle();
            _c.Save.Save();
            BiomeSelection.SwitchTo(target.Id, StartMode.Continue);
        }

        void WireInteractables()
        {
            var w = _c.World;
            Add(w.ShopPoint, () => "Mostrador: vender, equipo, permisos y viajes", _ => _c.Ui.OpenShop());
            Add(w.MuseumPoint, () => "Museo del campamento", _ => _c.Ui.OpenMuseum());
            Add(w.TentPoint, () => "Cama: dormir hasta la mañana (guarda la partida)", _ => Sleep());
            Add(w.TablePoint, () => _s.Progress.PendingLevels > 0 ? "Mesa de trabajo: ¡tenés un nivel para subir!" : "Mesa de trabajo: nivel, mochilas y la casa", _ => _c.Ui.OpenTable());
            Add(w.DoorOutPoint, () => "Entrar a la casilla", _ => PassDoor(true));
            Add(w.BedInPoint, () => "Cama: dormir hasta la mañana (guarda la partida)", _ => Sleep());
            Add(w.ShopInPoint, () => "Mesa: vender, equipo, permisos y viajes", _ => _c.Ui.OpenShop());
            Add(w.DoorInPoint, () => "Salir de la casilla", _ => PassDoor(false));
            Add(w.FuelPoint, () => "Cargar combustible ($" + FuelPurchase.CostToFill(_s.Fuel) + " para llenar)", _ => BuyFuel());

            var display = new GameObject("Display").transform;
            display.SetParent(w.MuseumPoint.parent, false);
            display.localPosition = new Vector3(0f, 0f, 0.8f);
            var items = new List<IItemInfo>();
            foreach (var d in _s.Catalog.Items) items.Add(d);
            display.gameObject.AddComponent<MuseumDisplay>().Initialize(_s.Collection, items);

            var trunk = new GameObject("TrunkTrigger");
            trunk.transform.SetParent(_c.Vehicle.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.0f, -2.3f);
            var box = trunk.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2.2f, 1.6f, 1.2f);
            Add(trunk.transform, () => "Baúl: guardar la mochila (" + _s.Backpack.Items.Count + " objetos)", _ => DepositAll());
            WireWoodLogs();
        }

        /// <summary>Los troncos caidos del mundo dan madera recuperable (se juntan una vez y vuelven a tener a los pocos dias).</summary>
        void WireWoodLogs()
        {
            foreach (var log in UnityEngine.Object.FindObjectsByType<WoodLog>(FindObjectsSortMode.None))
            {
                string id = log.Id;
                Add(log.transform, () => _s.Wood.Available(id, _s.Clock.Day) ? "Juntar madera (" + _s.Wood.Peek(id, _s.Clock.Day) + ")" : "Ya no queda madera útil", _ =>
                {
                    int got = _s.Wood.Gather(id, _s.Clock.Day, _s.Materials.Personal);
                    _s.Notifier.Post(got > 0 ? "Juntaste " + got + " de madera recuperable." : "No llevás más peso: dejá cosas en el campamento.");
                });
            }
        }

        void Add(Transform t, Func<string> prompt, Action<GameObject> action)
            => t.gameObject.AddComponent<ActionInteractable>().ConfigureDynamic(prompt, action);

        // ---------- Reglas ----------
        void OnFound(BuriedSite site, ItemInstance item)
        {
            _worldDirty = true;
            RegisterInCodex(site, item);
            if (SiteLoot.IsJunkId(item.DefinitionId))
            {
                // Chatarra: ya no se tira. Si tiene utilidad se desarma a mano (poco y de calidad pobre) y suma materiales; si no, se anota y se deja.
                string jn = JunkItems.NameOf(item.DefinitionId) ?? "metal viejo";
                if (_salvage.TryGet(item.DefinitionId, out var prof))
                {
                    var got = new List<string>();
                    foreach (var g in SalvageRules.Preview(prof, item, SalvageMethod.ByHand))
                    {
                        int ok = _s.Materials.Personal.Add(g.material, g.grade, g.amount);
                        if (ok > 0 && _s.MaterialCatalog.TryGet(g.material, out var md)) got.Add(md.Name + " ×" + ok);
                    }
                    _s.Notifier.Post(got.Count > 0 ? "Chatarra: " + jn + " · recuperaste " + string.Join(", ", got) : "Chatarra: " + jn + " (sin nada aprovechable o sin espacio).");
                }
                else _s.Notifier.Post("Solo chatarra: " + jn + ". Anotada en tu libreta.");
                return;
            }
            var res = _s.Collection.RegisterFind(item.DefinitionId);
            _s.Catalog.TryGet(item.DefinitionId, out var info);
            _s.Progress.Add(PlayerProgress.XpForFind(info != null ? info.Rarity : Rarity.Common, !res.IsDuplicate, item.DefinitionId != null && item.DefinitionId.StartsWith(QuestManager.RelicPrefix, StringComparison.Ordinal)));
            string name = info != null ? info.DisplayName : item.DefinitionId;
            string color = info != null ? UiFactory.Hex(RarityStyle.ColorOf(info.Rarity)) : "ffffff";
            string rarity = info != null ? RarityStyle.NameOf(info.Rarity) : "";
            string tail = res.IsDuplicate ? "duplicado" : "¡nueva en tu colección!";
            bool isRelic = item.DefinitionId != null && item.DefinitionId.StartsWith(QuestManager.RelicPrefix, StringComparison.Ordinal);
            FindReveal.Spawn(site.transform.position, info != null ? info.Rarity : Rarity.Common, isRelic, item.DefinitionId, _c.Player.transform);
            if (info != null) _pendingCard = FindPresentation.BuildCard(info, _s.Trade.PriceOf(item), !res.IsDuplicate);
            string msg = "¡Hallazgo! <color=#" + color + ">" + name + "</color> (" + rarity + ") · " + tail;

            if (_s.Quests.ReportFind(item.DefinitionId) && !_s.Quests.IsCompleted)
                _s.Notifier.Post("Misión: " + _s.Quests.ProgressText);

            if (_s.Backpack.TryAdd(item)) _s.Notifier.Post(msg);
            else
            {
                SpawnPickup(item, GroundNear(_c.Player.transform.position + _c.Player.transform.forward * 1.1f));
                _s.Notifier.Post(msg);
                _s.Notifier.Post("Mochila llena: la pieza quedó en el suelo.");
            }
        }

        void RegisterInCodex(BuriedSite site, ItemInstance item)
        {
            _s.Catalog.TryGet(item.DefinitionId, out var info);
            var tier = SiteLoot.IsJunkId(item.DefinitionId) ? DiscoveryTier.Junk : info != null ? TierMap.FromRarity(info.Rarity) : DiscoveryTier.Common;
            _s.Codex.Register(new CodexFind { Uid = item.Uid, ItemId = item.DefinitionId, Territory = "forest_ruins", SiteId = site.SiteId, Depth = site.DepthMeters, Day = _s.Clock.Day, Finder = "player", Tier = tier });
        }

        string LeadTitle(string id) => LeadCatalog.Default().TryGet(id, out var l) ? l.Title : id;

        /// <summary>Marca en el mapa cada reliquia ya desenterrada (las que faltan no se revelan).</summary>
        void AddRelicMarkers()
        {
            foreach (var site in _c.World.Sites.Sites)
            {
                if (site.ItemId == null || !site.ItemId.StartsWith(QuestManager.RelicPrefix, StringComparison.Ordinal)) continue;
                var captured = site;
                _c.Map.AddMarker(new MapMarker
                {
                    Label = "Reliquia hallada", Color = new Color(1f, 0.82f, 0.25f),
                    Position = () => captured.transform.position,
                    Visible = () => captured.Excavated,
                });
            }
        }

        /// <summary>Al vender: aviso con el total y guardado automatico (el dinero y el inventario quedan a salvo).</summary>
        void OnSold(int total, int count)
        {
            _s.Progress.Add(PlayerProgress.XpForSale(total));
            _s.Notifier.Post("Vendiste " + count + (count == 1 ? " objeto" : " objetos") + " por <color=#" + UiFactory.Hex(UiFactory.Accent) + ">$" + total + "</color>");
            _c.Save.Save();
            _lastAutosave = Time.time;
        }

        void OnLevelReached(int level)
        {
            _s.Notifier.Post("<color=#" + UiFactory.Hex(UiFactory.Good) + ">Nivel " + level + " alcanzado.</color> Pasá por la mesa de la casilla para subirlo.");
        }

        void OnLevelUp(int level)
        {
            string unlock = "";
            foreach (var t in Backpacks.All) if (t.MinLevel == level) unlock = "  Ya podés comprar: " + t.Name;
            _s.Notifier.Post("<color=#" + UiFactory.Hex(UiFactory.Good) + ">¡Subiste al nivel " + level + "!</color>" + unlock);
        }

        void OnQuestCompleted(QuestDefinition quest)
        {
            _s.Progress.Add(150);
            _s.Wallet.Add(quest.RewardMoney);
            _s.Notifier.Post("<color=#" + UiFactory.Hex(UiFactory.Good) + ">¡Misión cumplida!</color> " + quest.Title + " · recompensa $" + quest.RewardMoney);
        }

        void OnExhausted()
        {
            if (_c.Vehicle.HasDriver) _c.Vehicle.ExitVehicle();
            _c.Ui.CloseAll();
            _c.Ui.Blink();
            _faintSpot = _c.Player.transform.position;
            var lost = _s.Backpack.RemoveRandomFraction(0.4f, _rng);
            foreach (var it in lost)
            {
                var offset = new Vector3((float)(_rng.NextDouble() - 0.5) * 4f, 0f, (float)(_rng.NextDouble() - 0.5) * 4f);
                SpawnPickup(it, GroundNear(_faintSpot + offset));
            }
            _faintMarkerActive = lost.Count > 0;
            _c.Motor.Teleport(_c.World.PlayerSpawn, 200f);
            _s.Clock.SkipTo(7f);
            _s.Energy.Set(_s.Energy.Max * 0.5f);
            _s.Notifier.Post("Te desmayaste de agotamiento y despertaste en el campamento.");
            if (lost.Count > 0) _s.Notifier.Post("Se te cayeron " + lost.Count + " objetos: quedaron donde caíste (marcados en el mapa).");
        }

        float _doorUntil;
        Vector3 _tutorialLast; float _tutorialWalked;

        void TutorialUpdate()
        {
            var t = _s.Tutorial;
            if (!t.Active || _c.Player == null) return;
            Vector3 p = _c.Player.transform.position; Vector3 d = p - _tutorialLast; d.y = 0f; _tutorialLast = p;
            if (d.magnitude < 3f) _tutorialWalked += d.magnitude;
            if (_tutorialWalked >= 8f) t.Report(TutorialStep.Move);
            if (_s.Belt.Active == EquipmentKind.Detector) t.Report(TutorialStep.Detector);
            if (_c.Ui != null && _c.Ui.InventoryOpen) t.Report(TutorialStep.Backpack);
        }

        /// <summary>Casilla: puerta, cama y mostrador adentro. Cabañas (sin interior): cama y mostrador quedan afuera como antes.</summary>
        void ApplyHomeInterior()
        {
            var w = _c.World; bool caravan = _s.Home.Stage == 0;
            void Set(Transform t, bool on) { if (t != null) t.gameObject.SetActive(on); }
            Set(w.DoorOutPoint, caravan); Set(w.DoorInPoint, caravan); Set(w.BedInPoint, caravan); Set(w.ShopInPoint, caravan);
            Set(w.TentPoint, !caravan); Set(w.ShopPoint, !caravan);
        }

        /// <summary>Entrar o salir de la casilla: fundido cortito y el jugador pasa al otro lado, sin pantalla de carga (como subir a la camioneta).</summary>
        void PassDoor(bool enter)
        {
            if (Time.unscaledTime < _doorUntil) return;
            if (enter) _s.Tutorial.Report(TutorialStep.Door);
            _doorUntil = Time.unscaledTime + 0.7f;
            var w = _c.World;
            _c.Ui.Blink(0.45f, () =>
            {
                _c.Motor.Teleport(enter ? w.HomeEntry : w.HomeExit, enter ? w.HomeEntryYaw : w.HomeExitYaw);
                _c.Look.SetRotation(enter ? w.HomeEntryYaw : w.HomeExitYaw, 4f);
            });
        }

        void Sleep()
        {
            _c.Ui.Blink();
            _s.Clock.SkipTo(6.5f);
            _s.Energy.RestoreFull();
            _s.Weather.Set(WeatherKind.Cloudy);
            _c.Save.Save();
            _lastAutosave = Time.time;
            _s.Notifier.Post("Dormiste hasta la mañana. Energía restaurada.");
        }

        void BuyFuel()
        {
            var (liters, cost) = FuelPurchase.Buy(_s.Fuel, _s.Wallet);
            if (liters > 0f) _s.Notifier.Post("Cargaste " + Mathf.RoundToInt(liters) + " L de combustible por $" + cost);
            else _s.Notifier.Post(_s.Fuel.Fraction > 0.99f ? "El tanque ya está lleno." : "No te alcanza el dinero para combustible.");
        }

        void DepositAll()
        {
            int moved = _s.Backpack.TransferAllTo(_s.Trunk);
            if (moved > 0) _s.Notifier.Post("Guardaste " + moved + " objeto(s) en el baúl.");
            else _s.Notifier.Post(_s.Backpack.Items.Count == 0 ? "La mochila está vacía." : "No hay lugar en el baúl.");
        }

        void ApplyUpgrades()
        {
            var u = _s.Upgrades;
            _s.Pack.SetLegacyBonus(u.Bonus(UpgradeKind.BackpackCapacity));       // lo comprado como "mochila reforzada" en guardados viejos
            _s.Backpack.SetCapacity(_s.Pack.CapacityKg);
            _s.Backpack.SetMaxSlots(_s.Pack.Slots);
            _s.Trunk.SetCapacity(GameServices.BaseTrunkKg + u.Bonus(UpgradeKind.TrunkCapacity));
            _c.Detector.SetRangeBonus(u.Bonus(UpgradeKind.DetectorRange));
            _s.Energy.SetMax(GameServices.BaseEnergy + u.Bonus(UpgradeKind.EnergyMax));
            _s.Fuel.SetCapacity(GameServices.BaseFuel + u.Bonus(UpgradeKind.FuelTank));
        }

        // ---------- Suelo y pickups ----------
        Vector3 GroundNear(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out var hit, 12f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
            return p;
        }

        void SpawnPickup(ItemInstance item, Vector3 position)
        {
            var p = WorldPickup.Spawn(item, position + Vector3.up * 0.25f, _s.Catalog, _s.Backpack, null, _s.Notifier.Post);
            _pickups.Add(p);
        }

        void ClearPickups()
        {
            foreach (var p in _pickups) if (p != null) Destroy(p.gameObject);
            _pickups.Clear();
        }

        // ---------- Actualizacion ----------
        void Update()
        {
            TutorialUpdate();
            if (_c == null) return;
            if (_s.Clock.Day != _leadDay) { _leadDay = _s.Clock.Day; _s.Leads.Advance(_leadDay); }
            if (_c.Ui.MenuMode == MenuView.Mode.Main)
            {
                // Camara lenta alrededor del campamento detras del menu principal.
                _c.Look.SetRotation(_c.Look.Yaw + 7f * Time.unscaledDeltaTime, 14f);
                _c.Rig.SetMode(ViewMode.ThirdPerson);
                return;
            }
            if (_c.Input.SavePressed && !_c.Input.UiMode) _c.Save.Save();

            bool inCamp = (_c.Player.transform.position - _c.World.CampPosition).sqrMagnitude < 14f * 14f && !_c.Vehicle.HasDriver;
            if (inCamp && !_wasInCamp && Time.time - _lastAutosave > 60f)
            {
                _lastAutosave = Time.time;
                _c.Save.Save();
            }
            _wasInCamp = inCamp;
            if (_faintMarkerActive && !_pickups.Exists(p => p != null)) _faintMarkerActive = false;
        }

        // ---------- Sesion ----------
        /// <summary>Si el guardado es de otro ecosistema, lo construye (recarga la escena) y devuelve true.</summary>
        bool SwitchToSavedBiome()
        {
            if (!_c.Save.HasSave) return false;
            var target = Biomes.ById(_c.Save.PeekBiomeId());
            int savedSeed = _c.Save.PeekSiteSeed();   // 0 = guardado viejo: conserva la disposicion fija de sitios
            if (target == _c.World.Biome && savedSeed == _c.World.SiteSeed) return false;
            BiomeSelection.SwitchTo(target.Id, StartMode.Continue, savedSeed);
            return true;
        }

        void NewGame()
        {
            if (!_c.World.Biome.IsDefault || _worldDirty || _c.World.SiteSeed == 0)
            {
                // La partida nueva empieza en el bosque con sitios nuevos: se borra el guardado y se regenera el mundo.
                _c.Save.DeleteSave();
                BiomeSelection.SwitchTo(Biomes.ForestId, StartMode.NewGame, BiomeSelection.NewSeed());
                return;
            }
            _otherSites.Clear();
            if (_c.Vehicle.HasDriver) _c.Vehicle.ExitVehicle();
            _c.Ui.CloseAll();
            _c.Save.DeleteSave();
            _s.Wallet.Set(GameServices.StartMoney);
            _s.Backpack.ReplaceAll(null);
            _s.Trunk.ReplaceAll(null);
            _s.Upgrades.Restore(null);
            _s.Permits.Restore(null);
            _s.Collection.Restore(null);
            ApplyUpgrades();
            _s.Energy.RestoreFull();
            _s.Clock.Set(17f, 1);
            _s.Weather.Set(WeatherKind.Clear);
            _s.Wetness.Set(0f);
            _s.Progress.Restore(0);
            _s.Pack.Restore(0);
            _s.Home.Restore(0, null);
            _tutorialWalked = 0f;
            _s.Tutorial.Start();
            var start = Loadout.GameStart().Snapshot();
            _s.Loadout.Restore(start.owned, start.equipped, start.water, start.rations);
            _s.Belt.RestoreState(null, -1f);
            _s.Belt.ResetLayout();
            _s.Belt.TrySelect(_s.Belt.SlotOf(EquipmentKind.Detector));
            _s.Fuel.SetLevel(_s.Fuel.CapacityLiters);
            foreach (var site in _c.World.Sites.Sites) site.RestoreState(false, _initialHints[site.SiteId]);
            _s.Quests.Start(QuestManager.RelicHunt());
            ClearPickups();
            _faintMarkerActive = false;
            _c.Motor.Teleport(_c.World.PlayerSpawn, 200f);
            _c.Look.SetRotation(200f, 10f);
            _c.Vehicle.Teleport(_c.World.VehicleSpawn, 140f);
            _s.Notifier.Post("Nueva partida. Sacá el permiso de excavación en el mostrador ($40); la brújula y la linterna también se compran ahí.");
        }

        // ---------- Guardado ----------
        sealed class SaveParticipant : ISaveParticipant
        {
            readonly GameDirector _d;
            public SaveParticipant(GameDirector d) { _d = d; }

            static ItemDto ToDto(ItemInstance i) => new ItemDto { Uid = i.Uid, DefinitionId = i.DefinitionId, Condition = i.Condition };
            static ItemInstance FromDto(ItemDto d) => new ItemInstance(d.Uid, d.DefinitionId, d.Condition);

            public void Capture(SaveData data)
            {
                var s = _d._s; var c = _d._c;
                GameSaveCodec.Capture(data, s.SaveState);
                data.WorldSeed = _d._worldSeed;
                data.SiteSeed = c.World.SiteSeed;
                data.GroundWetness = s.Wetness.Value;
                data.Xp = s.Progress.Xp;
                data.BackpackTier = s.Pack.Tier;
                data.ClaimedLevel = s.Progress.ClaimedLevelForSave;
                data.TutorialStage = s.Tutorial.StageForSave;
                data.Home = new HomeDto { Has = true, Stage = s.Home.Stage };
                data.Home.Features.AddRange(s.Home.FeaturesSnapshot());
                data.Tools = new ToolsDto { Has = true, Battery = s.Belt.BatterySeconds };
                foreach (var kv in s.Belt.DurabilitySnapshot()) { data.Tools.Kinds.Add(kv.Key.ToString()); data.Tools.Levels.Add(kv.Value); }
                data.Tools.Layout.AddRange(s.Belt.LayoutSnapshot());
                data.BiomeId = c.World.Biome.Id;
                data.ExcavatedSites.AddRange(c.World.Sites.ExcavatedIds());
                foreach (var other in _d._otherSites) if (!data.ExcavatedSites.Contains(other)) data.ExcavatedSites.Add(other);

                data.HasPositions = true;
                var vp = c.Vehicle.transform;
                data.Vehicle = new Vec3Dto { X = vp.position.x, Y = vp.position.y, Z = vp.position.z, Yaw = vp.eulerAngles.y };
                if (c.Vehicle.HasDriver)
                {
                    Vector3 side = vp.TransformPoint(-2.2f, 0.5f, 0f);
                    data.Player = new Vec3Dto { X = side.x, Y = side.y, Z = side.z, Yaw = vp.eulerAngles.y };
                }
                else
                {
                    var pp = c.Player.transform;
                    data.Player = new Vec3Dto { X = pp.position.x, Y = pp.position.y, Z = pp.position.z, Yaw = pp.eulerAngles.y };
                }
                foreach (var p in _d._pickups)
                {
                    if (p == null) continue;
                    var pos = p.transform.position;
                    data.GroundItems.Add(new GroundItemDto { Item = ToDto(p.Item), X = pos.x, Y = pos.y, Z = pos.z });
                }
            }

            public void Restore(SaveData data)
            {
                var s = _d._s; var c = _d._c;
                if (c.Vehicle.HasDriver) c.Vehicle.ExitVehicle();
                c.Ui.CloseAll();

                _d._worldDirty = true;
                GameSaveCodec.Restore(data, s.SaveState, _d.ApplyUpgrades);
                s.Wetness.Set(data.GroundWetness);
                s.Pack.Restore(data.BackpackTier);
                // Casa: un guardado viejo (sin bloque) conserva la casilla con lo que ya tenia disponible.
                if (data.Home != null && data.Home.Has) s.Home.Restore(data.Home.Stage, data.Home.Features);
                else s.Home.Restore(0, new[] { Economy.HomeCatalog.Restoration, Economy.HomeCatalog.Showcase });
                s.Tutorial.Restore(data.TutorialStage);
                if (data.Xp > 0) s.Progress.Restore(data.Xp, data.ClaimedLevel);
                else
                {
                    // Guardado anterior (sin experiencia): se estima de lo ya coleccionado para no volver al nivel 1
                    var counts = new int[5];
                    foreach (var e in s.Collection.Entries) if (e.TimesFound > 0 && s.Catalog.TryGet(e.Id, out var ci)) counts[(int)ci.Rarity]++;
                    s.Progress.Restore(PlayerProgress.EstimateFromCollection(counts));
                }
                // Guardado anterior (sin equipo): se le da la linterna y la brujula del juego
                if (data.Loadout == null || !data.Loadout.Has) { foreach (var id in new[] { "eq_flashlight", "eq_compass" }) { s.Loadout.Grant(id); s.Loadout.Equip(id); } }
                var wear = new List<KeyValuePair<EquipmentKind, float>>();
                if (data.Tools != null && data.Tools.Has)
                    for (int i = 0; i < data.Tools.Kinds.Count && i < data.Tools.Levels.Count; i++)
                        if (Enum.TryParse(data.Tools.Kinds[i], out EquipmentKind k)) wear.Add(new KeyValuePair<EquipmentKind, float>(k, data.Tools.Levels[i]));
                s.Belt.RestoreState(wear, data.Tools != null && data.Tools.Has ? data.Tools.Battery : -1f);
                s.Belt.RestoreLayout(data.Tools != null && data.Tools.Has ? data.Tools.Layout : null);
                s.Belt.TrySelect(s.Belt.SlotOf(EquipmentKind.Detector));
                if (data.WorldSeed != 0 && data.WorldSeed != _d._worldSeed && string.IsNullOrEmpty(data.BiomeId))
                    Debug.LogWarning("[Guardado] La partida se creo con otra semilla de mundo (" + data.WorldSeed + "): los sitios excavados pueden no coincidir.");

                var done = new HashSet<string>(data.ExcavatedSites);
                foreach (var site in c.World.Sites.Sites) site.RestoreState(done.Contains(site.SiteId), _d._initialHints[site.SiteId]);
                _d._otherSites.Clear();
                var here = new HashSet<string>();
                foreach (var site in c.World.Sites.Sites) here.Add(site.SiteId);
                foreach (var id in data.ExcavatedSites) if (!here.Contains(id)) _d._otherSites.Add(id);
                bool sameBiome = string.IsNullOrEmpty(data.BiomeId) ? c.World.Biome.IsDefault : data.BiomeId == c.World.Biome.Id;

                _d.ClearPickups();
                foreach (var g in data.GroundItems)
                    _d.SpawnPickup(FromDto(g.Item), new Vector3(g.X, g.Y - 0.25f, g.Z));
                _d._faintMarkerActive = data.GroundItems.Count > 0;
                if (data.GroundItems.Count > 0) _d._faintSpot = new Vector3(data.GroundItems[0].X, data.GroundItems[0].Y, data.GroundItems[0].Z);

                if (data.HasPositions && sameBiome)
                {
                    c.Motor.Teleport(new Vector3(data.Player.X, data.Player.Y + 0.3f, data.Player.Z), data.Player.Yaw);
                    c.Look.SetRotation(data.Player.Yaw, 10f);
                    c.Vehicle.Teleport(new Vector3(data.Vehicle.X, data.Vehicle.Y + 0.5f, data.Vehicle.Z), data.Vehicle.Yaw);
                }
            }
        }

        sealed class InventoryActionsImpl : IInventoryActions
        {
            readonly GameDirector _d;
            public InventoryActionsImpl(GameDirector d) { _d = d; }

            public InventoryModel Trunk => _d._s.Trunk;
            public bool TrunkReachable =>
                _d._c != null && !_d._c.Vehicle.HasDriver
                && (_d._c.Player.transform.position - _d._c.Vehicle.transform.position).sqrMagnitude < 7f * 7f;

            public void Drop(string uid)
            {
                if (!_d._s.Backpack.Remove(uid, out var item)) return;
                var p = _d._c.Player.transform;
                _d.SpawnPickup(item, _d.GroundNear(p.position + p.forward * 1.3f));
                _d._s.Notifier.Post("Tiraste el objeto al suelo.");
            }

            public void MoveToTrunk(string uid)
            {
                if (!_d._s.Backpack.TransferTo(_d._s.Trunk, uid)) _d._s.Notifier.Post("No entra en el baúl.");
            }

            public void TakeFromTrunk(string uid)
            {
                if (!_d._s.Trunk.TransferTo(_d._s.Backpack, uid)) _d._s.Notifier.Post("Tu mochila no soporta ese peso.");
            }

            public void DepositAll() => _d.DepositAll();
            public string BackpackName => _d._s.Pack.Current.Name;
        }

        sealed class MenuActionsImpl : IMenuActions
        {
            readonly GameDirector _d;
            public MenuActionsImpl(GameDirector d) { _d = d; }
            public bool HasSave => _d._c.Save.HasSave;
            public GarageService Garage => _d._s.Garage;
            public string QualityLabel => _d._c.Quality != null ? _d._c.Quality.TierName : "-";
            public void CycleQuality() { if (_d._c.Quality != null) _d._c.Quality.Cycle(); }
            public float Sensitivity
            {
                get => _d._c.Look.Sensitivity;
                set { _d._c.Look.Sensitivity = value; _d._c.Look.SaveSensitivity(); }
            }
            public void StartNewGame() { _d.NewGame(); _d._c.Ui.CloseAll(); _d._lastAutosave = Time.unscaledTime; }
            public void ContinueGame()
            {
                if (_d.SwitchToSavedBiome()) return;
                if (_d._c.Save.Load()) { _d._c.Ui.CloseAll(); _d._lastAutosave = Time.unscaledTime; }
            }
            public void ContinueFromPause() => _d._c.Ui.CloseAll();
            public void SaveGame() => _d._c.Save.Save();
            public void LoadGame() { if (_d.SwitchToSavedBiome()) return; if (_d._c.Save.Load()) _d._c.Ui.CloseAll(); }
            public void ReturnToMainMenu()
            {
                _d._c.Save.Save();
                _d._c.Ui.OpenMainMenu();
            }
            public void QuitGame()
            {
                if (Application.isEditor) _d._s.Notifier.Post("Salir cierra la aplicación compilada. En el Editor, detené el modo Play.");
                else Application.Quit();
            }
        }

        sealed class SessionActionsImpl : ISessionActions
        {
            readonly GameDirector _d;
            public SessionActionsImpl(GameDirector d) { _d = d; }
            public bool HasSave => _d._c.Save.HasSave;
            public void SaveGame() => _d._c.Save.Save();
            public void LoadGame() { if (!_d.SwitchToSavedBiome()) _d._c.Save.Load(); }
            public void NewGame() => _d.NewGame();
            public string CurrentBiomeId => _d._c.World.Biome.Id;
            public void TravelTo(string biomeId) => _d.TravelTo(biomeId);
        }
    }
}
