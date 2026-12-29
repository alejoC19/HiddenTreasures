# D2 — Basura, reciclaje y materiales: auditoría y diseño técnico

Estado: diseño previo a implementar. *(verificado)* = comprobado leyendo el código.

## 1. Auditoría de lo que existe

| Pieza | Hoy *(verificado)* | Consecuencia para D2 |
|---|---|---|
| `InventoryModel` (mochila/baúl) | Lista de `ItemInstance` (uid único, `Condition`), **un objeto = una ranura**, límite de peso y de ranuras, `TryAdd/Remove/Transfer`. | Perfecto para objetos únicos. **No sirve para apilar**: 300 clavos llenarían las ranuras. Se reutiliza para lo que sí es único y se añade un contenedor apilable pequeño. |
| `JunkItems` (8 tipos) | Fuera del catálogo a propósito; `GameDirector.OnFound` **los descarta en el acto**. | Se mantiene intacto lo que genera el mundo hoy. La biblioteca ampliada va aparte y no cambia los sitios de las partidas existentes. |
| `FindWorkbook` / `CleaningSession` | Suciedad, autenticidad estable por uid, limpieza por sectores con pistas. | Se **reutiliza** el estado del objeto (`Condition`) como entrada del desarme. No se toca. |
| `FindProfiles` | Edad, origen e historia de 12 piezas. | Define qué objetos son **históricos** y por tanto se aconseja *no* desarmarlos. |
| Guardado | `SaveData` v1 con bloques **opcionales** (`Has`), `SaveMigrator` rellena nulos, `GameSaveCodec.Capture/Apply` con `SaveBundle` opcional. | Se añade un bloque `Materials` opcional: un guardado viejo carga igual. |
| Carga | `ILoadSource.LoadFraction` (de la mochila) frena al jugador. | El peso de los materiales se **expone** (`TotalWeightKg`) pero no se suma todavía a esa carga (quedaría para el sistema de carga). |
| Economía | `TradingService` vende `ItemInstance` por `BaseValue`. | Los materiales **no tienen precio** de venta: evita economía inflada. |

## 2. Decisiones de diseño

1. **Materiales = contadores apilables, no objetos.** `MaterialStash`: `(materialId, grado) → cantidad`, con tope por material y tope opcional de peso. Sin uid por unidad.
2. **Calidad en tres grados** (Pobre / Normal / Buena), no un número continuo: apila sin explotar el inventario y se entiende en pantalla.
3. **Qué se puede desarmar lo define un perfil de datos** (`SalvageProfile`): composición en unidades por material. Si no tiene perfil, **no es reciclable** (el papel de aluminio da algo mínimo; la anilla de lata, nada).
4. **Rendimiento = composición × estado × método.** Tres métodos: *a mano* (rápido, poco y de grado Pobre), *con herramientas* (más y Normal), *en el taller* (casi todo y Bueno). Determinista: el redondeo sale del uid, no de un azar oculto.
5. **Lo histórico no se desarma por accidente**: el asesor (`SalvageAdvisor`) devuelve las opciones con consecuencias (conservar, llevar al campamento, desarmar con vista previa, descartar) y avisa cuando la pieza tiene valor histórico o de colección.
6. **Operaciones atómicas e idempotentes**: cada acción lleva un `operationId`; repetirla devuelve el mismo resultado sin cambiar nada (clave para red y para doble clic).
7. **Personal vs. campamento**: `CampStore` agrupa la reserva personal y la compartida del campamento; `Deposit` mueve entre ellas con la misma idempotencia. Hoy es local; mañana la autoridad es el servidor.
8. **Consumidores sin acoplarse al detector**: `IMaterialSource` + `MaterialCost` + `MaterialRequest` (propósito: reparar herramienta, vehículo, fabricar, construir). Reparación, fabricación y construcción futuras solo conocen esa interfaz.
9. **Sin presión de saqueo**: la recolección es opcional, el progreso no exige fabricar, y los materiales no se venden.

## 3. Módulos (commits pequeños)

| Módulo | Contenido | Toca el juego |
|---|---|---|
| **M1** | `MaterialGroup`, `MaterialDefinition`, `MaterialCatalog` (~20 materiales: metales, componentes, construcción, cerámica/vidrio, textil, electrónica, orgánico) | No |
| **M2** | `MaterialStash` (apilable, topes, peso, validación, instantánea/restauración) | No |
| **M3** | `SalvageProfile`, `SalvageRules` (rendimiento), biblioteca ampliada de basura (~32 tipos) | No |
| **M4** | `OperationLedger`, `SalvageService` (desarmar desde la mochila o en el campo), `SalvageAdvisor` | No |
| **M5** | `IMaterialSource`, `MaterialCost/Request`, `CampStore` (personal vs. campamento) | No |
| **M6** | Guardado: `MaterialsDto` opcional, `SaveBundle`/`GameSaveCodec`, `GameServices` con las dos reservas | **Sí, solo persistencia** |

## 4. Archivos

- **Nuevos:** `Scripts/Materials/*` (asmdef `HuesoOxido.Materials`, referencia `Core` e `Inventory`), `Tests/EditMode/Material*Tests.cs`.
- **Modificados (mínimo):** `SaveSystem/SaveData.cs` (bloque opcional + migración), `SaveSystem/GameSaveCodec.cs` (capturar/restaurar si existe), `SaveSystem/HuesoOxido.SaveSystem.asmdef` y `Bootstrap/HuesoOxido.Bootstrap.asmdef` (referencia), `Bootstrap/GameContext.cs` (dos reservas en `GameServices`), `Tests/EditMode/*.asmdef` (referencia).
- **No se modifican:** `InventoryModel`, `JunkItems`, `DefaultItems`, `FindWorkbook`, `GameDirector.OnFound`, la tienda.

## 5. Qué queda fuera de D2 (a propósito)

La interfaz de decisión (conservar / llevar / desarmar), la sustitución del descarte automático en `GameDirector.OnFound`, sumar el peso de los materiales a la carga del jugador, recetas, reparación, construcción, y el arte (íconos) de la basura nueva. El diseño las deja enchufables.
