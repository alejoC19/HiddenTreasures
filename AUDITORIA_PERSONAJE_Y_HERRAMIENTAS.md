# Auditoría para el "Character, Exploration & Tools Overhaul"

Auditoría del repositorio real (rama `stable`, commit `22de55d` + documentación posterior). **Método**: lectura del código de cada sistema, compilación y renders en Unity 6000.0.58f2 en un entorno sin GPU, y 155 tests EditMode en .NET. **No se ha jugado el juego** (ni por mí ni, todavía, en la PC del fundador): todo lo marcado "funciona" quiere decir "implementado y compilado".

## 1. Estado real, en una frase
Hay un juego de exploración jugable *en el papel* (mundo, detector, excavación, inventario, tienda, guardado, vehículo, menús) con arte real integrado, pero **nunca ejecutado de punta a punta en una PC verificada**; los sistemas de expedición nuevos (necesidades, equipo, contratos, hallazgos) existen solo como lógica pura desconectada.

## 2. Sistemas existentes (con archivo y tamaño)
| Sistema | Archivos | Estado |
|---|---|---|
| Movimiento | `Player/PlayerMotor.cs` (149 líneas) | Implementado, no probado. `CharacterController`; caminar/correr/agacharse, carga que baja la velocidad, aterrizaje. **No hay salto, ni trepar, ni pendientes con efecto, ni cansancio visible** (`stepOffset 0,38`, `slopeLimit 50`). |
| Estado del personaje | `Core/PlayerStateMachine.cs` + `Player/PlayerStateDriver.cs` | Implementado, probado en lógica pura. Estados: Idle, Crouching, Digging, PickingUp, Cleaning. Dispara triggers del Animator si existe un controller. |
| Cámara | `Camera/CameraRig.cs` (116), `LookController.cs` (46) | Implementado, no probado. **Una cámara con dos perspectivas (V)**, mezcla suave de 0,22 s, FOV 62/72, colisión con `SphereCast`, en vehículo fuerza tercera persona. Sensibilidad ajustable. **No hay** balanceo al caminar, FOV de esprint, ni cinemáticas. |
| Personaje 3D | `Player/PlaceholderCharacter.cs` (205), `PlaceholderCharacterAnimator.cs` (216) | `Soldier.glb` con Idle/Walk/Run mezclados por Playables, y poses **por código** para cavar/recoger/limpiar/agacharse. Sin `PlayerController.controller` (ver `ANIMACIONES.md`). Sin animaciones de herramientas. |
| Primera persona | `Detection/DetectorVisual.cs` (180) | El cuerpo se oculta al 70 % de la mezcla; el detector se ancla a la cámara. **No hay brazos ni manos**, ni animaciones propias de primera persona. |
| Interacción | `Interaction/*` (113) | Raycast desde el centro de la cámara; igual en ambas perspectivas. Correcto y reutilizable. |
| Detector | `Detection/MetalDetector.cs` (65), `DetectorAudio.cs`, `BuriedSite.cs` | Señal por distancia/profundidad, rango mejorable. **Sin modos, sensibilidad, interferencias ni falsas señales.** |
| Excavación | `Digging/DigController.cs` (156) | Barra de progreso, energía, permiso, evento `FindUnearthed`. **La herramienta es implícita** (siempre "pala"); sin tipo de suelo, profundidad real ni herramientas distintas. |
| Inventario | `Inventory/InventoryModel.cs` | Solo **hallazgos con peso** (mochila y baúl). **No hay concepto de herramienta equipada en el juego.** |
| Equipo (lógica pura, sin conectar) | `Core/Equipment.cs`, `EquipmentEffects.cs`, `RescueService.cs` | 15 piezas, slots exclusivos, efectos concretos. Base lista para las herramientas. |
| Vehículo | `Vehicle/VehicleController.cs` (218), `PlaceholderVehicle.cs` (348), `VehicleLights.cs` | Suspensión por raycast, combustible (`FuelTank`), baúl, luces. **Sin motor/batería/neumáticos/daños/atascos.** Silverado real; el `WillysJeep.fbx` (Jeep viejo) sigue en el proyecto como respaldo. |
| Economía | `Economy/*` (285) | Venta, restauración, 6 mejoras, permisos, combustible. Modelos de contratos/equipo nuevos sin conectar. |
| Guardado | `SaveSystem/*` | Codec puro con tests, versión de formato, bloques opcionales, migración. Comprobación con `JsonUtility` real hecha. |
| UI | `UI/*` (1409 líneas, uGUI por código) | HUD, inventario, mapa, libreta, tienda, menús, créditos. **Sin menú radial.** |
| Entrada | `Core/GameInput.cs` (131) | Acciones **en código** con teclas fijas (WASD, Shift, C, V, E, clic, Tab, M, J, F5, Esc) y mando. **Sin reasignación de teclas.** |

## 3. Problemas técnicos detectados
1. **Sin verificación en PC**: el riesgo principal. La última prueba del fundador mostró una copia vieja y un conflicto de versión de Unity (6.3 vs 6000.0.58f2).
2. **No hay tests de `Player`/`Camera`/`Vehicle`/`UI`** (solo existen como código de motor); los 12 tests PlayMode siguen sin ejecutarse.
3. **Herramientas hardcodeadas**: `DigController` usa "pala" implícita; `DetectorVisual` siempre visible. Cualquier herramienta nueva obliga a introducir primero el concepto de *herramienta activa*.
4. **Animación de personaje sin controller**: depende de poses por código; no hay clips para agacharse, herramientas, cansancio ni lesiones.
5. **`GameInput` con teclas fijas**: la "tecla configurable" del menú radial exige un sistema de reasignación que hoy no existe.
6. **Contenido en C#**: ítems, contratos y equipos están en código; crecerá mal con minería y empresa.

## 4. Arquitectura actual (se mantiene)
Una asmdef por sistema (`HuesoOxido.*`, 28 asmdef incluidas las de Editor y tests); `Bootstrap` es la raíz de composición; la lógica pura vive en `Core/Economy/Inventory/Survival/SaveSystem` y se prueba en .NET. Módulos pedidos que **ya existen**: `Camera`, `Interaction`, `Inventory`, `Survival`, `Economy`, `SaveSystem`, `Vehicle`, `Player`. **No existen y habría que evaluar**: `Tools`, `RadialMenu`, `Mining`, `Business`, `Discovery`. Regla: antes de crear un módulo, comprobar si cabe en uno existente (por ejemplo, `Tools` puede ser lógica pura en `Core` + componentes en `Player`; el menú radial va en `UI`).

## 5. Personaje y cámaras: brecha frente al pedido
| Pedido | Hoy | Falta |
|---|---|---|
| Un controlador y estado compartido | **Ya cumplido**: `PlayerMotor` + `PlayerStateMachine`, ambas perspectivas | Nada estructural; extender estados |
| Saltar obstáculos / trepar | No existe | Componente de travesía (detección de obstáculo ≤ ~1 m + animación) sobre `PlayerMotor` |
| Transiciones naturales de locomoción | Playables Idle/Walk/Run | Blend tree con agacharse, giro, parada; clips nuevos |
| Animaciones de herramientas | Poses por código | Clips por herramienta (detector, pala, pico, pincel, tamiz, cincel, linterna, cámara) |
| Cansancio / lesiones visibles | No | Parámetros de animación alimentados por `NeedsModel`/lesiones |
| Primera persona con brazos | No (detector anclado) | Brazos/manos + clips propios; decisión de técnica (ver §8) |
| Balanceo y efectos de cámara | No | Efectos aditivos en `CameraRig` (bob, FOV de esprint, inclinación) |
| Cinemáticas breves y opcionales | No | Director de tomas mínimo (sin Timeline), saltable |
| Mochila/equipo visible en el cuerpo | No | Slots de accesorios en el modelo |

## 6. Inventario, herramientas y excavación
- Hoy no existe el concepto "herramienta activa". Lo más cercano es `Loadout` (puro, 15 tipos) y `EquipmentEffects.DigMultiplier(loadout, suelo)`.
- Propuesta mínima: un `ToolBelt` puro (ranuras, herramienta activa, durabilidad, batería de la linterna) construido **sobre `Loadout`**, y que `DigController`, `DetectorVisual` y `PlayerStateMachine` consulten. El menú radial sería solo una vista de `ToolBelt`.

## 7. Vehículos, economía y guardado (para las fases 5–7)
- **Hallazgo útil**: el Jeep Willys ya está en el proyecto (`WillysJeep.fbx` con texturas). Sirve como **Etapa 1 "vehículo viejo"**, y la Silverado actual como **Etapa 3 "pickup mejorada"**. Se necesita un `VehicleProfile` (datos: modelo, tanque, carga, motor, desgaste) en lugar de un solo vehículo fijo.
- Economía y contratos: base lista (permisos, mejoras, `ContractBoard` con 4 tipos y reputación). Trabajadores e instalaciones: pendientes de diseño.
- Guardado: política de solo agregar campos y bloques opcionales; todo sistema nuevo debe sumar su bloque con migración y test.

## 8. Decisiones que cambian el costo (necesito la respuesta del fundador)
1. **Animaciones**: Mixamo exige que el fundador descargue los FBX con su cuenta de Adobe (yo no puedo hacerlo). Alternativa gratuita sin cuenta: paquetes CC0 (por ejemplo, bibliotecas de animación de Quaternius, a verificar su licencia exacta antes de usarlas). **Todas las animaciones deben compartir un solo esqueleto** y esa compatibilidad solo se valida dentro de Unity jugando.
2. **Primera persona**: (a) cuerpo completo con la cabeza oculta (un solo rig, coherente con "un solo personaje"), o (b) brazos separados con su propia capa de render (más control, más trabajo). Recomiendo (a) para empezar.
3. **Tecla del menú radial**: propongo **Q** (mantener) y **rueda del mouse** para ciclar; mando: gatillo izquierdo.
4. **Vehículo inicial**: confirmar el Willys como vehículo de la Etapa 1.

## 9. Plan para ESTE repositorio (fases con archivos y verificación)
Regla transversal: **un cambio pequeño por vez, interruptor apagado por defecto, guardado compatible, y cada fase se cierra solo con prueba en PC.** Lo que se puede construir y probar sin PC se marca *(sin PC)*; lo que solo se juzga jugando se marca *(PC)*.

**FASE 0 — Base verificada (bloqueante, PC):** copia limpia con 6000.0.58f2, PlayMode, expedición completa, F9. Sin esto no se toca el controlador.

**FASE 1A — Herramientas (lógica) *(sin PC)***: `Core/ToolBelt.cs` + `ToolDefinition` (durabilidad, batería, tier, requisitos) sobre `Loadout`; ampliar `EquipmentKind` (martillo, cincel, tamiz); tests de reglas (herramienta bloqueada, desgaste, batería, qué herramienta sirve para qué acción). Bloque nuevo opcional en `SaveData`. *Archivos nuevos*: `ToolBelt.cs`, `ToolDefinition.cs`, tests. *Sin tocar* `PlayerMotor`, `CameraRig` ni escenas.

**FASE 1B — Conexión de herramientas (PC)**: `DigController` y `DetectorVisual` consultan `ToolBelt.Active`; `PlayerStateMachine` suma estados por herramienta; interruptor `GameplayFlags.Tools`.

**FASE 2 — Menú radial (UI sin PC, juicio visual en PC)**: `UI/RadialMenuView.cs` (uGUI por código) como vista de `ToolBelt`; entrada nueva `ToolWheel` en `GameInput` + reasignación de teclas persistida (PlayerPrefs JSON); ralentiza el tiempo (no pausa) con la rueda abierta. Pruebas de la lógica de selección (ángulo→ranura) en .NET.

**FASE 3 — Personaje (PC)**: travesía de obstáculos, blend tree de locomoción, clips de herramientas, cansancio/lesión como parámetros; luego primera persona con técnica (a). Todo con el `PlayerController.controller` previsto en `ANIMACIONES.md`.

**FASE 4 — Cámara (PC)**: efectos aditivos (bob, FOV de esprint), director de tomas breve para descubrimientos, opcional y saltable.

**FASE 5 — Exploración y obstáculos (PC)**: barro (afecta vehículo), troncos y derrumbes con solución por herramienta, clima con efecto, puntos de interés y acontecimientos (notas, campamentos abandonados) con cadenas de pistas (`Discovery`, reutiliza `FieldJournal`).

**FASE 6 — Vehículos (PC)**: `VehicleProfile` + estado (motor, batería, neumáticos, daño), reparaciones, atascos; Etapa 1 = Willys, Etapa 3 = Silverado.

**FASE 7 — Minería manual (PC)**: prospección con el detector (nodos de mineral sobre `BuriedSite`), pico en roca, tamiz, venta; **sin maquinaria ni industria**.

**FASE 8 — Empresa y misterios (PC)**: instalaciones del campamento, ayudantes, contratos ya diseñados; historias con documentos y cadenas.

## 10. Tests existentes y resultados
- **EditMode (.NET): 155 pasan, 0 fallan.** Cubren lógica pura (guardado, economía, inventario, mundo, supervivencia, contratos, hallazgos, equipo, rescate, biomas).
- **PlayMode: 12 escritos, nunca ejecutados.** Incluye arranque, bucle, vehículo y guardado.
- **Sin tests**: movimiento, cámara, animación, UI, vehículo (dependen del motor).

## 11. Dependencias y assets disponibles
Paquetes: glTFast 6.9.1, Input System 1.11.2, URP 17.0.4, Test Framework 1.5.1, uGUI 2.0 (**sin** Cinemachine, Animation Rigging ni Timeline: cualquier "cinemática" se hace con código propio o se agrega un paquete a decidir). Assets: `Soldier.glb` (personaje con Idle/Walk/Run), `Silverado.glb`, `WillysJeep.fbx`, detector y 41 modelos del mundo. **No hay** brazos de primera persona, clips de herramientas ni controller de animación.

## 12. Riesgos de las futuras modificaciones
1. **Animación sin PC**: es lo más difícil de verificar; se hace en fases cortas con el fundador probando.
2. **Compatibilidad de esqueleto** entre modelo y clips (se valida en Unity).
3. **Entrada**: reasignar teclas toca `GameInput` y todo lo que lo usa; cambio acotado con tests.
4. **Alcance**: minería y empresa son otro juego si se descontrolan; límite = manual y a pequeña escala.
5. **Rendimiento** de primera persona + animaciones + más sistemas: medir con F9 en cada fase.
6. **Guardado**: cada fase agrega bloque con migración; test de guardado anterior obligatorio.

## 13. Conservar la versión estable
`stable` se actualiza solo con fases verificadas; cada fase vive detrás de un interruptor apagado por defecto; el commit actual de `stable` queda como punto de regreso (`git tag` antes de cada fase).
