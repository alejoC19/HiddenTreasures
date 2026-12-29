# Estado de las fisicas y el entorno (M1–M5)

Honestidad de verificacion: "tests" = logica pura probada con NUnit; "compila" = Unity batch sin errores; **nada de esto fue probado jugando ni medido en FPS**.

| Modulo | Hecho | Verificado | Falta |
|---|---|---|---|
| M1 Agua | vadeo (`WaterPhysics.WadeFactor`), salpicaduras, flotacion, corriente del rio que empuja al jugador (`RiverPath.FlowAt`, `WorldData.CurrentAt`), `WaterFx` | tests + compila | ondas, lluvia sobre el agua, hundimiento por peso |
| M2 Superficies | `SurfaceKind` +Wood/Gravel/Mud/Leaves, pisadas reales CC0 (`Resources/Audio/Steps`), grava en orilla, barro por humedad, perfil de volumen/tono | tests + compila | nieve, huellas con tope, particulas por superficie, madera/hojas sin terreno asignado |
| M3 Animales | oido (`HearingModel`): el ruido del jugador fija la distancia de huida | tests + compila | pastar, huellas, olfato/vista (beber: camina a la orilla y se queda quieto, sin animacion propia de beber) |
| M4 Mundo/clima | humedad del suelo -> barro y agarre del jugador (`PlayerGrip`, `GroundFeel`) | tests + compila | viento en vegetacion, charcos, rocas/ramas con fisica |
| M5 Jugador | sacudida de camara al aterrizar (`LandingKick`) | tests + compila | medir FPS en RX 580, escena demo, PlayMode tests |

Reglas de diseno: la logica vive en `Core` (sin Unity, con tests); los MonoBehaviour solo conectan. Agarre del vehiculo y suelo de excavacion siguen usando la superficie base (`WorldData.SurfaceAt`); lo que suena/agarra al caminar usa `FootstepSurfaceAt`.
