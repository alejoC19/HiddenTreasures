using UnityEngine;
using HuesoOxido.Player;

namespace HuesoOxido.Core
{
    /// <summary>Agarre del jugador segun el suelo que pisa y su humedad (barro, grava, piedra mojada). Solo fija una propiedad por fotograma.</summary>
    public sealed class GroundFeel : MonoBehaviour
    {
        WorldData _world; Transform _player; PlayerMotor _motor; GroundWetness _wet;

        public void Initialize(WorldData world, Transform player, PlayerMotor motor, GroundWetness wet)
        { _world = world; _player = player; _motor = motor; _wet = wet; }

        void Update()
        {
            if (_world == null || _motor == null) return;
            var p = _player.position; float w = _wet != null ? _wet.Value : 0f;
            _motor.GripMultiplier = PlayerGrip.Multiplier(_world.FootstepSurfaceAt(p.x, p.z, w), w);
        }
    }
}
