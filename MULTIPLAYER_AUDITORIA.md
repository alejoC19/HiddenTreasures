# Hidden Treasures — Auditoría, visión ampliada y arquitectura

**Parte I**: auditoría técnica y arquitectura multiplayer. **Parte II** (al final): nueva visión de aventura, exploración, supervivencia y arqueología, y su plan.

Estado: **informe de auditoría (solo lectura)**. No se implementó multiplayer. Todo lo marcado *(verificado)* se comprobó en el repo o en el registro de paquetes de Unity; lo marcado *(estimación)* o *(sin verificar)* es criterio, no medición.

## Decisión de entrega

El informe confirma la recomendación del fundador: **primero un juego individual estable**, luego multiplayer como actualización. El multiplayer cambia la autoridad de casi todo el juego; no cabe en la semana de lanzamiento sin riesgo de romper lo que hoy funciona.

---

## A. Arquitectura actual *(verificado en el repo)*

- 14 módulos con asmdef (`HuesoOxido.*`), ~21 000 líneas C#, 316 tests de lógica pasan.
- Grafo de dependencias limpio y sin ciclos: `Core` (lógica pura, solo depende de InputSystem) ← `Player`, `Detection`, `Interaction`, `Collection` ← `Inventory`, `Digging`, `Camera` ← `Economy`, `Survival`, `Vehicle` ← `SaveSystem` ← `UI` ← `Bootstrap`.
- **`Bootstrap` es la raíz de composición**: `GameBootstrap` (299 líneas) crea un único `GameContext` con **un** jugador, **un** motor, **un** detector, **un** controlador de excavación, **un** vehículo, **un** inventario y **un** reloj.
- `GameDirector` (611 líneas) orquesta el bucle: hallazgo → ficha → inventario → venta → guardado.
- El mundo se genera **en tiempo de ejecución desde una semilla** (`worldSeed + biome.SeedOffset`, `SiteSeed`): terreno (`HeightField` 160 celdas de 2 m), río, vegetación instanciada, sitios enterrados.
- Guardado local por JSON (`SaveData` versión 1, `SaveManager`, `SaveFileStore`, DTOs con ids simples).
- Física: `CharacterController` para el jugador, `Rigidbody` con suspensión por raycast para la camioneta, objetos del campamento y hallazgos con `Rigidbody` (agregados esta semana).
- Presentación (partículas, sonido, agua, marcas de suelo, fauna) vive en `Bootstrap/Art` y es **local por diseño**.

## B. Sistemas que dependen directamente de single-player

| Sistema | Por qué bloquea multiplayer |
|---|---|
| `GameContext` | Un solo `Player/Motor/Detector/Dig/Vehicle/Input`. Todo recibe "el jugador" por constructor. |
| `UiRoot` → `Time.timeScale = 0` | La UI abierta **pausa el mundo**. En red no se puede pausar a los demás. Es el bloqueo más profundo. |
| `SiteRegistry` / `BuriedSite` | **Todas las posiciones de hallazgos viven en el cliente.** Un cliente modificado las lee: no hay anti-trampas posible sin moverlas al servidor. |
| `DigController` + `GameDirector.OnFound` | El cliente decide cuándo termina de cavar y qué sale. |
| `ItemInstance.Create(rng)` | El uid lo genera el cliente con `System.Random` (8 bytes). En red debe emitirlo el servidor. |
| `SaveManager` / economía (`Money`, `Trunk`, `Upgrades`) | Un solo monedero y baúl locales. Falta separar perfil del jugador vs. estado del mundo. |
| `DayNightCycle`, clima, `Wetness` | Reloj y clima por jugador. |
| `WildlifeSystem` (`System.Random`, 1 jugador) | Decisiones tomadas contra un único jugador. |
| `VehicleController` | `Rigidbody` con raycasts: sincronizarlo es difícil (ver riesgos). |
| Estáticos: `BiomeSelection.Current`, `VehicleChoice.Current` | Estado global del cliente. |

## C. Reutilizable sin cambios

- Toda la lógica pura de `Core` y sus tests: `RadialMath`, `Traction`, `WaterPhysics`, `MoundProfile`, `WanderBrain`, `DigTechnique`, `ItemPricing`, `GameSaveCodec`, `RiverPath`, `HeightField`.
- **Generación del mundo desde semilla**: cada cliente puede reconstruir el mismo terreno, río y vegetación **sin transmitirlos**. Es la mayor ventaja del diseño actual. *(Pendiente de probar: igualdad bit a bit entre PCs; en la misma plataforma Windows debería cumplirse, pero hay que medirlo.)*
- Todo lo visual y sonoro (`Art/*`, `GroundMarks`, `FindReveal`, `WaterFx`, `CampfireFx`, UI de HUD): se ejecuta localmente a partir de eventos.
- Catálogo de objetos, precios y reglas de economía.

## D. Sistemas que necesitan refactorización (ordenados por urgencia)

1. **Pausa**: reemplazar `Time.timeScale` por "UI abierta = entrada local bloqueada" (en offline puede seguir pausando).
2. **Autoridad de hallazgos**: separar "decidir qué hay bajo el suelo" (servidor) de "mostrarlo" (cliente). Mover `SiteRegistry` al lado servidor y que el detector reciba **señal**, no posiciones.
3. **`GameDirector`**: partirlo en *reglas* (testeables, sin Unity) y *presentación*.
4. **`GameContext`**: de un jugador a un registro de jugadores (`PlayerRegistry`), con el jugador local como caso particular.
5. **Guardado**: perfil del jugador (dinero, mochila, mejoras) separado del estado del mundo (pozos, campamento, reloj).
6. **Fauna y clima**: pasar a decisiones centralizadas con eventos para presentación.
7. **Vehículo**: decidir modelo de red (ver riesgos).

## E. Riesgos de migración

| Riesgo | Gravedad | Mitigación |
|---|---|---|
| **NGO 3.x exige Unity 6000.7; nuestro proyecto es 6000.0.58f2** *(verificado)* | Alta | Usar **NGO 2.14.0** (compatible con 6000.0). No actualizar el Editor sin probar todo el juego. |
| Cheats por posiciones de hallazgos en cliente | Alta | Servidor dueño de `SiteRegistry`; el cliente recibe solo intensidad de señal. |
| Terreno "excavable": hoy el pozo es **visual** (decal + montículo), no deforma la malla de 2 m | Baja | Sincronizar **eventos de pozo** (posición, avance, semilla del montículo), no mallas. Muy barato. |
| Determinismo del mundo entre PCs | Media | Prueba automática: hash del `HeightField` en dos builds. Si falla, enviar semilla + parches. |
| Vehículo con suspensión por raycast | Alta | Primera versión: el conductor tiene autoridad, otros ven interpolado (`NetworkTransform`). Riesgo de desincronía al chocar. |
| Pausa con `timeScale` | Alta | Refactor D1 antes de la etapa de red. |
| Ancho de banda de física | Media | Solo sincronizar objetos relevantes (reliquias, objetos empujados); el resto local. |
| Host Relay no es servidor seguro | Media | Documentarlo: es etapa de desarrollo/co-op entre amigos. |
| Tiempo | Alta | Entrega por fases; multiplayer **no** bloquea el lanzamiento individual. |

## F. Paquetes y dependencias *(versiones leídas del registro de Unity)*

| Paquete | Versión | Requisito de Unity | Nota |
|---|---|---|---|
| `com.unity.netcode.gameobjects` | **2.14.0** (última de la serie 2.x) | 6000.0 | La serie 3.x (3.3.1) pide **6000.7** → no usable ahora. |
| `com.unity.transport` | 2.6.0 lo pide NGO 2.14; Services pide 2.7.4 | 2022.3+ | **Conflicto de versión a resolver**: fijar 2.7.x en `manifest.json` y comprobar que NGO 2.14 compila. *(sin verificar en el Editor)* |
| `com.unity.services.multiplayer` | 2.6.0 | 6000.0 | Sesiones, Lobby y Relay unificados. Requiere `services.core`, `qos`, `collections`. |
| `com.unity.services.authentication` | a fijar | — | Identidad anónima para empezar. |
| `com.unity.multiplayer.playmode` | a fijar | — | Probar varios jugadores en el Editor. |
| Steamworks | Steamworks.NET o Facepunch.Steamworks | — | Solo en la fase de lanzamiento en Steam. Revisar licencia al integrar. |

No se instaló nada. Antes de instalar: crear la rama, añadir los paquetes en una prueba aislada y compilar en Unity 6000.0.58f2.

## G. Costos potenciales *(sin verificar: precios vigentes a confirmar en los paneles oficiales antes de decidir)*

- **Relay + Lobby/Sesiones (Unity Gaming Services)**: se paga por uso; existe nivel gratuito. Para pruebas con 8 jugadores el costo esperado es **cercano a cero**. Hay que leer los límites actuales en el panel de Unity antes de comprometer un lanzamiento.
- **Host Relay**: el tráfico pasa por Relay; el anfitrión necesita buena subida. Sin costo de servidor propio.
- **Servidor dedicado (mundo persistente)**: costo **fijo mensual** por servidor (VPS o servicio de hosting de juegos) más base de datos. Unity Multiplay Hosting está discontinuado para nuevas asignaciones *(dato aportado por el fundador, sin verificar aquí)*, así que no se diseña sobre él. Alternativas a evaluar con cotización real: VPS propio con build Linux headless, o un proveedor de hosting de juegos.
- **Ancho de banda *(estimación)***: con sincronización por relevancia, 8 jugadores deberían quedar en decenas de KB/s por cliente. Se mide en la prueba técnica, no se asume.
- **Photon Fusion 2 / licencias**: no se compra nada hasta que las pruebas con NGO fallen contra requisitos concretos.

## H. Diseño de arquitectura multiplayer

Nueva capa `HuesoOxido.Multiplayer` (asmdef propio) **sin referencias desde los módulos actuales**; los módulos existentes solo conocen interfaces de `Core`:

```
Core (interfaces)         IGameAuthority, IPlayerRegistry, IItemIdIssuer, IClock
  ▲
Multiplayer.Core          reglas puras: PickupArbiter, OperationLedger (idempotencia), ScoreBoard
Multiplayer.Offline       OfflineAuthority  → el comportamiento actual, sin red
Multiplayer.Netcode       NgoAuthority      → NGO (host Relay o servidor dedicado)
Multiplayer.Sessions      crear/unirse/código/invitación (Multiplayer Services)
Multiplayer.Persistence   IWorldStore / IProfileStore (local hoy, remoto mañana)
```

Reglas de red (se mantienen las de la propuesta del fundador):

| Sistema | Red |
|---|---|
| Jugador | posición/rotación/estado de animación, interpolado |
| Detector | el cliente pide lectura; el servidor devuelve **señal** |
| Excavación | el servidor valida distancia/herramienta/estado y decide el resultado |
| Pozo | evento compacto (pos, progreso, semilla) → cada cliente dibuja su propio pozo |
| Reliquia | `NetworkObject` con uid emitido por el servidor y un único propietario |
| Objetos físicos importantes | física en el servidor, `NetworkTransform` con interpolación |
| Agua, partículas, sonidos, pisadas | locales; se derivan de posición y estado ambiental |
| Fauna | decisiones en el servidor, posiciones por relevancia |
| Clima y hora | estado del servidor (hora de inicio + velocidad) |

## I. Plan por etapas y J. Esfuerzo *(estimación en semanas de trabajo con Claude, una persona revisando)*

| Etapa | Contenido | Esfuerzo |
|---|---|---|
| A | Auditoría (este informe) | hecha |
| B | Interfaces y capa `Multiplayer.Core/Offline`, rama aislada, tests | 1 |
| C | Dos jugadores por Relay: sesión, código, movimiento | 2–3 |
| D | Ocho jugadores y desconexión/reconexión | 1–2 |
| E | Personaje, animación y equipamiento replicados | 2 |
| F | Excavación y reliquias con autoridad del servidor | 3–4 |
| G | Inventarios y economía transaccionales | 2–3 |
| H | Mundo y ambiente: clima, fauna, físicas | 2–3 |
| I | Cooperativo, competitivo, híbrido, clasificación | 2–3 |
| J | Persistencia remota | 3–4 |
| K | Servidor dedicado Linux headless | 2–3 |
| L | Validación, 8 clientes reales, Steam | 2–4 |

Total orientativo: **22–32 semanas**. El "primer hito" (8 jugadores caminan, detectan, excavan el mismo terreno, encuentran la misma reliquia sin duplicarla) cae al final de **la etapa F**, unas **10–14 semanas** desde hoy.

## K. Mantener el modo offline

- `IGameAuthority` con dos implementaciones: `OfflineAuthority` (calca el comportamiento actual, es el valor por defecto) y `NgoAuthority`.
- Los asmdef de red **no** son referenciados por `Core`, `Player`, `Inventory`, etc. Si se borran, el juego individual sigue compilando.
- `GameBootstrap` elige autoridad por modo de arranque; sin red crea `OfflineAuthority`.
- El guardado actual (`SaveData v1`) no cambia: el perfil remoto se añade como versión 2 con migración, nunca reemplazándolo.
- Los 316 tests existentes más la auditoría corren tras cada módulo.

## L. De Relay a servidor dedicado

- Mismo NGO: la diferencia es **quién es el servidor**. `NgoAuthority` se escribe contra `NetworkManager` sin asumir que el anfitrión es un jugador.
- Se evita `IsHost` en la lógica de juego; se usa `IsServer`.
- Persistencia detrás de `IWorldStore`; el servidor dedicado la implementa contra base de datos.
- Build **Dedicated Server** (Linux headless) como objetivo adicional; el mismo código de `Multiplayer.Netcode`.
- Sesiones: Relay para expediciones privadas, conexión directa/asignación para mundo persistente.

## Etapa 1 (preparación) — alcance propuesto

Solo lo que **no cambia el juego**:

1. Rama `feature/multiplayer-foundation`.
2. Asmdef `HuesoOxido.Multiplayer` aislado (nadie lo referencia).
3. Lógica pura con tests: `PickupArbiter` (dos jugadores piden la misma reliquia: gana uno, sin duplicar), `OperationLedger` (operaciones idempotentes por id de solicitud).
4. `IGameAuthority` + `OfflineAuthority`, sin conectarla todavía al juego.
5. **Sin paquetes instalados.**

Se detiene ahí a la espera de revisión.

## Qué necesita validación manual del fundador

- Aprobar los costos reales de Relay/hosting tras revisar los paneles de Unity.
- Confirmar que el lanzamiento individual va primero.
- Probar el resultado de la Etapa 1 solo si se quiere ver los tests; no hay nada jugable nuevo.


---
---

# PARTE II — Nueva visión: aventura, exploración, supervivencia, arqueología y multiplayer

Estado: **plan, no implementación**. Lo verificado en el repo está marcado *(verificado)*; el resto es diseño y estimación.

## 1. Nueva definición del producto

**HiddenTreasures** es un juego de **expediciones**: el jugador prepara un campamento y un vehículo, viaja a un **territorio** remoto, lo explora, sobrevive a su clima y sus peligros, y descubre lo que esconde. **Encontrar tesoros es el motivo para ir; sobrevivir y entender el territorio es la experiencia.**

Pilares (propios, sin copiar mecánicas ni identidad de las referencias):

1. **Expedición**: preparar → viajar → explorar → volver con algo que contar. Cada salida tiene riesgo y recompensa.
2. **Territorio con carácter**: cada lugar tiene su clima, su fauna, sus recursos y su secreto. No son "mapas con otra textura".
3. **Descubrimiento arqueológico**: detectar, excavar, identificar, restaurar y exhibir (ya existe y es el núcleo).
4. **Supervivencia amable**: necesidades que crean decisiones, no tareas repetitivas. Sin muerte frustrante: el desmayo y el rescate ya existen *(verificado: `Collapsing`, `RescueService`)*.
5. **Misterio atmosférico**: tensión ambiental ocasional; no es un juego de terror continuo.
6. **Juntos o por separado**: hasta 8 jugadores, cooperativo, competitivo o híbrido; también se juega solo.

Reglas de tono: los peligros son **sistemas de juego** (clima, fauna, terreno, zonas restringidas, señales de grupos criminales ficticios como amenaza narrativa que se evita o se sortea). **Sin mecánicas de combate violento contra personas.**

Identidad visual: realista (mismo estilo que el resto del juego), no cúbica, con la referencia de calidad que mostró el fundador (pozos reales, pasto denso, manos con guantes, menú radial oscuro con selección naranja).

## 2. Arquitectura completa

Principio rector: **cada sistema nuevo es un módulo con tres capas separadas**, para que pueda funcionar offline y luego en red sin reescribirse:

```
Reglas (puras, sin Unity)   →  decisiones y estado: testeables, serializables
Autoridad (IGameAuthority)  →  quién decide: Offline hoy, servidor mañana
Presentación (Unity)        →  modelos, partículas, sonido: siempre local
```

Esto aplica a todo lo nuevo (Territorio, Supervivencia, Construcción, Vehículos, Eventos, Peligros). Es la forma barata de "diseñar para servidor" desde el primer módulo.

### 2.1 Módulos nuevos (asmdef independientes; ningún módulo existente los referencia)

| Módulo | Responsabilidad |
|---|---|
| `HuesoOxido.Territories` | `TerritoryProfile` (datos): bioma (reutiliza `BiomeProfile`), clima, temperatura, fauna, flora, recursos, dificultad, riesgos, puntos de interés, ruinas, reliquias, eventos, sonidos y reglas de exploración. Registro de territorios y selección. |
| `HuesoOxido.Survival` (ampliar el existente) | Hambre, sed, temperatura (ya existen) + fatiga/descanso, heridas, enfermedades, agua potable, comida. |
| `HuesoOxido.Crafting` | Recetas, estaciones, fabricación de herramientas, recursos naturales. |
| `HuesoOxido.Building` | Piezas modulares con *sockets*, colocación, validación de terreno, estructuras persistentes (carpa, fogata, refugio, depósito, mesa, estación de reparación, madera, muelle, mejoras). |
| `HuesoOxido.Vehicles` (ampliar `Vehicle`) | `VehicleSpec` (datos) + modelos de conducción terrestre, moto, acuático. Combustible, daño, reparación, carga, pasajeros. |
| `HuesoOxido.Hazards` | Amenazas por territorio: fauna peligrosa, clima extremo, inundaciones, terreno difícil, zonas restringidas. |
| `HuesoOxido.WorldEvents` | `EventDirector`: eventos ambientales y narrativos (sonidos, huellas, restos de expediciones, objetos extraños, apariciones) con presupuesto de tensión. |
| `HuesoOxido.Multiplayer.*` | Capa de red descrita en la Parte I. |
| `HuesoOxido.Persistence` | `IWorldStore` / `IProfileStore` (local hoy, remoto después). |

### 2.2 Territorios: modelo de datos

Un territorio es **un conjunto de datos + reglas**, no código nuevo por bioma:

```
TerritoryProfile
 ├─ Biome        → BiomeProfile existente (relieve, suelo, agua, niebla, luz)
 ├─ Climate      → rangos de temperatura, lluvia, humedad, viento, ciclos y eventos extremos
 ├─ Fauna / Flora → tablas ponderadas (qué aparece, dónde, cuánto)
 ├─ Resources    → qué se recolecta y con qué herramienta
 ├─ Hazards      → HazardSet (riesgos propios)
 ├─ PointsOfInterest, Ruins, RelicTable (reutiliza LootTable/SiteLoot)
 ├─ EventTable   → eventos que puede disparar el EventDirector
 ├─ Ambience     → sonidos ambientales
 └─ Rules        → requisitos de entrada (permiso, equipo), dificultad
```

Cada territorio es **un mundo generado por semilla** (como hoy), no un mapa gigante único: "mundo abierto por territorios" = territorios grandes y densos entre los que se viaja. Esto mantiene el rendimiento en la RX 580 y reutiliza la generación determinista que también hace posible el multiplayer.

### 2.3 Supervivencia

Se amplía `NeedsModel` *(verificado: hidratación, saciedad, temperatura corporal, equilibrio térmico por abrigo/calor, desmayo)* sin romperlo. Se añaden como componentes independientes: **fatiga/descanso**, **heridas** (leves, con tratamiento), **enfermedades** (por agua/insectos/frío, curables), **agua potable** (hervir, filtrar), **refugio** (reduce exposición). Equilibrio: cada necesidad tiene **ritmo lento, aviso temprano y una solución a mano** (principio "decisión, no tarea"); se ajusta con pruebas de ritmo en simulación pura antes de jugarlo.

### 2.4 Construcción (realista, no cúbica)

- Piezas con **sockets** (puntos de encaje) sobre modelos reales (madera, lona, soportes), colocación con previsualización y validación de pendiente/agua.
- Estado = **lista de piezas** (id, tipo, posición, rotación, vida) → pequeña, serializable, sincronizable y persistente. Nunca mallas.
- Estaciones (mesa de trabajo, reparación, depósito) reutilizan lo existente *(verificado: mesa, mejoras de casa, baúl)*.
- Multiplayer: el servidor valida colocación; los clientes dibujan.

### 2.5 Vehículos

`VehicleSpec` (datos) + comportamiento por familia:

| Familia | Estado | Notas |
|---|---|---|
| Camioneta 4x4 | **existe** *(verificado: suspensión por raycast, combustible, tracción por superficie)* | Base para daño, carga y pasajeros. |
| Auto, moto, vehículo de expedición | mismo núcleo con otros parámetros | La moto necesita equilibrio propio. |
| Lancha / barco | **nuevo** | Flotación en varios puntos (reutiliza `WaterPhysics`), corriente del río, combustible. |

Cada vehículo contempla combustible *(existe `FuelTank`)*, daño y reparación, capacidad de carga, asientos y guardado. **Se desarrolla de uno en uno.**

### 2.6 Misterio y eventos

`EventDirector` decide **cuándo y qué** pasa según el territorio, la hora, el clima y la "tensión" acumulada. Tipos: sonidos inexplicables, huellas, restos de expedición, objetos extraños, historias ambientales (notas, grabaciones), apariciones ocasionales. Reglas: **presupuesto de tensión** y tiempos de enfriamiento para que el terror sea **atmosférico y espaciado**; todo determinista por semilla para que en multiplayer lo decida el servidor y los clientes solo lo vean/oigan. Se apoya en `FieldJournal` *(verificado)* para archivar lo descubierto.

### 2.7 Peligros

`HazardSet` por territorio, cada peligro con **señal previa, contramedida y consecuencia moderada** (nunca muerte instantánea): fauna que se evita o ahuyenta, clima extremo, inundaciones que cambian el nivel del agua (reutiliza `WaterPhysics`/río), terreno difícil (reutiliza `Traction`), zonas restringidas, rastros de grupos ficticios como tensión narrativa.

### 2.8 Multiplayer, persistencia y compatibilidad

Se mantiene todo lo de la Parte I. Cada módulo nuevo expone **comandos** (intención del jugador) y **estado** (datos) separados de la presentación, de modo que `NgoAuthority` los valide sin tocar el módulo. El modo individual usa `OfflineAuthority` y sigue siendo el valor por defecto. El guardado actual (v1) no se rompe: cada módulo añade su sección versionada con migración.

## 3. Sistemas existentes reutilizables *(verificado en el repo)*

| Existente | Se reutiliza para |
|---|---|
| `BiomeProfile` con 4 biomas (bosque/ruinas, desierto, nieve, pantano) y sus perfiles de relieve, suelo, agua, niebla, luz, temperatura | Base de los territorios B, C, D y parte de A. |
| `NeedsModel`, `EnergyComponent`, `Provisions`, equipo y abrigo | Núcleo de supervivencia. |
| `HeightField`, `RiverPath`, lagos, agua, `WaterPhysics`, `WaterFx` | Amazonia, islas, inundaciones, lanchas. |
| Clima, lluvia, humedad (`Wetness`), día/noche | Clima por territorio. |
| `WildlifeSystem` + `WanderBrain` | Fauna (inofensiva y peligrosa con otros estados). |
| `VehicleController`, `FuelTank`, `Traction` | Vehículos terrestres. |
| Detector, excavación, `SiteLoot`/`LootTable`, restauración, colección, museo, economía, contratos, `FieldJournal` | Arqueología y objetivos. |
| `ExpeditionPlanner`, `RescueService`, `QuestManager`, tutorial | Preparación de expedición y red de seguridad. |
| `PhysicalProp`, `FindPop`, `GroundMarks` | Física y presentación. |
| Pipeline de arte (`ArtLibrary`, `prep.mjs`) | Incorporar modelos nuevos. |

## 4. Sistemas nuevos necesarios

Construcción modular · fabricación y recolección · enfermedades/heridas/fatiga · agua potable · `EventDirector` · `HazardSet` · `TerritoryProfile` + registro · vehículos acuáticos y moto · daño y reparación de vehículos · pasajeros · navegación de fauna peligrosa · audio ambiental por territorio · capa `Multiplayer` · persistencia remota · flora y fauna nuevas (arte).

## 5. Dependencias técnicas

- **Unity 6000.0.58f2 URP 17** (fijo; NGO 3.x no es compatible, usar 2.14.0).
- Paquetes de red de la Parte I (no instalados).
- Navegación de fauna: hoy `WanderBrain` con chequeo de obstáculos; para animales peligrosos evaluar `com.unity.ai.navigation` *(sin verificar compatibilidad con terreno generado en tiempo de ejecución)* o seguir con steering propio.
- Vegetación densa: `InstancedVegetation` existente; la selva exigirá medir con la RX 580 *(no medido)*.
- Arte nuevo: Sketchfab CC BY / CC0, Poly Haven, ambientCG, Kenney; Asset Store con licencia que permita redistribuir (repo público: no commitear paquetes de pago).
- Audio ambiental: grabaciones libres reales (no procedural, regla 1).

## 6. Riesgos de desarrollo

| Riesgo | Gravedad | Mitigación |
|---|---|---|
| **Alcance**: esta visión es varias veces mayor que el juego actual; un equipo pequeño no la termina en meses | **Crítica** | Lanzar por versiones; cada versión debe ser jugable y vendible sola. |
| Multiplicar por 2–3 el costo de cada sistema al hacerlo "multiplayer-ready" | Alta | Las tres capas por módulo; red solo después de que el sistema funcione offline. |
| Rendimiento de la selva (vegetación densa, agua, fauna) en RX 580 | Alta | Medir temprano con un territorio de prueba; escalado de calidad. |
| Equilibrio de supervivencia (aburrido o frustrante) | Alta | Simulación en lote de ritmos, parámetros expuestos, pruebas de jugadores reales. |
| Tono de terror y "grupos criminales" (clasificación por edades, plataformas) | Media | Amenazas indirectas, sin violencia gráfica; revisar políticas de Steam antes de comprometer arte. |
| Arte: cada territorio pide flora, fauna, ruinas y sonidos nuevos | Alta | Presupuesto de arte ya previsto (`ARTE_PRESUPUESTO.md`); un territorio a la vez. |
| Persistencia y guardados | Media | Versionado con migración desde v1. |
| Vehículos acuáticos y moto: física propia | Media | Después de lo terrestre; un vehículo por versión. |
| Cheats por estado en cliente | Media | Servidor dueño de hallazgos y eventos (Parte I). |

## 7. Estimación de complejidad *(estimación relativa: S ≤ 1 sem, M 2–3, L 4–6, XL 8+; una persona revisando con Claude)*

| Sistema | Complejidad | Offline | Red añade |
|---|---|---|---|
| `TerritoryProfile` + registro (reutiliza biomas) | M | M | S |
| Supervivencia ampliada (fatiga, heridas, enfermedades, agua) | L | L | M |
| Recolección y fabricación | L | L | M |
| Construcción modular + persistencia | XL | XL | L |
| `EventDirector` + contenido de eventos | L | L | M |
| Peligros por territorio (fauna, clima, inundaciones) | L | L | M |
| Daño/reparación/carga/pasajeros de vehículos | L | L | L |
| Lancha/barco | L | L | M |
| Moto | M | M | M |
| Territorio nuevo con arte completo (cada uno) | XL | XL | S |
| Multiplayer base (Parte I etapas B–F) | XL | — | XL |
| Persistencia remota + servidor dedicado | XL | — | XL |

## 8. Orden de implementación recomendado

1. **Cerrar y lanzar la versión individual actual** (validar jugando, rendimiento, guardado, arte pendiente).
2. **Preparación en paralelo, sin riesgo**: interfaces de autoridad (`IGameAuthority`, Etapa 1 de la Parte I) y rama aislada.
3. **`TerritoryProfile`** sobre los biomas existentes (sin cambiar el juego; el bosque actual pasa a ser el territorio #1 definido por datos).
4. **Primer territorio nuevo** (propuesta en §9) con su clima, fauna y eventos básicos.
5. **Supervivencia ampliada** (fatiga, heridas, agua potable).
6. **Recolección + fabricación + campamento/construcción**.
7. **`EventDirector` y misterio** (con el territorio ya vivo).
8. **Peligros del territorio** (fauna, inundación).
9. **Vehículos**: daño/carga/pasajeros; luego lancha.
10. **Multiplayer** por etapas (Parte I: B→F primero).
11. **Persistencia remota y servidor dedicado**.
12. **Territorios adicionales** como actualizaciones de contenido.

Criterio de parada: cada paso termina con juego jugable, tests, auditoría y guardado compatible antes de pasar al siguiente.

## 9. Propuesta de primer territorio: **Amazonia — "Río y selva"**

Motivos: ya existen **río, lagos, lluvia, humedad, niebla, fauna y biomas de bosque/pantano** *(verificado)*; es el que más reutiliza y el que mejor mezcla supervivencia, agua, lanchas e inundaciones.

Corte vertical (lo mínimo que se siente como Amazonia):

- Bioma: selva húmeda (partiendo de `forest_ruins` + `swamp_mire`): vegetación densa, suelo de hojarasca, calor y humedad altos, lluvia frecuente, río principal navegable.
- Supervivencia: sed/calor como protagonistas, agua potable obligatoria, insectos/enfermedad leve, fatiga por humedad.
- Peligros: crecida del río (cambia el nivel del agua, cierra caminos), terreno de barro (usa `Traction`), fauna que se evita (señales previas), zona restringida con rastros de un campamento ilegal ficticio.
- Arqueología: ruinas de una **civilización ficticia** (evitar representar mal a pueblos reales), reliquias propias.
- Misterio: sonidos sin origen, huellas, restos de una expedición anterior con notas.
- Vehículo: la 4x4 existente + **una lancha** como primer vehículo nuevo.
- Sin construir todavía: moto, barco grande, resto de territorios.

## 10. Plan de lanzamiento por versiones

| Versión | Contenido | Condición para publicar |
|---|---|---|
| **1.0 (individual)** | Juego actual: exploración, detector, excavación, hallazgos con modelo real, física, agua, fauna, campamento, tienda, restauración, museo | Validado jugando por el fundador, guardado estable, rendimiento medido en la RX 580 |
| **1.1 Amazonia** | `TerritoryProfile`, territorio Amazonia, supervivencia ampliada, peligros básicos, eventos de misterio | Territorio completo y jugable solo |
| **1.2 Campamento** | Recolección, fabricación, construcción modular persistente | Persistencia y guardado v2 probados |
| **1.3 Vehículos** | Daño, carga, pasajeros, lancha | Física estable |
| **2.0 Expediciones cooperativas** | Hasta 8 jugadores, sesión privada por código, host Relay (se avisa que no es servidor seguro) | Prueba técnica con 8 clientes reales: latencia, consumo y estabilidad |
| **2.1 Competitivo e híbrido** | Puntuación, clasificación, reparto de hallazgos | Anti-duplicación y economía transaccional probadas |
| **2.5 Mundo persistente** | Backend, servidor dedicado, guardado remoto | Costos validados con precios vigentes |
| **3.x Territorios** | Ruinas, montañas nevadas, desierto, islas y costas (uno por actualización) | Un territorio por vez |

**Honestidad de plazos:** la versión 1.0 es la única que depende de lo ya construido; las siguientes son meses de trabajo. Publicar multiplayer sin pruebas con clientes reales no se recomienda.

## Qué se necesita del fundador

1. Confirmar el orden de §8 (en especial: 1.0 individual primero).
2. Confirmar Amazonia como primer territorio.
3. Probar la 1.0 jugando en el Mac M1 (Unity 6000.0.58f2) y enviar capturas/Console.
4. Decidir presupuesto de arte para flora/fauna de selva (Asset Store con licencia de redistribución, o sólo recursos libres).
