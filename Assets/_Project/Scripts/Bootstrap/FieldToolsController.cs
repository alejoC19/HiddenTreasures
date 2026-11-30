using UnityEngine;
using HuesoOxido.Detection;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Conecta el localizador de mano y la lampara de excavacion al juego.
    /// Localizador (herramienta de mano): suena mas rapido y agudo al acercarse a una pieza enterrada; sostenido sobre ella unos segundos
    /// la "ubica" y esa excavacion corre menos riesgo de dañarla. Lampara: se deja en el suelo y alumbra un radio de 12 m.
    /// </summary>
    public sealed class FieldToolsController : MonoBehaviour
    {
        ToolBelt _belt;
        SiteRegistry _sites;
        MetalDetector _detector;
        Transform _player;
        System.Func<float, float, float> _heightAt;
        System.Func<float> _night;
        System.Action<string> _toast;
        AudioSource _audio;
        readonly AudioClip[] _beeps = new AudioClip[6];
        readonly PinpointSession _session = new PinpointSession();
        BuriedSite _tracked;
        float _beepTimer;

        public WorkLightModel WorkLight { get; } = new WorkLightModel();
        GameObject _lamp;
        Light _lampLight;

        public void Initialize(ToolBelt belt, SiteRegistry sites, MetalDetector detector, Transform player, System.Func<float, float, float> heightAt, System.Func<float> night, System.Action<string> toast)
        {
            _belt = belt; _sites = sites; _detector = detector; _player = player; _heightAt = heightAt; _night = night; _toast = toast;
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false; _audio.spatialBlend = 0f; _audio.volume = 0.55f;
            for (int i = 0; i < _beeps.Length; i++)
            {
                var data = ProceduralSounds.Beep(Pinpointer.Frequency(i / (float)(_beeps.Length - 1)), 0.07f);
                _beeps[i] = AudioClip.Create("pinpointer_" + i, data.Length, 1, ProceduralSounds.Rate, false);
                _beeps[i].SetData(data, 0);
            }
        }

        /// <summary>Tecla de la lampara: la guarda si esta cerca, o la coloca delante del jugador.</summary>
        public void ToggleWorkLight()
        {
            Vector3 p = _player.position;
            Vector3 at = p + _player.forward * 1.3f;
            at.y = _heightAt(at.x, at.z);
            var act = WorkLight.Toggle(p.x, p.y, p.z, at.x, at.y, at.z);
            if (act == WorkLightAction.PickedUp) { DestroyLamp(); _toast("Lámpara guardada"); return; }
            BuildLamp(at);
            _toast("Lámpara colocada: alumbra las excavaciones a " + Mathf.RoundToInt(WorkLightModel.CoverRadius) + " m. Pulsá su tecla junto a ella para guardarla");
        }

        void BuildLamp(Vector3 at)
        {
            DestroyLamp();
            _lamp = new GameObject("WorkLight");
            _lamp.transform.position = at;
            _lamp.transform.rotation = Quaternion.Euler(0f, _player.eulerAngles.y + 180f, 0f);
            var model = ArtLibrary.Get("portable_searchlight");
            if (model != null)
            {
                var holder = new GameObject("Model").transform;
                holder.SetParent(_lamp.transform, false);
                holder.localScale = Vector3.one * 2.2f;
                for (int i = 0; i < model.Materials.Length; i++)
                {
                    if (model.Meshes[0][i] == null) continue;
                    var g = new GameObject("part" + i); g.transform.SetParent(holder, false);
                    g.AddComponent<MeshFilter>().sharedMesh = model.Meshes[0][i];
                    g.AddComponent<MeshRenderer>().sharedMaterial = model.Materials[i];
                }
            }
            var lg = new GameObject("Light");
            lg.transform.SetParent(_lamp.transform, false);
            lg.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            _lampLight = lg.AddComponent<Light>();
            _lampLight.type = LightType.Point; _lampLight.range = WorkLightModel.CoverRadius + 4f;
            _lampLight.color = new Color(1f, 0.94f, 0.82f); _lampLight.shadows = LightShadows.None;
        }

        void DestroyLamp() { if (_lamp != null) Destroy(_lamp); _lamp = null; _lampLight = null; }

        void Update()
        {
            if (_belt == null) return;
            if (_lampLight != null) _lampLight.intensity = Mathf.Lerp(0.8f, 5f, _night != null ? _night() : 1f);   // de dia casi no se nota
            if (_belt.Active == EquipmentKind.Pinpointer) UpdatePinpointer(); else { _tracked = null; _session.Reset(); }
        }

        void UpdatePinpointer()
        {
            Vector3 head = _detector != null ? _detector.HeadPosition : _player.position + _player.forward * 0.8f;
            BuriedSite best = null; float bestD = float.MaxValue;
            var list = _sites.Sites;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s.Excavated) continue;
                Vector3 p = s.transform.position;
                float dx = p.x - head.x, dz = p.z - head.z;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best != _tracked) { _tracked = best; _session.Reset(); }
            float prox = best != null ? Pinpointer.Proximity(bestD) : 0f;
            if (prox <= 0f || best == null) { _session.Reset(); return; }

            if (!best.Pinpointed && _session.Update(Time.deltaTime, bestD))
            {
                best.Pinpointed = true;
                _toast("Pieza ubicada: excavá con cuidado, hay menos riesgo de dañarla");
            }
            _beepTimer -= Time.deltaTime;
            if (_beepTimer <= 0f)
            {
                _beepTimer = Pinpointer.BeepInterval(prox);
                _audio.PlayOneShot(_beeps[Mathf.Clamp(Mathf.RoundToInt(prox * (_beeps.Length - 1)), 0, _beeps.Length - 1)]);
            }
        }

        void OnDestroy() { DestroyLamp(); }
    }
}
