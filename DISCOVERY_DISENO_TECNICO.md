# Hidden Treasures — Sistema de descubrimientos y recompensas variables
## Auditoría y diseño técnico

Principio: **no todas las búsquedas terminan en un tesoro, pero todas pueden contar una historia.**
Estado: diseño + auditoría. Lo marcado *(verificado)* se comprobó leyendo el código; lo demás es diseño o estimación.

---

## 1. Auditoría de lo que ya existe

| Sistema | Qué hace hoy *(verificado)* | Conectado al juego | Límite frente a la nueva visión |
|---|---|---|---|
| **`Rarity`** (`Core/Enums.cs`) | 5 niveles: Común, Poco común, Raro, Épico, Legendario. No se guarda en el save (solo ids). | Sí (colores, XP, UI) | Faltan *Basura*, *Interesante*, *Excepcional*; mezcla rareza con valor económico. |
| **`LootTable`** | Elige por rareza con pesos fijos 50/28/13/6/2.5, determinista con `Random`. | Sí | Es el "loot genérico" que se pidió evitar: no mira territorio, profundidad, suelo ni historia. |
| **`SiteLoot` + `JunkItems`** | 70 % de las señales es chatarra (8 tipos), el resto sale de `LootTable`. | Sí, solo cuando `SiteSeed != 0`; con `SiteSeed == 0` se mantiene la disposición fija de guardados viejos | Pocos tipos de chatarra; la chatarra **se descarta en el acto** (`GameDirector.OnFound`): no sirve para nada. |
| **`BuriedSite` / `SiteRegistry`** | Un objeto de escena por sitio: `siteId`, `itemId`, `depth`, `digSeconds`. Un sitio = un objeto. | Sí | Sin capas de suelo, sin grupos, sin fragmentos, sin parcialmente enterrado, sin falsas señales sin objeto. Todo vive en el cliente. |
| **`MetalDetector`** | Señal 0..1 = `(1 − distancia/alcance)^1.4` al sitio más cercano; `digReadyRadius`. | Sí | Sin material, tamaño, orientación, mineralización, interferencia, señales múltiples ni diferencias de equipo (solo `rangeBonus`). **Siempre dice la verdad.** |
| **`DigController` + `DigTechnique`** | Progreso por tiempo; el plan de herramienta (manos, paleta, pala, pico) decide velocidad, energía y **riesgo de dañar la pieza**. | Sí (`GameBootstrap` usa `DigTechnique.Plan`) | Una sola capa de suelo, resultado único, sin grupos ni fragmentos. |
| **`FindWorkbook` + `FindProfiles`** | Suciedad, identificación, autenticidad estable por uid, valoración (sucia, sin identificar, falsa, antigüedad). Perfiles de 12 piezas con edad, origen e historia. | Sí (guardado en `GameSaveCodec`) | Perfiles escritos a mano; sin procedencia, sin investigación ni comparación. |
| **`CleaningSession`** | Limpieza por 6 sectores con presión, daño y **pistas** de autenticidad, determinista por uid. | Lógica con tests; **no encontré uso en UI ni en `Bootstrap`** | Falta conectarla a una interfaz y añadir inscripciones y reconstrucción. |
| **`CollectionLog` + `FieldJournal`** | Piezas descubiertas, duplicados, exhibidas; libreta de sitios ("???" hasta desenterrar). | Sí | No registra procedencia, restauración, colecciones ni historias. |
| **`FindPop` / `FindReveal`** | Modelo 3D real que sale del pozo con física (esta semana). | Sí | Presentación de un solo paso. |
| **`QuestManager`, `ContractBoard`** | Misiones y contratos por conteo de piezas. | Sí | Sin pistas encadenadas ni investigaciones. |
| **Guardado** | `SaveData v1`: ids, estados, colección, libreta. | Sí | Hay que extenderlo sin romperlo. |

**Conclusión de la auditoría:** el esqueleto del bucle ya existe y funciona (señal → pozo → hallazgo → limpieza → valor → colección). Lo que falta es **contexto** (de dónde sale cada cosa), **incertidumbre** (detector que no siempre dice la verdad), **profundidad** (capas, grupos, fragmentos) y **memoria** (códice y pistas). Nada de lo existente se reemplaza: se **envuelve y se extiende**.

---

## 2. Principios de diseño

1. **Compatibilidad primero.** Los guardados v1 y la disposición fija con `SiteSeed == 0` siguen funcionando. Lo nuevo se activa por datos y versión.
2. **Datos, no código por territorio.** Cada territorio aporta tablas; la lógica es única.
3. **Servidor decide, cliente muestra.** Lo que hay bajo cada señal se calcula de `(semilla del mundo, id del sitio)` en el servidor; el cliente no recibe el contenido hasta que la excavación lo revela.
4. **Recompensa honesta.** Sin cajas de botín, sin apuestas, **sin "piedad" oculta** (sin contadores que suban la probabilidad tras rachas malas), sin probabilidades que cambien para alargar sesiones. Las tablas son datos legibles y verificables.
5. **Compacto.** Un sitio enterrado es un registro de datos de ~16 bytes; el modelo 3D se instancia solo cuando se desentierra.

---

## 3. Modelo de datos

### 3.1 Categorías de descubrimiento (`DiscoveryTier`)

`Basura · Común · Poco común · Interesante · Raro · Excepcional · Legendario`

- Es un enum **nuevo y separado** de `Rarity`. `Rarity` se queda como está (colores, XP, UI, economía); cada pieza declara además su `DiscoveryTier`, con un mapeo por defecto desde `Rarity` para el catálogo actual (Común→Común, Poco común→Poco común, Raro→Raro, Épico→Excepcional, Legendario→Legendario).
- Mide **rareza de descubrimiento**, no precio: una moneda común puede tener alto *valor histórico* y bajo *valor de mercado*. Cada pieza tiene `MarketValue` (ya existe) e `HistoricalValue` (nuevo, alimenta el códice y las pistas).

### 3.2 Generación contextual

```
DiscoveryContext (de dónde estoy cavando)
 ├─ Territory, Biome
 ├─ SiteKind        campamento, aldea, camino, vado, tumba, taller, vertedero, naufragio, campo de batalla, ...
 ├─ Era / AgeBand   moderno, siglo XX, colonial, medieval, antiguo, prehistórico
 ├─ HumanActivity   0..1 densidad de actividad humana en el lugar
 ├─ Settlement      tipo de asentamiento
 ├─ Depth, SoilLayer
 ├─ ArchaeologicalZone, HistoricalEvents[]
 └─ DetectorClass   (solo afecta lo que se encuentra por señal, no lo que hay)

DiscoveryTable (por territorio, configurable)
 └─ Entry { itemId | grupo, Tier, Weight, Conditions{ SiteKinds, Eras, MinDepth, MaxDepth, Soils, Zones, Events }, Group?, Fragments? }

DiscoveryGenerator.Roll(context, table, rng) -> DiscoveredSite
```

- Solo entran en el sorteo las entradas cuyas **condiciones** se cumplen en ese contexto (consistencia histórica: no aparece un denario romano en un vertedero moderno).
- `rng` se siembra con `hash(worldSeed, siteId)`: **reproducible** (verificable y auditable) y sin dependencia de lo que pasó antes (sin racha oculta).
- `DiscoveredSite` = registro compacto `{ siteId, x, z (cuantizados), depth, tableEntry, flags (parcial, grupo, fragmentado, falsa señal), clusterId }`.

### 3.3 Basura y objetos comunes con utilidad

- La chatarra deja de **descartarse**. Se divide en dos destinos:
  1. **Materiales apilables** (hierro, aluminio, latón, vidrio, cerámica, tela): contadores, no `ItemInstance`, para no llenar la mochila. Sirven para reciclaje, fabricación y reparación.
  2. **Registro** (códice): cada tipo de basura se anota la primera vez ("Tapa de botella — 1950s"), útil para datar el lugar y para coleccionistas.
- Cada tipo declara `Uses` (reciclaje, fabricación, reparación, investigación, colección, registro). Biblioteca objetivo: chapitas, latas, clavos, alambres, fragmentos metálicos, tapas, herramientas rotas, monedas modernas, restos de vehículos y maquinaria, cerámica, vidrio, restos de campamento. **Hoy hay 8 tipos**; el objetivo inicial son ~40, con arte buscado ya hecho (regla de buscar antes de inventar) y modelos solo para lo que se muestra.
- Nada de lo común da dinero automáticamente: el valor económico solo existe si el objeto lo tiene.

### 3.4 Detectorismo profundo (`DetectorModel`, lógica pura)

Entradas: objeto (conductividad del material, tamaño, orientación, profundidad), suelo (mineralización), interferencias (líneas eléctricas, tormenta, otro detector cercano), equipo (frecuencia, discriminación, rango, balance de suelo).
Salida `DetectorReading`:

| Campo | Qué significa |
|---|---|
| `Intensity` | fuerza de la señal (distancia, profundidad, tamaño, orientación) |
| `ConductivityId` | tono/identificador de material tipo 0–99 (hierro bajo, plata medio, oro/aluminio solapados) |
| `DepthEstimate ± Error` | profundidad estimada con error que **baja con mejor equipo y con la práctica de barrido** |
| `Width` | tamaño aproximado del blanco |
| `Ambiguous` | señales mezcladas (varios objetos, mineral caliente) |
| `Noise` | interferencia del entorno |

- **Falsas señales**: rocas "calientes" y suelo mineralizado generan señales **sin objeto**; el aluminio imita al oro (ya existe la nota "papel de aluminio suena como buena señal").
- **Señales múltiples**: un sitio puede ser un grupo de blancos; el barrido los separa por posición.
- **El equipo mejor da información más precisa, nunca revela automáticamente valor ni rareza.** Esto es una regla verificada por prueba automática.
- `MetalDetector` conserva su propiedad `Signal` (0..1) y su interfaz; el modelo nuevo se conecta detrás, así audio, visual y HUD no cambian.

### 3.5 Excavación con incertidumbre

- **Capas de suelo** por territorio/sitio (`SoilProfile`: humus, arcilla, grava, roca...) con dureza y velocidad propias; la profundidad atraviesa capas. Reutiliza `SoilKind`/`DigTechnique`.
- **Parcialmente enterrado**: el objeto asoma antes de terminar el pozo (pista visual y sonora).
- **Grupos**: un sitio entrega 2–6 objetos relacionados (restos de campamento, alijo, tumba) en la misma zona.
- **Fragmentos**: una pieza aparece rota en *k* partes; se encuentran por separado (o en el mismo pozo) y se **reconstruyen** al restaurar.
- **Daño**: ya existe `DamageRisk`; se amplía a rotura por técnica incorrecta cuando corresponde (cerámica fina con pala).
- **Presentación gradual** por etapas, no un único "¡hallazgo!": cambio de tierra → borde visible → pieza parcial → extracción (usa `FindPop` y `GroundMarks`).

### 3.6 Identificación y restauración

Se **extiende** `FindWorkbook`/`CleaningSession`, no se reemplazan:

`Hallada → Limpiada → Identificada → Investigada → Restaurada` (cada estado persiste por uid).

- **Inscripciones**: un sector de `CleaningSession` puede ocultar una inscripción que, al limpiarse, desbloquea una **pista** (§3.8).
- **Comparación histórica**: contrastar con el códice/catálogo mejora la certeza de autenticidad y datación.
- **Reconstrucción**: unir fragmentos aumenta el estado y el valor histórico.
- **Dos valores**: `MarketValue` (venta) e `HistoricalValue` (códice, misiones, pistas). Una pieza puede valer poco en el mercado y mucho para la historia.
- Conectar `CleaningSession` a una interfaz (hoy sin conectar) es una tarea de esta línea.

### 3.7 Códice de expedición

Persistente y offline. Registra por pieza: **procedencia** (territorio, sitio, profundidad, fecha, quién), estado (hallada/identificada/restaurada), **colecciones** y su avance, **descubrimientos especiales** e **historias**.
Base: `CollectionLog` + `FieldJournal` + `FindWorkbook`. Guardado como sección versionada en `SaveData` (v2 con migración desde v1; v1 sigue cargando).
Interfaz: libro/códice ilustrado con el kit de UI único del juego (regla 2), páginas por territorio.
Multiplayer: el servidor es la fuente de verdad del registro compartido; las uniones son **conmutativas** (conjuntos y contadores que solo crecen), así lo hecho offline se sincroniza sin conflictos.

### 3.8 Descubrimientos narrativos (pistas)

Un grafo de datos: `Pista → Investigación → Lugar/Evento`.

Ejemplo del enunciado: *medalla antigua → inscripción al limpiarla → investigación → asentamiento antiguo → nueva zona de exploración con sitios propios.*

- `Lead` { id, requisito (pieza/estado/inscripción), investigación (tiempo o tarea), desbloquea (zona, sitios, evento) }.
- Las zonas desbloqueadas generan sitios con `SiteKind` y era propios (misma semilla → mismo resultado para todos).
- Persisten en el perfil: conectan varias expediciones y territorios. Se apoya en `QuestManager`/`ContractBoard` como modelo de progreso.

### 3.9 Multiplayer (autoridad y reparto)

- **El servidor genera y asigna**: `Roll` corre solo en el servidor con `hash(worldSeed, siteId)`; los clientes nunca eligen ni influyen la probabilidad. Las tablas llevan `version + hash` que cliente y servidor comparan (si difieren, se rechaza la sesión).
- **Sin duplicación**: cada objeto tiene un uid emitido por el servidor y un reclamo atómico (`PickupArbiter`: el primer pedido válido gana; el resto recibe "ya tomado").
- **Sin generación inconsistente**: todos ven el mismo resultado porque sale de la misma semilla y se confirma por el servidor.
- **Eventos de hallazgo**: los de nivel *Raro* o superior emiten un evento sincronizado (luz, sonido, mensaje) para que los compañeros participen; el efecto es local.
- **Propiedad y reparto** (configurable al crear la expedición): *quien lo encuentra se lo queda*, *baúl común*, *reparto por turno* o *sorteo con semilla del servidor* (cooperativo); *puntos por tier e historia al descubridor* (competitivo); híbrido = dueño individual + bonus grupal.
- Detalle de red y etapas: ver `MULTIPLAYER_AUDITORIA.md`.

### 3.10 Rendimiento

- Sitios como structs compactos (~16 B); con 2 000 sitios ≈ 32 KB. Los `GameObject` de `BuriedSite` solo existen dentro de un radio (cuadrícula espacial); el detector consulta solo celdas cercanas (hoy recorre todos los sitios cada frame).
- Modelos 3D solo al desenterrar (ya es así vía `ArtLibrary`); `FindPop` y partículas con **pool**.
- Sin miles de cuerpos físicos activos: los fragmentos y grupos se materializan al excavar, con tope de `Rigidbody` activos.
- Sincronización: solo eventos y ids; nunca mallas.

---

## 4. Plan de pruebas (todas automáticas y sin Unity salvo las marcadas)

| Área | Prueba |
|---|---|
| **Distribución** | Monte Carlo de ≥100 000 sorteos: frecuencia observada por tier dentro de tolerancia estadística de la configurada, por territorio. |
| **Independencia** | La probabilidad de un sorteo **no cambia** según resultados anteriores ni tiempo de sesión (prueba de "sin piedad oculta"). |
| **Consistencia histórica** | Ninguna entrada aparece fuera de sus condiciones de era/sitio/profundidad. |
| **Por territorio** | Cada tabla produce solo objetos suyos; todo `itemId` existe en el catálogo. |
| **Profundidades** | Rango por tier y capa; nada por debajo de la capa permitida. |
| **Detector** | El equipo mejor reduce el error y el ruido pero **nunca** revela valor ni rareza; interferencia sube `Noise`; falsa señal no tiene objeto. |
| **Grupos y fragmentos** | Suma de fragmentos reconstruye la pieza; un grupo entrega todos sus objetos una sola vez. |
| **Identificación y restauración** | Transiciones válidas; idempotentes; persisten al guardar/cargar. |
| **Persistencia** | Round-trip v1 → v2; un guardado v1 carga sin pérdida. |
| **Reproducibilidad** | Misma `(semilla, siteId)` → mismo resultado en dos ejecuciones. |
| **Duplicación (multiplayer)** | Dos reclamos simultáneos de un objeto: solo uno gana. |
| **Rendimiento** | Presupuesto de memoria de sitios y tiempo de consulta del detector (medido, no asumido). |
| **Manual (fundador)** | Que la sensación de incertidumbre sea buena: no se puede automatizar. |

---

## 5. Implementación modular (orden)

| Módulo | Contenido | Toca el juego actual |
|---|---|---|
| **D1** | `HuesoOxido.Discovery` (lógica pura): `DiscoveryTier`, `DiscoveryContext`, `DiscoveryTable`, `DiscoveryGenerator`, verificador de distribución. **Tests.** | No (nada lo referencia) |
| D2 | Biblioteca de basura con utilidad y materiales apilables; búsqueda de arte | Cambia el destino de la chatarra |
| D3 | `DetectorModel` conectado detrás de `MetalDetector` | `Signal` sigue igual |
| D4 | Capas, grupos, fragmentos, parcialmente enterrado, presentación gradual | `BuriedSite`, `DigController` |
| D5 | Investigación, inscripciones, reconstrucción, valor histórico; conectar limpieza a UI | `FindWorkbook` |
| D6 | Códice persistente + `SaveData v2` con migración | Guardado |
| D7 | Pistas y descubrimientos narrativos | Misiones |
| D8 | Autoridad multiplayer (`PickupArbiter`, hash de tablas, eventos) | Capa de red |

Cada módulo cierra con tests, auditoría, validación en Unity y commit propio. **D1 se implementa a continuación** porque es lógica pura sin efectos en el juego.

## 6. Complejidad *(estimación relativa)*

D1 M · D2 M (arte) · D3 L · D4 L · D5 L · D6 M · D7 L · D8 L (depende de la red).

## 7. Riesgos

| Riesgo | Mitigación |
|---|---|
| Equilibrio: demasiada basura aburre, poca vacía los hallazgos | Parámetros expuestos y simulación en lote; sin tocar probabilidades en vivo. |
| Cambiar el destino de la chatarra altera la economía | Materiales con valor bajo y topes; revisar `Economy` antes de activar. |
| Guardados viejos | `SiteSeed == 0` y save v1 siguen intactos; v2 con migración y prueba de ida y vuelta. |
| Falsas señales frustrantes | Mejor equipo y práctica las hacen legibles (error y ambigüedad bajan). |
| Arte de basura y piezas | Buscar ya hecho (Sketchfab/Poly Haven/Kenney); solo se modela lo que se muestra. |
| Coherencia histórica de contenido ficticio | Civilizaciones y culturas inventadas, sin representar mal a pueblos reales. |
| Cheats | Contenido de los sitios solo en el servidor; tablas con hash. |
