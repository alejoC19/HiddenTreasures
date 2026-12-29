# Créditos de assets de terceros

Todas las texturas de esta lista son **CC0 (dominio público)**, de [Poly Haven](https://polyhaven.com). No exigen atribución; se acredita igualmente. Descarga reproducible: `tools/fetch_cc0_assets.py`.

| Uso en el juego | ID en Poly Haven | Autores |
|---|---|---|
| `forest_floor` | [forest_ground_04](https://polyhaven.com/a/forest_ground_04) | Rob Tuytel, Rico Cilliers |
| `grass` | [leafy_grass](https://polyhaven.com/a/leafy_grass) | Charlotte Baglioni |
| `road` | [stony_dirt_path](https://polyhaven.com/a/stony_dirt_path) | eye-candy.xyz |
| `red_earth` | [red_laterite_soil_stones](https://polyhaven.com/a/red_laterite_soil_stones) | Amal Kumar |
| `rock` | [mossy_rock](https://polyhaven.com/a/mossy_rock) | Rob Tuytel |
| `bark_pine` | [pine_bark](https://polyhaven.com/a/pine_bark) | Dimitrios Savva |
| `bark_broadleaf` | [bark_brown_02](https://polyhaven.com/a/bark_brown_02) | Rob Tuytel |
| `ruin_stone` | [mossy_stone_wall](https://polyhaven.com/a/mossy_stone_wall) | Amal Kumar |
| `ruin_blocks` | [medieval_blocks_02](https://polyhaven.com/a/medieval_blocks_02) | Rob Tuytel |
| `wood_planks` | [weathered_planks](https://polyhaven.com/a/weathered_planks) | Dario Barresi, Dimitrios Savva |

## Modelos (Poly Haven, CC0)

Descarga reproducible: `tools/fetch_cc0_props.py`.

| ID | Autores | Polígonos |
|---|---|---|
| [stone_fire_pit](https://polyhaven.com/a/stone_fire_pit) | Sebastian Platen | 3887 |
| [wooden_crate_01](https://polyhaven.com/a/wooden_crate_01) | James Ray Cock | 6576 |
| [wooden_crate_02](https://polyhaven.com/a/wooden_crate_02) | James Ray Cock, Jurita Burger | 5176 |
| [barrel_03](https://polyhaven.com/a/barrel_03) | Serhii Khromov | 1473 |
| [wooden_bucket_01](https://polyhaven.com/a/wooden_bucket_01) | James Ray Cock | 5116 |
| [vintage_oil_lamp](https://polyhaven.com/a/vintage_oil_lamp) | Monsta3D | 7208 |
| [wooden_lantern_01](https://polyhaven.com/a/wooden_lantern_01) | James Ray Cock | 8321 |
| [wooden_ladder_02](https://polyhaven.com/a/wooden_ladder_02) | JN_3DPRINTINGNERD | 6126 |
| [antique_ceramic_vase_01](https://polyhaven.com/a/antique_ceramic_vase_01) | James Ray Cock | 9408 |
| [ceramic_vase_02](https://polyhaven.com/a/ceramic_vase_02) | James Ray Cock | 2756 |
| [brass_vase_03](https://polyhaven.com/a/brass_vase_03) | Rico Cilliers | 2616 |

## Vehículo y personaje (modelos 3D reales)

Ambos se cargan por código desde `Resources/Art/Models/`; si faltan, el juego usa el respaldo procedural (camioneta y explorador de primitivas con materiales PBR pintados por código).

| Archivo | Origen | Licencia | Notas |
|---|---|---|---|
| `WillysJeep.fbx` + `willys_jeep_{diff,nor,ao_arm}.png` | [Willy's Jeep Asset](https://opengameart.org/content/willys-jeep-asset) (OpenGameArt) | **CC-BY-SA 3.0 / GPL 3.0** | Jeep clásico, 20k triángulos, texturas PBR 2K. Las 4 ruedas se separan de la malla al cargar (`MeshSplitter`). **Atención:** la licencia es *share-alike*; si se publica el juego hay que revisarla (o reemplazar el modelo, ver abajo). |
| `Soldier.glb` | Personaje "Soldier" de Mixamo, distribuido en los ejemplos de [three.js](https://github.com/mrdoob/three.js/tree/dev/examples/models/gltf) (MIT para el repo) | Términos de uso de Mixamo (uso libre en proyectos; no redistribuir el archivo suelto) | Rig + clips Idle / Walk / Run. Importado con el paquete oficial glTFast (`com.unity.cloud.gltfast` 6.9.1). |

Reemplazar un modelo: dejar el nuevo archivo con el mismo nombre en `Resources/Art/Models/` (o cambiar `PlaceholderVehicle.ModelPath` / `PlaceholderCharacter.ModelPath`). Alternativas libres ya localizadas: [UAZ pickup](https://opengameart.org/content/uaz-truck) (CC-BY 4.0, sin texturas, ruedas fusionadas) y [GAZ-67](https://opengameart.org/content/lowpoly-soviet-jeep) (CC0, low-poly).

Todo lo demás del fuego, la camioneta de respaldo, el detector y el explorador de respaldo se genera por código (sin archivos externos).

## Camioneta principal (pickup moderna)

| Archivo | Origen | Licencia | Atribución obligatoria |
|---|---|---|---|
| `Resources/Art/Models/Silverado.glb` | "2019 Chevrolet Silverado Trail Boss Z71" de **Ddiaz Design** — https://sketchfab.com/3d-models/2019-chevrolet-silverado-trail-boss-z71-652324cc8a974d3a9869ce2b0f3beaaa | **CC-BY-4.0** (uso comercial permitido) | *This work is based on "2019 Chevrolet Silverado Trail Boss Z71" (https://sketchfab.com/3d-models/2019-chevrolet-silverado-trail-boss-z71-652324cc8a974d3a9869ce2b0f3beaaa) by Ddiaz Design (https://sketchfab.com/ddiaz-design) licensed under CC-BY-4.0 (http://creativecommons.org/licenses/by/4.0/)* |

Modificaciones (CC-BY exige indicarlas): reducido de 478 874 a ~234 000 triángulos (meshoptimizer), partes fusionadas por material (192 → 51 mallas), llantas y rines conservados por separado para girar, materiales convertidos a URP/Lit con valores de metal/brillo ajustados, y orientación/escala/anclajes de ruedas calculados al cargar. El texto de licencia original está en `Resources/Art/Models/Silverado_LICENSE.txt`. **Pendiente:** mostrar esta atribución dentro del juego (pantalla de créditos) antes de publicarlo.
El Willys Jeep sigue en el proyecto solo como respaldo si falta la Silverado.

## Modelos de Sketchfab (CC BY 4.0: atribución obligatoria)

Modificados para el juego: decimados, divididos en LOD, escalados a medidas reales y con texturas reorganizadas (`tools/art/`).

| Uso | Título | Autor | Licencia |
|---|---|---|---|
| pine_wenedi | [Pine Tree [Game-ready]](https://sketchfab.com/3d-models/pine-tree-game-ready-dc3fbd9205cf4027a4455d1f415e0478) | Wenedi (^-^)/ | CC BY 4.0 |
| beech | [Beech tree](https://sketchfab.com/3d-models/beech-tree-0983d8933531491f9be71c669e8a907b) | evolveduk | CC BY 4.0 |
| deadtree | [Dead Tree](https://sketchfab.com/3d-models/dead-tree-33ccce6111604656a4b5709483670ec3) | MaX3Dd | CC BY 4.0 |
| deadpine | [Mid Poly Dead Pine Tree](https://sketchfab.com/3d-models/mid-poly-dead-pine-tree-84b73e8b6efb4ca7b47409c89689927a) | sujirour | CC BY 4.0 |
| ruin_arch / ruin_pillar_a / ruin_pillar_b (derivados) | [Stone Arch Pillars - Ruins](https://sketchfab.com/3d-models/stone-arch-pillars-ruins-a1a8e633c9aa40c08b4d2a0631ac61d2) | Unreal Designer | CC BY 4.0 |
| temple | [Old Ruined Temple](https://sketchfab.com/3d-models/old-ruined-temple-bb2b2cc8db1f4fb49917b0eb8cb83977) | Muhammet Gündel | CC BY 4.0 |
| modarch | [Modular Ancient Stone Archway - PBR Game Ready](https://sketchfab.com/3d-models/modular-ancient-stone-archway-pbr-game-ready-052a392328b0451db4eaa257aeea969c) | Hardframe | CC BY 4.0 |
| bigrock | [Big Rock 1B](https://sketchfab.com/3d-models/big-rock-1b-44c96d506d55496598b6b92dec8b1049) | Andrei.D | CC BY 4.0 |
| rockcliff | [Rockcliff](https://sketchfab.com/3d-models/rockcliff-3e3b2d1cfda0493da4e1ec150f046c41) | DJMaesen | CC BY 4.0 |
| cliff | [Cliff](https://sketchfab.com/3d-models/cliff-082da1166a814c6e9c9e6c1b38159e4e) | DJMaesen | CC BY 4.0 |
| desertcliff | [Desert Cliff 6](https://sketchfab.com/3d-models/desert-cliff-6-ed2e9c7e976e4768868481e4a5c63f6f) | WireframeArt | CC BY 4.0 |
| fallentrunk | [Pine Tree Fallen Trunk Scan 02](https://sketchfab.com/3d-models/pine-tree-fallen-trunk-scan-02-f5ad948275cd4d13ba3ce2040b72ed47) | Pers Scans | CC BY 4.0 |
| logpile | [Log Pile (Game Ready / 2K PBR)](https://sketchfab.com/3d-models/log-pile-game-ready-2k-pbr-3f4205a30a7d4adda50c775fb8cce06c) | Meerschaum Digital | CC BY 4.0 |
| sandarch | [Ancient Ruined Sandstone Archway & Gate](https://sketchfab.com/3d-models/ancient-ruined-sandstone-archway-gate-76fe696447c54e9ca4fa97c591e75ccc) | mana5677 | CC BY 4.0 |
| abbey | [Abbey Wall Ruins](https://sketchfab.com/3d-models/abbey-wall-ruins-37936ba6a1674f15be60075315469a43) | tonyflanagan | CC BY 4.0 |

## Modelos y materiales CC0 añadidos (arte del mundo)

Poly Haven (modelos, ya en metros): rock_07, rock_09, stone_01, rock_moss_set_01, rock_moss_set_02, tree_stump_01, tree_stump_02, dead_tree_trunk, shrub_03, shrub_04, fern_02, nettle_plant, weed_plant_02, dry_branches_medium_01. Descarga: `tools/fetch_polyhaven_models.py`.

ambientCG (texturas 2K, CC0, aún sin integrar): Moss002, Ground068, Ground037, Ground071, Gravel041, Gravel043, Rock064, Ground011, ScatteredLeaves009, Bark014. Descarga: `tools/fetch_ambientcg.py`.

### Añadidos: cactus y detector (Sketchfab, CC BY 4.0)

| Uso | Título | Autor |
|---|---|---|
| saguaro1..4 | [Realistic HD Saguaro cactus (27/30)](https://sketchfab.com/3d-models/realistic-hd-saguaro-cactus-2730-124202937a8c45e091f3af365446a087) | PlantCatalog |
| saguaro1..4 | [Realistic HD Saguaro cactus (7/30)](https://sketchfab.com/3d-models/realistic-hd-saguaro-cactus-730-24416333c66b4c34ab042cd93ac44a32) | PlantCatalog |
| saguaro1..4 | [Realistic HD Saguaro cactus (26/30)](https://sketchfab.com/3d-models/realistic-hd-saguaro-cactus-2630-f59d9c31832246819f718088ca654664) | PlantCatalog |
| saguaro1..4 | [Realistic HD Saguaro cactus (17/30)](https://sketchfab.com/3d-models/realistic-hd-saguaro-cactus-1730-c9310cae729f471e82c355a15efebed9) | PlantCatalog |
| detector | [Metal Detector](https://sketchfab.com/3d-models/metal-detector-2527ebf908e94ee88d00aad6fa062377) | Tr0n |

Variante nevada del pino (`pine_snow`): derivada de Pine Tree [Game-ready] (Wenedi), con color mezclado hacia blanco (`tools/art/make_snow_variant.py`).

### Campamento (Sketchfab, CC BY 4.0)

| Uso | Título | Autor |
|---|---|---|
| surtidor | [Vintage Gas Pump](https://sketchfab.com/3d-models/vintage-gas-pump-0096f206ce1a4381bea58f9f94fc6b1c) | Rescue3D Assets |
| carpa | [Military Tent](https://sketchfab.com/3d-models/military-tent-d0d6d9a9f5ab4939932dd27bbaa5ca7d) | Khata |
| mostrador | [Medieval Market Stall](https://sketchfab.com/3d-models/medieval-market-stall-b5d87398b87a4e7ab8959da2c6a47056) | AspectStudios |
| bidones | [Game Ready Jerry Cans](https://sketchfab.com/3d-models/game-ready-jerry-cans-01fea903b3464194a4d0eec7d9a1a5d1) | Liam3D |

### Herramientas y objetos de mano (Poly Haven, CC0 — sin obligación de atribuir)
`rusted_spade_01` (pala), `trowel_01` (minipala), `picke_dirty_01` (pico), `seadogs_compass` (brújula), `digital_wrist_watch` (reloj digital), `vintage_flashlight`, `small_plastic_torch` (linternas), `portable_searchlight` (lámpara de excavación), `Camera_01`, `magnifying_glass_01`, `vintage_radio_transceiver`, `machete`, `binoculars`, `Lantern_01`. Fuente: https://polyhaven.com/models

### Camionetas del taller (Sketchfab, CC BY 4.0)

| Uso | Título | Autor |
|---|---|---|
| `pickup_old` (vehículo inicial, desgastada) | [An old pickup truck](https://sketchfab.com/3d-models/an-old-pickup-truck-d52c6ed3b0ee4d9eb562f875b3c448a4) | creosine |
| `pickup_c10` (etapa intermedia, restaurada) | [Low Poly Car - Chevrolet C10 Pickup 1963](https://sketchfab.com/3d-models/low-poly-car-chevrolet-c10-pickup-1963-679354c151984747bb74310ec5af8995) | ROH3D |

Procesados con `tools/art/prep.mjs` (LODs, texturas aparte). `pickup_old` se separó en carrocería y rueda con `tools/art/prep_vehicle.mjs` (`pickup_old_body`, `pickup_old_wheel`, medidas en `Resources/Art/Vehicles/pickup_old_vehicle.json`). Las cubiertas usan `old_tyre` de Poly Haven (CC0). `pickup_c10` está importada pero no se usa todavía.

### Interfaz (menú radial, barra de herramientas, botones, barras, tipografía)
| Uso | Fuente | Licencia |
|---|---|---|
| Medallones, botones, barras (`Resources/UI/Kit`) y tipografía Kenney Future Narrow (`Resources/UI/Fonts`) | [Kenney UI Pack](https://kenney.nl/assets/ui-pack) — Kenney | CC0 |
| Imágenes de teclas (`Resources/UI/Keys`) | [Kenney Input Prompts](https://kenney.nl/assets/input-prompts) — Kenney | CC0 |
| Iconos de herramientas (`Resources/UI/Icons`) | [game-icons.net](https://game-icons.net): *compass*, *spade*, *mining*… de **Lorc**; *metal-detector*, *flashlight*, *trowel*, *war-pick*, *paint-brush*, *photo-camera*, *lantern*… de **Delapouite** (radar-sweep: Lorc) | **CC BY 3.0** (atribución obligatoria: https://creativecommons.org/licenses/by/3.0/) |
Iconos de objetos de la mochila (game-icons.net, CC BY 3.0): *arrowhead*, *ammonite*, *key*, *battle-axe*, *book-cover*, *trilobite*, *gem-pendant*, *tooth*, *nails*, *rock*, *knapsack* — Lorc; *broken-pottery*, *two-coins*, *totem*, *amphora*, *ring*, *backpack* — Delapouite.

### La casa del jugador (casilla rodante, cabañas), cepillo y mesa de trabajo
| Uso | Título | Autor | Licencia |
|---|---|---|---|
| `home_caravan` (casilla inicial) | [FREE 1950s American Caravan](https://sketchfab.com/3d-models/free-1950s-american-caravan-a414984c0fab4e9aafb67df67ff1b221) | Libau Media | CC BY 4.0 |
| `home_cabin_wood` (mejora 1) | [Wooden Cabin](https://sketchfab.com/3d-models/wooden-cabin-c90674a377864ac1b8fd141ad1917ee3) | donnichols | CC BY 4.0 |
| `home_cabin_log` (mejora 2) | [Log Cabin](https://sketchfab.com/3d-models/log-cabin-07363bec96644674baa5877b63268e50) | Luis Gustavo | CC BY 4.0 |
| `tool_brush` (cepillo, también ícono) | [Paint Brush](https://sketchfab.com/3d-models/paint-brush-6a43d21e94d244898414b86c5e1a90a7) | MushyDay | CC BY 4.0 |
| `painted_wooden_table` (mesa de trabajo) | [Painted Wooden Table](https://polyhaven.com/a/painted_wooden_table) | Kirill Sannikov (Poly Haven) | CC0 |

Los íconos de herramientas de `Resources/UI/Icons3D` son renders de los propios modelos del juego (`tools/` → `IconBaker`), con las licencias de cada modelo.
Procesados con `tools/art/prep.mjs` (LODs y texturas aparte); modificados: optimizados y escalados.

### Interfaz: estilo único (marrón y pergamino)
| Uso | Fuente | Licencia |
|---|---|---|
| Marcos, botones, redondeles, casillas y barras de `Resources/UI/Kit` (todo el juego) | [Kenney UI Pack - Adventure](https://kenney.nl/assets/ui-pack-adventure) — Kenney | CC0 |

Se reescalaron a nueve zonas y se variaron de tono (selección, disponible, roto) con `tools/art/build_kit.py`. Reemplazan al kit gris de [Kenney UI Pack](https://kenney.nl/assets/ui-pack) usado antes.

### Personaje (retrato de la pantalla de la mesa)
| Uso | Fuente | Licencia |
|---|---|---|
| `Resources/Art/Models/Human` (persona animada, provisorio) | [Animated Human](https://opengameart.org/content/animated-human-low-poly) — Quaternius | CC0 |

### Sonido (reales, CC0)
| Uso | Fuente | Licencia |
|---|---|---|
| `Resources/Audio/Ambient/Forest.ogg` (ambiente de bosque en bucle; volumen subido y filtrado grave) | [Forest Ambience](https://opengameart.org/content/forest-ambience) — TinyWorlds | CC0 |
| `Resources/Audio/Steps/*` (pisadas en arena y piedra; normalizadas) | [Fantozzi's Footsteps (Grass/Sand & Stone)](https://opengameart.org/content/fantozzis-footsteps-grasssand-stone) — Fantozzi | CC0 |

Siguen provisorios y generados por código: grillos de noche, pala, cepillo, "clink" de reliquia y moneda (pendiente reemplazarlos por sonidos reales).

### Sonido, parte 2 (CC0)
| Uso | Fuente | Licencia |
|---|---|---|
| `Resources/Audio/Sfx/Dig.ogg` (palada) | [Shovel Sound](https://opengameart.org/content/shovel-sound) — themightyglider | CC0 |
| `Resources/Audio/Sfx/Clink1/2.ogg`, `Coin.ogg`, `Brush.ogg`, `Pickup.ogg`; `Ambient/Water.ogg` (agua, para lagos y rios) | [100 CC0 SFX #2](https://opengameart.org/content/100-cc0-sfx-2) — rubberduck | CC0 |

Normalizados en volumen. Siguen generados por código (provisorios): grillos de noche.

### Agua (lagos)
| Uso | Fuente | Licencia |
|---|---|---|
| `Resources/Art/Water` (shaders y materiales de agua, subgrafos y texturas) | Ejemplo "Production Ready" de Shader Graph (paquete `com.unity.shadergraph` de Unity 6) | Unity Companion License (uso en proyectos de Unity) |

### Fauna (modelos animados, Sketchfab, CC BY 4.0)
| Uso | Modelo | Autor | Licencia |
|---|---|---|---|
| `Resources/Art/Animals/alce.glb` | [Realistic Animated Elk 3D Model](https://sketchfab.com/3d-models/realistic-animated-elk-3d-model-787834f9caa2474d9f1814b807c072d7) | WildMesh 3D | CC BY 4.0 |
| `Resources/Art/Animals/oso.glb` | [Realistic Animated Bear 3D Model](https://sketchfab.com/3d-models/realistic-animated-bear-3d-model-bffc3c87d2d148ff8533e1cc8a11c9f1) | WildMesh 3D | CC BY 4.0 |
| `Resources/Art/Animals/liebre.glb` | [Hare (animated)](https://sketchfab.com/3d-models/hare-animated-948938cd237d49a9868662213fa05543) | bluekiwi.dog | CC BY 4.0 |
| `Resources/Art/Animals/paloma.glb` | [Pigeon](https://sketchfab.com/3d-models/pigeon-ddd5ef4a94eb4159937a9de25c45697c) | kenchoo | CC BY 4.0 |
| `Resources/Art/Animals/pajaro.glb` | [Bird Flying Animation](https://sketchfab.com/3d-models/bird-flying-animation-c221ef6d36024feab16f4f43f4974bbb) | Rukh3D | CC BY 4.0 |

### Hallazgos (modelos 3D, Sketchfab, CC BY 4.0)
| Uso | Modelo | Autor | Licencia |
|---|---|---|---|
| `Resources/Art/World/item_flint_arrowhead` | [Stone Arrowhead](https://sketchfab.com/3d-models/stone-arrowhead-426396cdd5994d698386ac4a4960795e) | Kade.Wolfe | CC BY 4.0 |
| `Resources/Art/World/item_iron_nail` | [CC0 - Nail](https://sketchfab.com/3d-models/cc0-nail-d995fda6a49b4772ad093f74801c37c2) | plaggy | CC BY 4.0 |
| `Resources/Art/World/item_shark_tooth` | [Megalodon Teeth Fossil](https://sketchfab.com/3d-models/megalodon-teeth-fossil-a1b86e083df246d8a275a4cca683b3f1) | huykhoi2407 | CC BY 4.0 |
| `Resources/Art/World/item_bronze_fibula` | [Wmid-0987e1 - Roman trumpet brooch](https://sketchfab.com/3d-models/wmid-0987e1-roman-trumpet-brooch-2ba09f5a65d6440790eac10643783d41) | Staffs FLO | CC BY 4.0 |
| `Resources/Art/World/item_ammonite` | [Ammonite, Science Zone UK](https://sketchfab.com/3d-models/ammonite-science-zone-uk-d0c620986bf142bd9ccdae83bc83a59e) | Thomas Flynn | CC BY 4.0 |
| `Resources/Art/World/item_medieval_key` | [Rusted Medieval Key](https://sketchfab.com/3d-models/rusted-medieval-key-657802a216f44573924add48df291324) | Sousinho | CC BY 4.0 |
| `Resources/Art/World/item_roman_denarius` | [Roman Coin](https://sketchfab.com/3d-models/roman-coin-72f4c572f4134742923cc173ac00c0d2) | Yanez Designs | CC BY 4.0 |
| `Resources/Art/World/item_bronze_axe` | [Bronze-Age Axe](https://sketchfab.com/3d-models/bronze-age-axe-b81ee521f1184a03b7982500095a5697) | Steven Janes | CC BY 4.0 |
| `Resources/Art/World/item_expedition_journal` | [Stalker's Journal](https://sketchfab.com/3d-models/stalkers-journal-f2b8fa6d38d546d9acf9fe6d4037a57a) | Guy in a Poncho | CC BY 4.0 |
| `Resources/Art/World/item_trilobite_slab` | [Paradoxides sp. Fossil](https://sketchfab.com/3d-models/paradoxides-sp-fossil-3db9d4b15151448d93d2d8cec9d16951) | LingthyManThatExists | CC BY 4.0 |
| `Resources/Art/World/item_relic_ceramic_vessel` | [Pre-Columbian vessel](https://sketchfab.com/3d-models/pre-columbian-vessel-9eb34e19cec74681a09e3a3201eec67f) | Bonn Center for Digital Humanities | CC BY 4.0 |
| `Resources/Art/World/item_relic_jade_pendant` | [Jade Paw Coin](https://sketchfab.com/3d-models/jade-paw-coin-4f1e3e830c954c4a8cc8c243502fbb54) | Lixue Lakestep | CC BY 4.0 |
| `Resources/Art/World/item_golden_torc` | [Egyptian Bracelet (Low poly)](https://sketchfab.com/3d-models/egyptian-bracelet-low-poly-6a5b8bf2929543f0bd0291be99928c33) | Bitbom | CC BY 4.0 |

Reducidos con `tools/art/prep.mjs` (escala real, LODs, texturas a 512 px). Sin modelo todavia (respaldo provisorio): pottery_shard, relic_gold_tunjo.

Cambios: escalados a tamano real y texturas de color extraidas del propio modelo a `Resources/Art/Animals/Tex` (el importador no leia las incrustadas). Comportamiento propio (`WildlifeSystem`, `WanderBrain`).

### Pisadas por superficie (sonido, CC0)
Paquete "Different steps on wood, stone, leaves, gravel and mud" (OpenGameArt, licencia CC0): https://opengameart.org/content/different-steps-on-wood-stone-leaves-gravel-and-mud
Usado en `Resources/Audio/Steps/Step{Mud,Gravel,Wood,Leaves}*`. Madera y hojas aun no se asignan a ningun terreno del mapa (solo grava en la orilla del agua y barro con lluvia).
