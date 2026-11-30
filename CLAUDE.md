# Reglas del proyecto Hidden Treasures (para cualquier sesión de Claude)

## Regla 1 — BUSCAR ANTES DE INVENTAR (orden del fundador, innegociable)
Todo lo que se **ve u oye** se busca ya hecho antes de programarlo: modelos 3D, texturas, íconos, marcos de interfaz, menús, sonidos, animaciones, fuentes, efectos.
- Fuentes válidas, en este orden: lo que ya está en el proyecto → Poly Haven / ambientCG / Kenney (CC0) → Sketchfab (CC0 / CC BY) → Asset Store gratuito (si la licencia lo permite) → itch.io / OpenGameArt (revisar licencia).
- **Prohibido** armar arte con formas por código (cubos, cilindros, rectángulos de uGUI con texto) cuando existe algo hecho. Solo es válido el código para **lógica**, para **conectar** assets y para **mover/colocar** modelos.
- Si de verdad no existe nada, decirlo al fundador **con las búsquedas hechas** antes de improvisar, y marcarlo como provisorio.
- Licencia: guardar autor y licencia en `CREDITS_ASSETS.md` y en los créditos del juego. No inventar paquetes.

## Regla 2 — La interfaz también es arte
Un panel de botones planos con texto **no es una interfaz aceptable** (el fundador lo rechazó: "una hoja de Excel"). Toda pantalla o menú debe usar un kit/skin real (marcos, íconos, tipografía), y **un solo estilo para todo el juego**. Menú de herramientas = **menú radial** (estilo GTA V / Minecraft) con íconos. Reloj y brújula = objetos 3D en la mano. El juego es solo en primera persona (ver GAME_VISION.md).

## Regla 3 — Mostrar antes de integrar
Para cada pieza visual nueva: renderizar en Unity real (batch, ver `tools/*.sh` y las herramientas `*Check` de `Bootstrap/Editor`), mirar la imagen **de verdad** y mostrársela al fundador. Si se ve mal, se arregla antes de subirlo. Nunca decir "se ve bien" sin haberlo visto.

## Regla 4 — Honestidad de verificación
Distinguir siempre: *implementado*, *compila*, *probado con tests de lógica*, *visto en un render*, *probado jugando* (solo lo prueba el fundador en su PC). No afirmar rendimiento (FPS) sin medirlo.

## Regla 5 — Forma de trabajar
Trabajar de corrido hasta terminar un módulo; no frenar para preguntar lo que ya está decidido. Decidir con criterio y avisar. No crear PR salvo que se pida. Rama de desarrollo `claude/focused-darwin-ps2pj7` y `stable` siempre juntas.

## Antes de dar algo por terminado, checklist
1. ¿Busqué un asset existente para cada cosa que se ve u oye?
2. ¿Lo vi renderizado en Unity real y se ve como un juego, no como una planilla?
3. ¿Guardé licencia/créditos?
4. ¿Pasan `tools/validate.sh` y la auditoría del repo? ¿Guardados anteriores siguen cargando?
