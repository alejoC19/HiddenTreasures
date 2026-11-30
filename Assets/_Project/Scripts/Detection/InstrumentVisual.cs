using System;
using UnityEngine;
using HuesoOxido.Core;

namespace HuesoOxido.Detection
{
    /// <summary>
    /// Reloj de pulsera y brujula como OBJETOS 3D que se levantan frente a la camara (modelos reales de Poly Haven, CC0):
    /// el reloj digital muestra la hora del juego sobre su pantalla y la brujula, con la tapa abierta, apunta al norte con su aguja.
    /// Sustituye a los paneles planos del HUD. Todo lo que se ve es el modelo; aqui solo se lo coloca y se lo mueve.
    /// </summary>
    public sealed class InstrumentVisual : MonoBehaviour
    {
        public sealed class Deps
        {
            public Func<bool> WatchOn, CompassOn, Visible;
            /// <summary>Hora del juego en horas (0..24).</summary>
            public Func<float> Hour;
            /// <summary>Hacia donde mira el jugador, en grados (0 = norte).</summary>
            public Func<float> Heading;
        }

        const float Scale = 2.2f;
        static readonly Vector3 WatchShown = new Vector3(-0.13f, -0.115f, 0.34f), CompassShown = new Vector3(0.02f, -0.12f, 0.36f);
        const float NeedleModelYaw = -45f;
        const float Hidden = -0.30f;   // desplazamiento vertical cuando esta guardado

        Deps _d;
        Transform _watch, _compass, _needle, _compassBase;
        TextMesh _time, _phase;
        float _watchT, _compassT;
        string _lastTime, _lastPhase;

        /// <summary>Solo para la herramienta de comprobacion en modo edicion: reemplaza a Time.time (parpadeo) y se salta la animacion de subida.</summary>
        public bool Instant;
        public float PreviewTime = -1f;

        public void Initialize(Transform cameraTransform, Deps deps)
        {
            _d = deps;
            _watch = new GameObject("WristWatch").transform;
            _watch.SetParent(cameraTransform, false);
            var head = Spawn(_watch, "Head", "instr_watch_head");
            Spawn(_watch, "Strap", "instr_watch_strap");
            if (head != null) BuildScreenText(_watch);

            _compass = new GameObject("PocketCompass").transform;
            _compass.SetParent(cameraTransform, false);
            _compassBase = Spawn(_compass, "Base", "instr_compass_base");
            Spawn(_compass, "Lid", "instr_compass_lid");
            _needle = Spawn(_compass, "Needle", "instr_compass_needle");
            _watch.gameObject.SetActive(false); _compass.gameObject.SetActive(false);
        }

        static Transform Spawn(Transform parent, string name, string asset)
        {
            var model = ArtLibrary.Get(asset);
            if (model == null) return null;
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            for (int i = 0; i < model.Materials.Length; i++)
            {
                if (model.Meshes[0][i] == null) continue;
                var g = new GameObject("part" + i); g.transform.SetParent(holder, false);
                g.AddComponent<MeshFilter>().sharedMesh = model.Meshes[0][i];
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = model.Materials[i];
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return holder;
        }

        void BuildScreenText(Transform watch)
        {
            Font font = null;
            try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (Exception) { }
            if (font == null) { try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch (Exception) { } }
            if (font == null) return;
            _time = MakeText(watch, "Time", font, new Vector3(0f, 0.0072f, 0.0035f), 0.00060f, FontStyle.Bold);
            _phase = MakeText(watch, "Phase", font, new Vector3(0f, 0.0072f, -0.0115f), 0.00026f, FontStyle.Bold);
        }

        static TextMesh MakeText(Transform parent, string name, Font font, Vector3 pos, float charSize, FontStyle style)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);    // el texto se lee mirando la cara del reloj (arriba = hacia la correa)
            var tm = go.AddComponent<TextMesh>();
            tm.font = font; tm.fontSize = 96; tm.characterSize = charSize; tm.fontStyle = style;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.72f, 1f, 0.82f, 1f);
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return tm;
        }

        float Now => PreviewTime >= 0f ? PreviewTime : Time.time;

        void LateUpdate() { Refresh(); }

        public void Refresh()
        {
            if (_d == null) return;
            bool visible = _d.Visible == null || _d.Visible();
            float dt = Instant ? 10f : Time.unscaledDeltaTime;
            _watchT = Mathf.MoveTowards(_watchT, visible && _d.WatchOn() ? 1f : 0f, dt * 4f);
            _compassT = Mathf.MoveTowards(_compassT, visible && _d.CompassOn() ? 1f : 0f, dt * 4f);

            bool w = _watchT > 0.001f, c = _compassT > 0.001f;
            if (_watch != null && _watch.gameObject.activeSelf != w) _watch.gameObject.SetActive(w);
            if (_compass != null && _compass.gameObject.activeSelf != c) _compass.gameObject.SetActive(c);
            if (w) PoseWatch();
            if (c) PoseCompass();
        }

        void PoseWatch()
        {
            float k = Mathf.SmoothStep(0f, 1f, _watchT);
            // la cara hacia la camara (y del modelo -> hacia el jugador, z del modelo = arriba en pantalla), inclinada un poco
            _watch.localRotation = Quaternion.Euler(-70f, 0f, 14f);
            _watch.localPosition = WatchShown + new Vector3(0f, Hidden * (1f - k), 0f);
            _watch.localScale = Vector3.one * Scale;
            if (_time != null)
            {
                string t = DayPhases.Clock(_d.Hour());
                if (((int)(Now * 1f) & 1) == 1) t = t.Replace(':', ' ');   // los dos puntos parpadean, como en un reloj digital
                if (t != _lastTime) { _time.text = t; _lastTime = t; }
                string p = DayPhases.NameOf(DayPhases.Of(_d.Hour())).ToUpperInvariant();
                if (p != _lastPhase) { _phase.text = p; _lastPhase = p; }
            }
        }

        void PoseCompass()
        {
            float k = Mathf.SmoothStep(0f, 1f, _compassT);
            // plana frente al jugador, con la bisagra de la tapa (-z del modelo) hacia arriba en pantalla
            _compass.localRotation = Quaternion.Euler(-62f, 0f, 0f) * Quaternion.Euler(0f, 180f, 0f);
            _compass.localPosition = CompassShown + new Vector3(0f, Hidden * (1f - k), 0f);
            _compass.localScale = Vector3.one * Scale;
            if (_needle != null && _compassBase != null)
            {
                // la aguja apunta al norte del MUNDO (+Z), proyectado sobre el plano de la brujula
                Vector3 up = _compassBase.up;
                Vector3 north = Vector3.ProjectOnPlane(Vector3.forward, up);
                // el modelo trae la aguja girada 45 grados (en Unity su eje largo va de -X a +Z): se compensa para que su punta norte apunte al norte
                if (north.sqrMagnitude > 1e-6f) _needle.rotation = Quaternion.LookRotation(north.normalized, up) * Quaternion.Euler(0f, -NeedleModelYaw, 0f);
            }
        }
    }
}
