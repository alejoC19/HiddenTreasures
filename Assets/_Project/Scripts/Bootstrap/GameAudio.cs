using System.Collections.Generic;
using UnityEngine;
using HuesoOxido.Core;
using HuesoOxido.Digging;
using HuesoOxido.Economy;
using HuesoOxido.Player;
using HuesoOxido.Survival;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Audio del juego. Con sonidos REALES (CC0): ambiente de bosque en bucle (Resources/Audio/Ambient) y pisadas de arena y piedra
    /// (Resources/Audio/Steps). Siguen siendo provisorios y generados por codigo (ProceduralSounds): grillos de noche, pala, cepillo,
    /// "clink" de reliquia y moneda. Si faltan los archivos reales, usa los generados. El bip del detector lo maneja DetectorAudio.
    /// </summary>
    public sealed class GameAudio : MonoBehaviour
    {
        const int Variants = 4;

        readonly Dictionary<SurfaceKind, AudioClip[]> _steps = new Dictionary<SurfaceKind, AudioClip[]>();
        AudioClip[] _crickets;
        AudioClip _shovel, _brush, _clink, _clink2, _coin, _rustle;
        AudioSource _wind, _sfx, _ambient;
        bool _realAmbience;

        PlayerMotor _motor;
        Transform _player;
        WorldData _world;
        GameClock _clock;
        WeatherModel _weather;
        Vector3 _last;
        float _stride, _cricketTimer = 1f, _brushTimer = -1f;
        int _brushLeft;
        readonly System.Random _rng = new System.Random(77);

        /// <summary>Humedad del suelo (para barro y sonido de pisadas); null = suelo seco.</summary>
        public GroundWetness Wetness { get; set; }

        public void Initialize(Transform player, PlayerMotor motor, WorldData world, GameClock clock, WeatherModel weather,
                               DigController dig, PlayerStateMachine fsm, TradingService trade)
        {
            _player = player; _motor = motor; _world = world; _clock = clock; _weather = weather;
            _last = player.position;

            var sand = LoadSteps("StepSand"); var stone = LoadSteps("StepStone");
            foreach (SurfaceKind k in System.Enum.GetValues(typeof(SurfaceKind)))
            {
                var real = k == SurfaceKind.Stone ? stone : sand;          // pasto y tierra: arena (el paquete no trae pasto)
                if (k == SurfaceKind.Wood || k == SurfaceKind.Gravel || k == SurfaceKind.Mud || k == SurfaceKind.Leaves)
                { var own = LoadSteps("Step" + k); if (own.Length > 0) real = own; }
                if (real.Length > 0) { _steps[k] = real; continue; }
                var arr = new AudioClip[Variants];
                for (int i = 0; i < Variants; i++) arr[i] = Make("step_" + k + i, ProceduralSounds.Footstep(k, 100 + (int)k * 10 + i));
                _steps[k] = arr;
            }
            _crickets = new AudioClip[3]; for (int i = 0; i < _crickets.Length; i++) _crickets[i] = Make("cricket" + i, ProceduralSounds.Cricket(400 + i));
            // Sonidos reales (CC0) si estan; si faltan, los generados por codigo
            _shovel = Resources.Load<AudioClip>("Audio/Sfx/Dig") ?? Make("shovel", ProceduralSounds.Shovel(500));
            _brush = Resources.Load<AudioClip>("Audio/Sfx/Brush") ?? Make("brush", ProceduralSounds.Brush(600));
            _clink = Resources.Load<AudioClip>("Audio/Sfx/Clink1") ?? Make("clink", ProceduralSounds.Clink(700));
            _clink2 = Resources.Load<AudioClip>("Audio/Sfx/Clink2");
            _coin = Resources.Load<AudioClip>("Audio/Sfx/Coin") ?? Make("coin", ProceduralSounds.Coin(800));
            _rustle = Resources.Load<AudioClip>("Audio/Sfx/Pickup") ?? _steps[SurfaceKind.Grass][0];

            _wind = NewSource("Wind", true);
            var forest = Resources.Load<AudioClip>("Audio/Ambient/Forest");
            _realAmbience = forest != null;
            _wind.clip = forest != null ? forest : Make("wind", ProceduralSounds.Wind(6f, 900));
            _wind.volume = _realAmbience ? 0.25f : 0.05f;
            _wind.Play();
            _sfx = NewSource("Sfx", false);
            _ambient = NewSource("AmbientOneShots", false);

            if (dig != null)
            {
                dig.Stroke += _ => PlaySfx(_shovel, 0.6f, 0.92f + (float)_rng.NextDouble() * 0.16f);
                dig.FindUnearthed += (site, item) =>
                {
                    bool relic = item != null && item.DefinitionId != null && item.DefinitionId.StartsWith(QuestManager.RelicPrefix, System.StringComparison.Ordinal);
                    PlaySfx(relic && _clink2 != null ? _clink2 : _clink, relic ? 0.9f : 0.45f, relic ? 1f : 1.15f);
                };
            }
            if (fsm != null) fsm.Changed += OnState;
            if (trade != null) trade.Sold += (total, count) => PlaySfx(_coin, 0.7f, 1f);
        }

        static AudioClip[] LoadSteps(string prefix)
        {
            var list = new List<AudioClip>();
            foreach (var side in new[] { "L", "R" })
                for (int i = 1; i <= 3; i++) { var c = Resources.Load<AudioClip>("Audio/Steps/" + prefix + side + i); if (c != null) list.Add(c); }
            return list.ToArray();
        }

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, ProceduralSounds.Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioSource NewSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f;
            return s;
        }

        void PlaySfx(AudioClip clip, float volume, float pitch)
        {
            if (clip == null) return;
            _sfx.pitch = pitch;
            _sfx.PlayOneShot(clip, volume);
        }

        void OnState(PlayerAction from, PlayerAction to)
        {
            if (to == PlayerAction.PickingUp) PlaySfx(_rustle, 0.5f, 0.8f);
            if (to == PlayerAction.Cleaning) { _brushLeft = 3; _brushTimer = 0f; }
        }

        void Update()
        {
            if (_player == null || _clock == null) return;
            float dt = Time.unscaledDeltaTime;
            Ambience(dt);
            Brush(dt);
            Footsteps();
        }

        void Ambience(float dt)
        {
            float night = NightLight.NightFactor(_clock.Hour);
            float day = 1f - night;
            var w = _weather != null ? _weather.Current : WeatherKind.Clear;
            float rain = w == WeatherKind.Rain ? 1f : 0f;
            // Ambiente de bosque real, bajito: un poco mas de dia, mas apagado de noche y algo mas con lluvia. Sin canto de pajaros sueltos.
            float windTarget = _realAmbience ? 0.22f + day * 0.12f + rain * 0.08f - night * 0.08f
                                             : 0.05f + (w == WeatherKind.Rain ? 0.05f : 0f) + (w == WeatherKind.Cloudy ? 0.02f : 0f);
            _wind.volume = Mathf.Lerp(_wind.volume, windTarget, 1f - Mathf.Exp(-1.5f * dt));
            _cricketTimer -= dt;
            if (_cricketTimer <= 0f)
            {
                _cricketTimer = 0.7f + (float)_rng.NextDouble() * 1.6f;
                if (night > 0.3f && rain < 0.5f) Ambient(_crickets[_rng.Next(_crickets.Length)], 0.22f * night, 0.95f + (float)_rng.NextDouble() * 0.1f);
            }
        }

        void Ambient(AudioClip clip, float volume, float pitch)
        {
            _ambient.panStereo = (float)(_rng.NextDouble() * 1.6 - 0.8);
            _ambient.pitch = pitch;
            _ambient.PlayOneShot(clip, volume);
        }

        void Brush(float dt)
        {
            if (_brushLeft <= 0) return;
            _brushTimer -= dt;
            if (_brushTimer > 0f) return;
            _brushLeft--;
            _brushTimer = 0.62f;
            PlaySfx(_brush, 0.5f, 0.95f + (float)_rng.NextDouble() * 0.1f);
        }

        void Footsteps()
        {
            Vector3 p = _player.position;
            Vector3 d = p - _last; d.y = 0f;
            _last = p;
            float moved = d.magnitude;
            if (_motor == null || !_motor.ControlEnabled || !_motor.IsGrounded || moved < 0.0005f || moved > 1.5f) return;
            _stride += moved;
            float step = _motor.IsCrouched ? 0.5f : (_motor.IsSprinting ? 1.05f : 0.78f);
            if (_stride < step) return;
            _stride = 0f;
            if (_world != null && _world.WaterDepthAt(p.x, p.z) > 0.12f) return;      // en el agua suena el chapoteo (WaterFx), no la pisada
            var kind = _world != null ? _world.FootstepSurfaceAt(p.x, p.z, Wetness != null ? Wetness.Value : 0f) : SurfaceKind.Grass;
            var set = _steps[kind];
            float vol = _motor.IsCrouched ? 0.1f : (_motor.IsSprinting ? 0.32f : 0.2f);
            var prof = SurfaceRules.ProfileOf(kind);
            PlaySfx(set[_rng.Next(set.Length)], vol * prof.Volume, (0.93f + (float)_rng.NextDouble() * 0.14f) * prof.Pitch);
        }
    }
}
