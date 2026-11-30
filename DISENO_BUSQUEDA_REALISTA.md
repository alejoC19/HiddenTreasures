# Diseño: búsqueda de tesoros realista (borrador para aprobar)

Pedido del fundador (2026-11-30): pensar como un buscador de tesoros real. **Es diseño, no está implementado.** Todo lo "propuesto" debe aprobarse y luego probarse jugando.

## 1. Estado actual (verificado leyendo el código)
- Existen: reloj del mundo (`WorldClock`), ciclo día/noche (`DayNightCycle`, niebla de día y de atardecer por bioma), `NightLight`, y en `Equipment.cs` ya hay **Linterna, Brújula, GPS, Pala, Pico, Pincel** como piezas de equipo (lógica pura, sin conectar al juego).
- **Problema 1 – siempre los mismos sitios**: `GameBootstrap` usa `worldSeed = 1337` fijo (+ desplazamiento por bioma), así que los 28 sitios enterrados salen en el mismo lugar en cada partida.
- **Problema 2 – nunca sale basura**: `PlaceSites` pone un objeto del catálogo (`LootTable.Pick`) en los 28 sitios. En la realidad la mayoría de las señales son chatarra.
- **Problema 3 – pistas visibles**: ~50 % de los sitios muestran un marcador (`ShowHint`), poco realista.
- **Problema 4 – excavar es mantener el clic**: no hay herramientas distintas, agacharse ni búsqueda a mano.
- Tienen que seguir fijos (diseño de nivel): el torque y el diario en las ruinas del bosque, y las reliquias de la misión principal (esas se reparten al azar por el mapa).

## 2. Propuesta: reloj, brújula, luz
| Elemento | Propuesta |
|---|---|
| Teclas rápidas | **1 brújula, 2 linterna, N reloj** (como pediste); 3 detector, 4 herramienta de mano. Son la misma barra de herramientas que usará el menú radial. Hoy no hay conflicto con M, J, Tab, E, C, V. |
| Reloj | Reloj digital estilo Casio en pantalla con la hora; además el juego nombra el momento: mañana, mediodía, tarde, tardecita, noche, madrugada. |
| Luz | Cada momento cambia sol, niebla y color (ya existe parte). Se agrega un **ajuste de color por mapa** (saturación y contraste); se juzga solo en PC. |
| Linterna | Predeterminada en 2. Mejoras compradas: más alcance, más batería. |
| Luz de excavación | Foco/lámpara portátil que se **deja en el suelo** junto al pozo para cavar profundo de noche. |

## 3. Propuesta: búsqueda real
1. **Mayoría basura**: cada señal es `chatarra` (tapas, clavos, latas, alambre) con ~70 %, `útil común` ~20 %, `valioso` ~8 %, `raro` ~2 %. Hoy ningún sitio es basura. Los porcentajes son un punto de partida, hay que ajustarlos jugando.
2. **Sitios distintos cada partida**: semilla nueva por partida guardada en el guardado (los hallazgos fijos de la historia siguen fijos). Mismo mapa, distintos hallazgos y lugares; el botín depende del bioma.
3. **Excavar con esfuerzo**: señal del detector → agacharse → localizar con el detector → **pala** (rápida) o **cavar a mano / minipala** (lento, precisa) → revisar el hoyo. Cavar profundo cansa y gasta energía. Una pala mala daña el hallazgo (ya existe `CleaningSession`/estado del objeto).
4. **Herramientas con función**: pala (rápida, riesgo de dañar), minipala (precisa), pico (suelo duro/roca), pincel (limpiar), detector con sensibilidad y discriminación (filtrar basura pero perder algún valioso), localizador de mano (pinpointer) para ubicar dentro del hoyo.
5. **Buscar donde conviene**: zonas con más probabilidad (ruinas viejas, antiguos caminos, campamentos) con pistas en documentos del diario, sin marcadores visibles.
6. **Máquinas** (más adelante): cavan más rápido, caro, se desbloquean por nivel. Mantener simple.
7. **Progresión**: nivel de buscador → herramientas, zonas y mejoras del vehículo. Mecánicas fáciles de entender.

## 4. Fuentes consultadas (guías de aficionados, no datos oficiales)
Principiantes: la mayor parte de lo que se desentierra es chatarra; se recomienda un localizador de mano, bajar la discriminación al empezar y excavar pozos pequeños. Reglas: el detectorismo en terrenos privados exige permiso del dueño, y en sitios históricos muchas autoridades lo restringen (objetos de más de 50 años). Esto respalda los **permisos por zona** que el juego ya tiene.
- https://seriousdetecting.com/pages/metal-detecting-tips
- https://www.kellycodetectors.com/blog/2025-ultimate-beginners-guide-to-metal-detecting-faq-guide/
- https://www.dhr.virginia.gov/metal-detecting-and-permits/
- https://www.fs.usda.gov/visit/know-before-you-go/metal-detecting

## 5. Orden sugerido y riesgos
- Primero lo que **no necesita PC para construirse**: tabla de botín con basura, semilla por partida con guardado compatible, reglas de herramientas (lógica pura + tests).
- Después lo que **sí necesita juego**: agacharse, animaciones, linterna/luces, reloj en pantalla, color por mapa.
- Riesgo: cambiar la semilla invalida la posición de sitios en guardados viejos. Solución: guardados anteriores conservan su semilla fija (1337).
- Riesgo de ritmo: demasiada basura aburre. Hay que probarlo y ajustar los porcentajes.

## 6. Estado de implementación (actualizado)
**Conectado (compila y pasa 164 tests de lógica; NO probado jugando):**
- `WorldBuilder.PlaceSites`: con `SiteSeed != 0` reparte 60 sitios distintos en cada partida; cerca de 70 % es chatarra (`SiteLoot`/`JunkItems`); las pistas visibles bajan a ~25 % y no delatan el valor; las reliquias de la misión también cambian de lugar. Con `SiteSeed == 0` queda exactamente la disposición anterior.
- `SaveData.SiteSeed` (campo nuevo): un guardado anterior no lo trae (0) y conserva su disposición fija de 28 sitios, sin chatarra.
- Partida nueva: si el mundo ya se jugó o es de un guardado viejo, se regenera con semilla nueva. "Continuar" regenera el mundo con la semilla del guardado si no coincide.
- Chatarra al excavar: se descarta con un aviso ("Solo chatarra: ..."), sin ocupar mochila, sin tarjeta, sin animación de limpieza, sin tocar colección ni misión. El diario ignora la chatarra.
**Sin implementar:** agacharse, minipala/mano, herramientas distintas, reloj/brújula/linterna en pantalla, luz de excavación, color por mapa.
**Para probar en Unity:** nueva partida dos veces y comparar dónde están los sitios; excavar varias señales y comprobar que la mayoría da aviso de chatarra; guardar, salir y continuar (mismos sitios); cargar un guardado anterior (mismos 28 sitios, sin chatarra).

## 7. Herramientas (lógica pura, sin conectar al juego; 181 tests pasan)
Se **reutiliza** `Equipment`/`Loadout`/`EquipmentEffects` en vez de crear un sistema paralelo.
- **Equipo nuevo** en `DefaultEquipment`: Minipala (10), Localizador de mano (70), Linterna potente (95, alcance 34 m vs 24 m), Lámpara de excavación (120). Las linternas son exclusivas: la mejor reemplaza a la básica.
- `DigTechnique`: elige herramienta según suelo, profundidad, rareza y luz. Manos solo en suelo blando hasta 0,25 m; minipala hasta 0,55 m (no en roca); pala y pico sin límite (reusan `EquipmentEffects.DigMultiplier`). La pala es la más rápida pero tiene riesgo de dañar piezas someras (30 % base, 45 % si hay menos de 0,4 m de tierra); la minipala y las manos son lentas y precisas (5 % y 2 %). Pieza rara +30 % de riesgo; localizador de mano −50 %; de noche sin lámpara baja la velocidad y sube el riesgo (la linterna potente lo atenúa; la lámpara de excavación lo anula). Manos y minipala exigen agacharse.
- `ToolBelt`: ranuras 1 brújula, 2 linterna, 3 detector, 4 pala, 5 minipala, 6 pico, 7 cepillo, 8 localizador, 9 cámara. Herramienta bloqueada si no se posee; desgaste de pala, pico y minipala según suelo; se rompen y se reparan en el campamento (costo proporcional al daño); batería de linterna de 10 min por nivel de calidad. Ciclar con la rueda salta lo bloqueado.
- **Pendiente de conexión** (necesita juego): `DigController` y `DetectorVisual` consultando el `ToolBelt`; teclas 1–9 en `GameInput`; menú radial; tipo de suelo por bioma; agacharse.
- **Arte**: ninguno de los tres modelos nuevos (minipala, localizador, lámpara) existe aún. Se buscan modelos reales con licencia CC0/CC-BY (ya hay `wooden_lantern_01` en el proyecto como referencia de lámpara); no se generan formas por código.

## 8. Camioneta vieja (conectada detrás de un interruptor)
- Por defecto **sigue la Silverado**. La camioneta vieja (`pickup_old`, Sketchfab CC BY) se activa con **F10** (panel de depuración, F1; guarda y recarga el mundo), con `-htvehicle old` en la línea de comandos o con PlayerPrefs `ht_vehicle = old_pickup`.
- `PlaceholderVehicle.BuildFromOldPickup`: carrocería y 4 ruedas como mallas separadas (las ruedas cuelgan de los pivotes que mueve la física, igual que antes); cubierta redonda real `old_tyre` (Poly Haven CC0). Si falta cualquier archivo, cae a la Silverado con un aviso en el log.
- `tools/art/prep_vehicle.mjs` orienta el frente a +Z (por el vidrio de la cabina), escala al largo real (4,7 m) y apoya las llantas en y=0.
- **Verificado**: Unity real en batch (sin GPU) con `VehicleCheck`: se arma con el mismo código del juego, 4 pivotes, ruedas en su sitio, frente hacia +Z, 4,70 × 1,90 × 1,89 m. **No verificado**: manejo, suspensión, colisiones y cámara con este modelo (hay que conducirlo).

## 9. Taller del vehículo y terreno según el clima (conectados al juego)
**Taller (estilo SnowRunner, sin lugar físico):** Pausa (Esc) → **Taller del vehículo**. Mejoras compradas con el mismo dinero: Motor reparado (+12 % fuerza y +5 % velocidad por nivel, 3 niveles), Neumáticos de barro (3 niveles), Batería y faros (2 niveles), Tanque auxiliar y Baúl ampliado (ya existían: pasan del mostrador al taller). Muestra el dinero y lo que cambia cada mejora. Archivos: `Economy/Garage.cs` (`GarageService`), `UI/MenuView.cs` (`Mode.Garage`).

**Terreno + clima (estilo SnowRunner):**
- `Core/Traction.cs`: `TractionModel` (agarre y resistencia por terreno, humedad y neumáticos) y `GroundWetness` (el suelo se empapa tras ~90 s de lluvia y se seca en ~6 min de sol, ~15 min nublado; la niebla humedece muy poco).
- Camino seco = referencia. Tierra mojada pierde ~40 % de agarre y duplica la resistencia; pasto −30 %; arena suelta 72 % pero mojada se compacta; nieve 58 %; barro del pantano 55 %. Los neumáticos mejorados recuperan hasta ~54 % de lo perdido (no mejoran el camino seco).
- Mismo suelo, otro mundo: el pasto es arena en el desierto, nieve en el pinar y barro en el pantano.
- `VehicleController` lee el terreno bajo cada rueda: agarre lateral, tracción máxima, resistencia y tope de velocidad. El HUD muestra junto a la velocidad el terreno y el agarre (p. ej. "Barro · agarre 52 % (!)"). La humedad se guarda en el guardado (campo opcional `GroundWetness`).
- **Verificado**: 206 tests de lógica; compila con el compilador de Unity; comprobaciones de guardado anterior y de arte OK. **No verificado**: cómo se *siente* el manejo (hay que conducir con lluvia y probar cada terreno y los valores), ni el aspecto del menú del taller. Los números son un punto de partida.
- **Pendiente**: quedarse atascado/winch, huellas y ruedas que se hunden, y cambio visual del terreno mojado (shader/oscurecer el suelo con la humedad).

## 10. Reloj de pulsera y brújula (conectados al juego)
- **N** muestra/oculta un reloj digital estilo Casio (hora 24 h con los dos puntos parpadeando, momento del día y número de día); **1** muestra/oculta la brújula (cinta de rumbos que se mueve con la mirada, 8 vientos y lectura "NE 047°"). Mando: cruceta derecha = reloj, izquierda = brújula. El norte es +Z, igual que el mapa.
- Momentos del día: madrugada (0–5), amanecer (5–7), mañana (7–11:30), mediodía (11:30–14), tarde (14–18), tardecita (18–20:30), noche (20:30–24). Cambian el aspecto del mundo con el ciclo día/noche que ya existía (luz y niebla).
- Archivos: `Core/WatchCompass.cs` (`DayPhases`, `Bearing`, lógica pura con tests), `UI/WatchCompassView.cs`, `Core/GameInput.cs` (acciones `Watch` y `Compass`).
- **Verificado**: 233 tests de lógica; compila con Unity; fotografiado con `HudCheck` (Unity real, mismo código del juego) en tardecita/NE, mañana/N y noche/SO. **No verificado**: tamaño y posición con tu resolución, lectura sobre el juego real y las teclas dentro del juego.
- **Pendiente**: ligar la brújula y el reloj a la mochila (hoy son gratis para todos) cuando se conecte el equipo; los modelos 3D `seadogs_compass` y `digital_wrist_watch` ya están importados para mostrarlos en mano (animación de mirar la muñeca).

## 11. Barra de herramientas y linterna (conectadas al juego)
- **Teclas**: 1 brújula, **2 linterna (enciende/apaga)**, 3 detector, 4 pala, 5 minipala, 6 pico, 7 cepillo, 8 localizador, 9 cámara; rueda del mouse recorre las herramientas de mano; pulsar la tecla de la herramienta que ya tenés la guarda. Una herramienta que no tenés avisa que se compra en el mostrador; una rota, que hay que repararla.
- **Equipo inicial**: detector, pala, ropa ligera, linterna y brújula. Un guardado anterior recibe la linterna y la brújula al cargarse. El resto se compra en el **mostrador → pestaña Equipo** (minipala $10, pico $60, cepillo $15, localizador $70, linterna potente $95, lámpara de excavación $120, cámara $110) y ahí mismo se **reparan** las herramientas gastadas.
- **Linterna**: foco pegado a la cámara (24 m la básica, 34 m la potente); batería de 10 min (20 min la potente) que se gasta solo encendida, parpadea al final, avisa ("poca batería", "sin batería") y se recarga sola en el campamento.
- **Excavar**: `DigController.Planner` usa `DigTechnique` con lo que tenés en la mano. Si llevás la pala/minipala/pico elegida, usa esa; si no, la más rápida que sirva. Se excava con velocidad y gasto de energía según herramienta, suelo (`SoilMap`: roca cerca de las ruinas, tierra helada en el pinar, caminos compactos), profundidad y luz; con minipala o manos hay que agacharse (C); la pala puede golpear piezas poco profundas y bajar su estado; cada excavación desgasta la herramienta. De noche sin linterna encendida se excava peor.
- **HUD**: barra inferior con la herramienta en mano, bloqueadas, rotas, desgaste y batería.
- **Guardado**: bloque opcional `Tools` (desgaste y batería); equipo en el bloque `Loadout` que ya existía.
- **Verificado**: 243 tests de lógica; compila con el compilador de Unity (0 errores); guardado anterior y arte OK; la barra se fotografió en Unity real. **No verificado**: cómo se siente jugar con todo esto, la luz de la linterna en el mundo, el aspecto de la pestaña Equipo, el balance de precios/desgaste/riesgo.
- **Pendiente**: ver la herramienta en la mano (hay modelos de pala, minipala, pico y linternas importados), animaciones de excavar a mano, lámpara de excavación colocable, localizador de mano con sonido.

## 12. Herramientas en la mano
- **Modelos reales** (Poly Haven CC0): pala `rusted_spade_01`, pico `picke_dirty_01`, minipala `trowel_01`. `Core/HandToolSpecs.cs` define cómo se gira cada modelo y qué punto queda en la mano (la hoja/cabeza apunta hacia donde apunta el brazo).
- **Primera persona**: `Detection/ToolVisual.cs` cuelga la herramienta elegida de la cámara (abajo a la derecha) y la hace subir y bajar al ritmo de los golpes al excavar; muestra la herramienta con la que realmente se excava (la elegida, o la que el juego escoge sola).
- **Tercera persona**: `PlaceholderCharacter` lleva los tres modelos en la mano (se reemplazó la pala hecha con formas por código); el animador la muestra en el brazo extendido mientras no se excava y con el balanceo de excavar. `HeldTool` y `SetDigTool` lo mueven.
- **El detector** solo se ve cuando está en la mano (tecla 3); con otra herramienta o con las manos libres desaparece.
- **Hallazgo importante**: el hueso de la mano del personaje viene con escala 0,01; todo lo que cuelga de él (la pala de antes y el detector en tercera persona) quedaba al 1 % de su tamaño. `PlaceholderCharacter` y `DetectorVisual` ahora compensan la escala. Confirmado en Unity real: escala de la mano 0,0100 → soporte de herramientas 1,0000.
- **Verificado**: compila con el compilador de Unity; la primera persona se fotografió en Unity real (`ToolCheck`: pala, pico y minipala, quietas y en dos momentos del golpe); en tercera persona la pala aparece a tamaño real (1,1 m), con la hoja hacia abajo, en la posición de la mano, parada y en la pose de excavar. **No verificado**: la mano del personaje con el cuerpo dibujado (la vista previa sin GPU no dibuja el cuerpo del personaje, tampoco antes de estos cambios), cómo se siente el movimiento, ni el tamaño en tu pantalla.
- **Sin modelo todavía**: linterna en la mano (la luz sí funciona), cepillo, localizador de mano y cámara.

## 13. Distribución de teclas elegida por el jugador, localizador y lámpara
- **Ya no hay nombres fijos por tecla.** Las teclas **1 a 9** hacen lo que el jugador puso en esa ranura (`ToolBelt.Assign`, con intercambio y guardado en `Tools.Layout`). Distribución inicial: brújula, linterna, detector, pala, minipala, pico, cepillo, localizador y cámara.
- **Pendiente (decisión del fundador)**: la pantalla para elegir qué va en cada ranura. Una primera versión con botones en grilla se **descartó por fea y poco intuitiva** y no se incluyó. Se reemplaza por un **menú radial** (mantener una tecla, elegir con el mouse, con íconos) usando un kit gratuito existente en lugar de código propio. Hasta entonces la distribución queda en la inicial. La tecla T (`GameInput.ToolsPressed`) está reservada para eso.
- **Qué hace cada una al pulsar su tecla**: las de mano (detector, pala, minipala, pico, cepillo, localizador, cámara) quedan en la mano (pulsar otra vez las guarda; la rueda del mouse recorre solo estas); la **linterna** se enciende y apaga; la **brújula** abre y cierra la cinta; la **lámpara** se coloca o se guarda. La tecla **N** (reloj) no cambia.
- **Localizador de mano** ($70): suena más rápido y más agudo cuanto más cerca está la pieza (alcance 3 m, de 1 a 10 pitidos por segundo); sostenido 1,2 s a menos de 0,6 m la **ubica** y esa excavación corre la mitad de riesgo de dañar la pieza.
- **Lámpara de excavación** ($120): se deja en el suelo (modelo real `portable_searchlight`) y alumbra las excavaciones a 12 m; junto a ella, la misma tecla la guarda; lejos, la mueve. No se guarda con la partida.
- Archivos: `Core/ToolBelt.cs`, `Core/FieldTools.cs`, `Bootstrap/ToolBeltController.cs`, `Bootstrap/FieldToolsController.cs`, `UI/HotbarView.cs`.
- **Verificado**: tests de lógica (distribución, intercambios, guardado, localizador, lámpara). **No verificado**: sonido y sensación del localizador, la lámpara en el mundo, y la verificación final con Unity real de este cambio.

## 14. Reloj y brújula como objetos 3D (reemplazan a los paneles planos)
- **N** levanta un **reloj digital real** (`digital_wrist_watch`, Poly Haven CC0) frente a la cámara, abajo a la izquierda; su pantalla muestra la hora del juego (los dos puntos parpadean) y el momento del día (AMANECER, MAÑANA, MEDIODÍA, TARDE, TARDECITA, NOCHE, MADRUGADA). La correa venía extendida: se curvó alrededor de una muñeca de 7 cm con `tools/art/prep.mjs` (`PREP_BEND_R`).
- La ranura con la **brújula** levanta una **brújula de tapa abierta real** (`seadogs_compass`, CC0): su **aguja gira y apunta al norte del mundo**. El modelo se separó en base, tapa y aguja (`PREP_KEEP_FRAME`) para poder mover la aguja.
- `Detection/InstrumentVisual.cs` los coloca y los anima (subida suave desde abajo); `WatchCompassView` ya no dibuja paneles planos, solo guarda el estado y las teclas.
- **Verificado** (Unity real, mismo código del juego, `InstrumentCheck`): el reloj se ve y marca 17:42 TARDE, 09:11 MAÑANA, 22:23 NOCHE y 12:00 MEDIODÍA; la brújula se ve con su cuadrante y su aguja, vertical con rumbo 0° y girada con otros rumbos. **No verificado**: la posición y el tamaño en tu pantalla, la lectura mientras caminás, ni que la aguja apunte al lado correcto con el norte del mapa en el juego.
- **Pendiente**: la barra de herramientas, el taller, el mostrador y el menú de herramientas siguen con interfaz plana: se reemplazan por un kit real (menú radial con íconos) bajo la regla de `CLAUDE.md`.

## 15. Interfaz con kit real, menú radial, cámara de cabina
- **Interfaz**: todos los botones, paneles y barras usan el kit de Kenney (CC0) y la tipografía Kenney Future Narrow; las teclas, las imágenes de Kenney Input Prompts; los iconos, game-icons.net (CC BY 3.0, ver `CREDITS_ASSETS.md`). Un solo estilo (`UiSkin`/`UiFactory`).
- **Barra de herramientas** (abajo, teclas 1–9): medallones con icono; amarillo = en mano, verde = encendida/puesta, rojo = rota, apagado = vacía o sin tener; barras de desgaste y batería. Siempre visible.
- **Menú radial** (mantener **Q**): rueda con las 9 ranuras; se apunta con el mouse y al soltar se usa; **clic derecho** sobre una ranura abre una segunda rueda con todo lo que tenés para elegir qué va en ESA tecla (o dejarla vacía). Esc cancela. Mientras está abierto el juego se pausa.
- **Cámara**: a pie, solo primera persona. En el vehículo, **V** cambia entre **cabina** (ojos del conductor, calculados de los cristales de la camioneta; la vista gira con el vehículo) y **exterior** (seguimiento); se recuerda la elección.
- **Vidrio** de las camionetas: ahora transparente de verdad (antes salía como una chapa opaca por usar el recorte de follaje).
- **Verificado** (Unity real): barra, rueda, rueda de cambio y menú de pausa; vista del conductor mirando adelante y a los lados con el parabrisas transparente. **No verificado**: manejo del mouse en la rueda (probado solo con la lógica), el cambio de cámara jugando, y que el puesto del conductor quede cómodo en tu pantalla.

## 16. Mochila en cuadrícula, nivel del jugador y mochilas con nivel y dinero
- **Mochila (Tab)** al estilo Minecraft: cuadrícula de ranuras con el icono de cada objeto (game-icons.net, CC BY 3.0) sobre un fondo del color de su rareza (kit de Kenney, CC0). Un **clic levanta** un objeto, otro clic lo **suelta** en otra ranura (o **intercambia** con el que haya); **clic derecho** lo pasa al otro contenedor (mochila ↔ baúl del vehículo, si estás cerca); **soltarlo fuera del panel lo tira al suelo**. Pasar el mouse sobre un objeto muestra su detalle. **Tab, E o Esc** la cierran.
- **Límites**: peso máximo **y** cantidad de ranuras (`InventoryModel.MaxSlots`, `MoveToIndex`, `Swap`). El baúl del vehículo tiene 36 ranuras.
- **Mochilas** (`Core/Backpacks.cs`, `Economy/BackpackService.cs`), se compran en orden en el mostrador, pestaña **Mochilas**: vieja 8 kg/12 ranuras (gratis) → de campo 14 kg/18 ($150, nivel 2) → de explorador 22 kg/24 ($420, nivel 4) → de expedición 32 kg/32 ($1000, nivel 7) → técnica 45 kg/40 ($2200, nivel 10). La mejora vieja "mochila reforzada" ya no se vende; lo ya comprado en guardados viejos sigue sumando kilos.
- **Nivel del jugador** (`Core/PlayerProgress.cs`, 20 niveles): la experiencia viene de los **hallazgos** (6 / 14 / 35 / 80 / 160 según rareza, ×1,5 la primera vez que se encuentra una pieza, +120 por reliquia), de las **ventas** (1 punto por cada $10) y de cumplir la misión (+150). Subir de nivel avisa qué se desbloquea. Un guardado anterior sin experiencia la estima de lo ya coleccionado. El nivel y su barra se ven en el HUD (arriba a la izquierda).
- Guardado: campos opcionales `Xp` y `BackpackTier`.
- **Verificado**: 282 tests de lógica; compila con el compilador de Unity; guardado anterior y arte OK; renders en Unity real de la mochila (con un objeto en la mano) y de la pestaña Mochilas. **No verificado**: manejo real del mouse (levantar/soltar/tirar) y el equilibrio de precios, niveles y XP.
