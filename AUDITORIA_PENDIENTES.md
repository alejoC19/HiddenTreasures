# Auditoría: qué falta (2026-12-01)

Leyenda: ✅ hecho y visto en render · 🟡 hecho, sin probar jugando · ❌ falta · ⚠️ provisorio.

## Mundo y vida
| Tema | Estado | Detalle |
|---|---|---|
| Animales | ❌ | No hay ninguno. Pedido: al menos pájaros visibles y algo de fauna sin llenar el bosque. Falta buscar modelos animados CC0 (Quaternius, Kenney). |
| Lagos y ríos | ❌ | Solo existe un nivel de agua para un bioma de pantano (`WaterLevel`). No hay lagos ni ríos en el bosque, ni sonido de agua puesto (el archivo `Ambient/Water.ogg` ya está). |
| Marcas en la tierra | 🟡 | Huellas de botas sí. Faltan las huellas de las ruedas de la camioneta y marcas de barro. |
| Cavar | ⚠️ | Hay sonido real; las partículas son cubos generados por código (violan la regla 1). Falta pozo que se abre, tierra que sale y montículo. |
| Pasto, árboles y suelo | ❌ | Calidad general sin mejorar (se mejoró MSAA, sombras y noche). |
| Clima y eventos | ❌ | Lluvia/niebla existen; faltan eventos y fantasía sutil. |

## Personaje y animales humanos
| Tema | Estado | Detalle |
|---|---|---|
| Personaje realista | ❌ | Los modelos gratis son de bajo polígono ("Roblox"). Hace falta uno de Mixamo (descarga del fundador). Pestaña Personaje sin figura 3D por ahora. |
| Vendedor | ✅ | El vendedor es la mesa dentro de la casilla. |
| Animación del personaje | ⚠️ | Solo se ve en tercera persona (apagada); en primera persona se ven las herramientas en la mano. |

## Sonido
| Tema | Estado | Detalle |
|---|---|---|
| Ambiente, pasos, pala, cepillo, clink, moneda | 🟡 | Reales CC0 (ver CREDITS_ASSETS.md). Sin oírlos desde acá: el fundador los verifica. |
| Grillos de noche | ⚠️ | Generados por código. |
| Pájaros, agua, viento en árboles, trueno, camioneta (motor, puertas) | ❌ | Faltan (el pack 100 CC0 SFX trae trueno y agua). |
| Detector | ⚠️ | El bip es generado por código (`DetectorAudio`). |

## Interfaz
| Tema | Estado | Detalle |
|---|---|---|
| Estilo marrón Kenney Adventure | ✅ | Mesa, mochila, mostrador, menús, libreta, tutorial. |
| Mapa, taller del vehículo, tarjeta de hallazgo, museo | 🟡 | Pasados al estilo pero sin render propio. |
| Mostrador | ⚠️ | Sigue siendo una lista de filas. |
| Tutorial | 🟡 | 7 pasos, F1 para saltar. Sin probar jugando. |

## Casa y progresión
| Tema | Estado | Detalle |
|---|---|---|
| Casilla con interior, puerta sin pantalla de carga | 🟡 | Entrar/salir con fundido corto; posiciones sin probar. |
| Cabañas (etapas 2 y 3) | ⚠️ | Sin interior; cama y mostrador quedan afuera. |
| Misiones y metas | ❌ | Solo una misión (reliquias). Faltan metas a mediano plazo. |

## Calidad y proceso
| Tema | Estado | Detalle |
|---|---|---|
| Rendimiento (FPS) | ❌ | Nunca medido en la PC del fundador. |
| Guardados viejos | ✅ | Chequeo de compatibilidad con un guardado de la versión 1. |
| Pruebas de lógica | ✅ | 303 pruebas. |
| Errores de consola | 🟡 | Se arregló el de partículas; faltan los que no conozco (pedir captura). |
