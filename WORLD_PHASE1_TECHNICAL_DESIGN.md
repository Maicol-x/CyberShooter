# CyberShooter — Fase 1: Diseño técnico del mundo abierto

> **Estado:** propuesta de arquitectura. No se ha modificado ningún sistema funcional.
> **Base inspeccionada:** Unity 6000.6.5f1 · URP 17.6 · Input System 1.20 · escena `SampleScene` · 48 scripts · commit `d28a6e5`.
> **Mapa de referencia:** `North Hemisphere` (mapa del planeta, geografía canónica del juego).

---

## 0. Punto de partida real (verificado, no supuesto)

| Elemento | Estado real hoy |
|---|---|
| Escena de juego | `Assets/_Project/Scenes/SampleScene.unity` — 5 raíces, 96 GameObjects, **sin nivel** |
| Nivel | El greybox antiguo **se elimina y no se recupera** (decisión del proyecto) |
| Juego | Arranca gracias a `CombatBootstrap`, que crea una **arena de prueba en runtime** |
| Combate | Funcional: 2 armas, granadas, escudo, cobertura, apuntado, IA, HUD |
| Jugador | Objeto de escena `prota` (64 huesos, `PlayerAnimator_UAL1`), **no es prefab** |
| Cámara | `ThirdPersonCameraController` propia sobre `Main Camera` |
| Carga de escenas | Solo 1 escena en build settings; `SceneManager` estándar |
| Addressables | **No instalado** |
| Terrain | Módulos `terrain` + `terrainphysics` presentes en Unity |
| AI Navigation | Paquete 2.0.15 instalado, **sin NavMesh en uso** (la IA usa `CharacterController`) |
| Input | `InputSystem_Actions` con mapas `Player` (incluye `Interact`) y `UI` |
| Tests | 0 |
| Audio en gameplay | 0 referencias |

### Bloqueantes que hay que resolver **antes** de escribir código de mundo

1. **8.412 archivos sin commitear** (incluye el borrado intencional de `_ThirdParty`) y la escena marcada como *dirty*.
   → Solución mínima: commit de línea base + etiqueta. Sin esto, cualquier cambio del mundo se mezcla con 500k líneas de borrados y no se puede revertir por partes.
2. **El jugador no es un prefab.** Si se duplica a mano en la escena de bootstrap, las dos copias divergen.
   → Solución mínima: extraer `prota` a `PF_Player.prefab` y usar instancia en `SampleScene` y en `00_Bootstrap`.
3. **`CombatBootstrap` actúa en cualquier escena.** En el mundo real no creará la arena (detecta suelo por raycast), pero sí añadirá componentes y desactivará `PlayerShooting` en silencio.
   → Solución mínima: guarda por escena/flag (`buildTestArena = false` en escenas de mundo). 2 líneas.

Ninguno de los tres exige refactorizar los sistemas de combate.

---

## 1. Arquitectura propuesta del mundo abierto

### 1.1 Modelo conceptual (4 niveles)

```
PLANETA  (WorldDefinition)
  └── REGIÓN        territorio jugable continuo, p. ej. Applacian Restes   (RegionDefinition)
        └── SECTOR  celda de streaming de 256 m                          (generada por grid)
              └── POI  punto de interés con contenido propio             (POIDefinition)
```

- **Región** = unidad de geografía + estado de guerra + escena(s) de terreno. Es también la unidad de guardado y de simulación.
- **Sector** = unidad de carga/descarga. No se autora como asset: se deduce del rectángulo de la región.
- **POI** = unidad de contenido y de misión (asentamiento, instalación, ruina, mirador, zona natural).

### 1.2 Estructura de datos (ScriptableObjects)

Todo el mundo es **data-driven**. Nada de coordenadas ni estados hardcodeados en scripts.

```csharp
// CyberShooter.World
public enum RegionState { Operational, Threatened, Contested, Lost, Recovered }
public enum POIKind { Settlement, MilitaryFacility, IndustrialSite, NaturalArea, Landmark, Gateway }

[CreateAssetMenu(menuName = "CyberShooter/World/Region")]
public class RegionDefinition : ScriptableObject
{
    public string regionId;              // "R01"
    public string displayName;           // nombre canónico del mapa
    public Vector2 worldOrigin;          // metros, esquina SO en la rejilla global
    public Vector2 sizeMeters;           // p. ej. (2048, 2048)
    public float sectorSize = 256f;
    public Vector2 mapAnchorNormalized;  // 0..1 sobre la imagen del mapa (posición del pin)
    public float mapRadiusNormalized;    // tamaño del pin en el mapa
    public string terrainScene;          // escena base, siempre cargada en la región
    public RegionState initialState;
    public string[] adjacentRegionIds;   // grafo de mundo
    public RegionSimProfile simulation;  // valores base de la capa dinámica
    public POIDefinition[] pois;
}

[CreateAssetMenu(menuName = "CyberShooter/World/POI")]
public class POIDefinition : ScriptableObject
{
    public string poiId;                 // "R01_P02"
    public string displayName;           // etiqueta provisional hasta que narrativa la fije
    public string regionId;
    public POIKind kind;
    public Vector2 localPosition;        // metros dentro de la región
    public float activationRadius = 120f;
    public string contentScene;          // escena additiva del POI (puede ser null)
    public bool isSafeZone;              // punto de reaparición / sin combate
    public bool missionCritical;         // blindado contra la simulación
    public bool canChangeOwner = true;
}
```

Además: `WorldDefinition` (lista de regiones, referencia al mapa, hemisferio, semilla), `WorldEventDefinition`, `MissionDefinition`, `EncounterTable`, `RegionSimProfile`.

### 1.3 Servicios en runtime

Una sola escena persistente (`00_Bootstrap`) con servicios, jugador, cámara y UI:

| Servicio | Responsabilidad |
|---|---|
| `WorldService` | Registro de regiones, región actual, conversión de coordenadas |
| `RegionTracker` | Detecta en qué región/sector está el jugador y lo publica en eventos |
| `StreamingService` | Carga/descarga additiva de terreno, sectores y POIs |
| `WarSimulationService` | Tick de estados regionales y eventos |
| `MissionService` | Estado de misiones, protección de contenido narrativo |
| `PlayerSessionService` | Spawn, reaparición en POI seguro, checkpoint |
| `SaveService` | Serialización de estado de mundo (fase posterior, esquema ya definido) |

Comunicación: **eventos C# estáticos** (`RegionChanged`, `WarStateChanged`, `MissionProgressed`) para no acoplar UI/sistemas. No se introduce ningún bus externo.

### 1.4 Decisión: por qué data-driven con ScriptableObjects

- Permite añadir regiones sin tocar código ni escenas existentes (requisito 2.4).
- Los diseñadores pueden ajustar estados y eventos sin recompilar.
- Es el patrón que ya usa Unity para contenido y encaja con el tamaño del equipo.

**Alternativa descartada:** JSON/prefabs con configuración embebida. Se descarta porque pierde validación en editor, referencias tipadas y diff legible en git.

---

## 2. Organización de escenas, regiones, prefabs y sistemas

### 2.1 Escenas

```
Assets/_Project/Scenes/
├── 00_Bootstrap.unity                 ← persistente: Player, Camera, UI, Services
├── Sandbox/
│   └── SampleScene.unity              ← INTACTA: banco de pruebas de combate
└── World/
    └── R01_Applacian/
        ├── R01_Terrain.unity          ← terreno + carreteras base (siempre cargada en R01)
        ├── R01_S_02_03.unity          ← sector con contenido (POI industrial)
        ├── R01_S_05_01.unity          ← sector con contenido (asentamiento)
        └── ...                        ← solo existen los sectores que tienen contenido
```

Reglas:

- **Solo una escena de terreno activa** por región. Los sectores se cargan encima.
- **Sectores vacíos no existen como escena.** El `StreamingService` los trata como "nada que cargar": coste cero.
- `SampleScene` **no se toca** y sigue siendo la referencia de combate. Se mantiene en build settings como sandbox de desarrollo (desactivada en builds de release).
- La escena de bootstrap **nunca** contiene geometría de mundo.

**Alternativa descartada:** una escena única por región con todo dentro. Se descarta por picos de carga, memoria y bloqueo de trabajo en paralelo.

### 2.2 Prefabs

```
Assets/_Project/Prefabs/
├── Player/PF_Player.prefab            ← extraído de prota (cambio mínimo, ver §0.3)
├── World/
│   ├── POI/POI_Industrial_*.prefab
│   ├── POI/POI_Settlement_*.prefab
│   ├── Encounters/ENC_*.prefab        ← grupos de spawn reutilizando EnemySpawner
│   └── Props/…
└── Enemies/EnemyHumanoid.prefab       ← ya existe, sin cambios
```

### 2.3 Scripts

```
Assets/_Project/Scripts/
├── World/
│   ├── Core/          WorldService, RegionTracker, WorldPosition, WorldDefinition
│   ├── Streaming/     StreamingService, SectorLoader, StreamingBudget
│   ├── War/           WarSimulationService, RegionStateMachine, WarDirector
│   ├── Missions/      MissionService, MissionRuntime
│   └── POI/           POIController, EncounterDirector, SafeZone
├── Player/ Combat/ Enemy/ Camera/ UI/ Items/ Editor/   ← SIN CAMBIOS salvo §0.3
```

Namespaces: `CyberShooter.World`, `CyberShooter.World.Streaming`, `CyberShooter.World.War`, `CyberShooter.World.Missions`, `CyberShooter.World.POI`.

### 2.4 Datos

```
Assets/_Project/Data/World/
├── World_NorthHemisphere.asset
├── Regions/R01_Applacian.asset
├── POIs/R01_*.asset
├── Events/EVT_*.asset
└── Missions/M01_*.asset
```

---

## 3. Representación del planeta y conexión de territorios

### 3.1 Dos capas separadas (decisión clave)

| Capa | Qué representa | Dónde vive |
|---|---|---|
| **Geográfica** | Posición real de la región en el planeta (pin en el mapa) | `mapAnchorNormalized` + `adjacentRegionIds` |
| **Jugable** | Metros cuadrados reales donde corre la física | `worldOrigin` + `sizeMeters` (rejilla plana) |

El mapa `North Hemisphere` se usa como **geografía canónica**: define qué regiones existen, cómo se llaman y qué hay entre ellas. La capa jugable es plana y contigua, no esférica.

**Por qué:** la física, la cámara y la IA actuales asumen suelo plano. Un planeta esférico real exige *floating origin*, gravedad radial y reescribir la cámara — coste enorme para un juego cuyo núcleo es combate a pie.

**Alternativa descartada:** planeta esférico navegable con streaming volumétrico. Se pospone indefinidamente; solo se reconsideraría si el diseño exigiera vuelo orbital jugable.

### 3.2 Rejilla de mundo

- Cada región ocupa un rectángulo de tamaño real (vertical slice: 2048 × 2048 m).
- Las regiones **adyacentes comparten borde exacto** en `worldOrigin`, de modo que más adelante se puede caminar de una a otra sin fundido.
- Las regiones no contiguas se conectan por **viaje rápido** desde el mapa o por "puertas" narrativas.

### 3.3 Conversión de coordenadas (`WorldPosition`)

```csharp
Vector2 ToWorld(Vector2 regionLocal, RegionDefinition r) => r.worldOrigin + regionLocal;
Vector2 ToLocal(Vector2 world, RegionDefinition r)     => world - r.worldOrigin;
Vector2Int ToSector(Vector2 regionLocal, float size)   => Vector2Int.FloorToInt(regionLocal / size);
Vector2 ToMapNormalized(Vector2 regionLocal, RegionDefinition r) // para UI del planeta
```

El `RegionTracker` evalúa cada 0,2 s la posición del jugador contra los rectángulos registrados y emite `RegionChanged` / `SectorChanged`. El HUD muestra **"Región · Sector"** y el mapa resalta el pin correspondiente.

**Alternativa descartada:** triggers físicos por región. Se descarta porque obliga a tener colliders gigantes en escenas de streaming (coste y fragilidad al recargar).

### 3.4 Vista de planeta

- **Fase 1 del mundo:** el mapa es una **UI** (imagen + pines + estados de guerra + viaje rápido). Cero coste 3D.
- **Fase posterior:** globo 3D en órbita, reutilizando los mismos `RegionDefinition` (los pines ya tienen posición normalizada).

---

## 4. Estrategia de carga y descarga

### 4.1 Modelo

- **Terreno:** 1 escena por región, cargada al entrar y descargada al salir.
- **Sectores:** rejilla de 256 m → región de 2048 m = 8 × 8 = 64 celdas posibles.
- **Radio de carga:** 1 sector alrededor del jugador (3×3 = 9 celdas). **Radio de descarga:** 2 (histéresis de 1 celda para evitar *thrashing*).
- **POIs:** se cargan con su sector, salvo que estén marcados como `alwaysLoaded` (asentamiento base).

### 4.2 Reglas de ejecución

1. Máximo **1 carga asíncrona en vuelo** (`LoadSceneAsync`, `allowSceneActivation = false` hasta que el frame esté listo).
2. Precarga del anillo siguiente cuando el jugador lleva **> 60 %** del sector actual.
3. Descarga solo tras 2 s fuera de radio, y nunca la celda donde está el jugador.
4. `Application.backgroundLoadingPriority = Low` durante gameplay; `High` en pantallas de carga.
5. Al cruzar de región: fundido breve + carga del terreno + 1 anillo de sectores.

### 4.3 Presupuesto y validación

- Objetivo: **< 8 ms** de pico por frame de streaming y **ningún hitch > 100 ms**.
- Instrumentación: `ProfilerRecorder` sobre `SceneManager` + marcador propio `Streaming.Load`.
- Criterio de aceptación de la etapa E3: recorrido completo de 2 km sin hitches > 100 ms en el equipo objetivo.

### 4.4 Decisión: sin Addressables por ahora

Addressables **no está instalado** y no hace falta para streaming por escenas: `SceneManager` additivo cubre el caso con cero dependencias nuevas.

- **Se reconsiderará** si aparece duplicación real de assets grandes entre sectores (> 200 MB) o si hace falta parchear contenido.
- **Alternativa descartada:** Addressables desde el día 1. Añade build pipeline, grupos y catalogado antes de tener contenido que lo justifique.

---

## 5. Integración con el combate actual

### 5.1 Qué se reutiliza tal cual (no se toca)

`PlayerMotor` · `ThirdPersonCameraController` · `CameraShake` · `WeaponManager` · `WeaponVisualFactory` · `PlasmaShield` · `GrenadeSystem` · `GrenadeProjectile` · `CoverController` · `PlayerAimController` · `PlayerCrouchVisual` · `PlayerCombatController` · `PlayerHealth` · `AmmoManager` · `EnemyAI` · `EnemyHealth` · `EnemySpawner` · `ExtractionZone` · `CombatHUD` · `UIManager`.

### 5.2 Qué se añade (capa fina encima, sin modificar lo anterior)

| Nuevo | Función |
|---|---|
| `EncounterDirector` | Activa/desactiva grupos de `EnemySpawner` según sector, estado regional y distancia |
| `POIController` | Ciclo de vida del POI: dueño, hostilidad, recompensas, misión asociada |
| `SafeZone` | Anula spawns y combate; punto de reaparición |
| `PlayerSessionService` | Escucha `PlayerHealth.OnDeath`, reaparece en el último `SafeZone` sin recargar escena |
| `WorldHUD` | Región/sector actual, estado de guerra, objetivo activo |

**`EnemySpawner` ya resuelve**: cupo máximo, oleada inicial, distancia mínima/máxima al jugador, descarte de posiciones bloqueadas y prefabs configurables. El `EncounterDirector` solo decide **cuándo** existe el spawner, no cómo spawnea.

### 5.3 Dependencia concreta detectada

`PlayerHealth.Die()` desactiva motor, disparo, combate, apuntado, cobertura y cámara, y dispara `OnDeath`. **No recarga escena** — perfecto para mundo abierto: `PlayerSessionService` puede reubicar al jugador y reactivar componentes sin tocar `PlayerHealth`.

### 5.4 Cámara y jugador en escena persistente

`ThirdPersonCameraController.target` está serializado a `prota`. Al instanciar el jugador desde prefab, `PlayerSessionService` asigna `target` en `Awake`. Una línea, sin cambios de arquitectura.

### 5.5 Navegación de enemigos (decisión aplazada con criterio)

`EnemyAI` usa `CharacterController` + raycasts, no NavMesh. Para el vertical slice **se mantiene**, porque:
- funciona hoy y está probado,
- evita un refactor de IA en una fase de arquitectura,
- el terreno del slice es abierto y con obstáculos simples.

**Criterio para cambiar:** si en la validación (E4) más del 20 % de los enemigos se queda atascado, se añade `NavMeshSurface` por región (paquete ya instalado) con un adaptador que mueva el `CharacterController`. No antes.

### 5.6 HUD: duplicidad a resolver en E5

Hoy conviven `UIManager` (vida, escudo, Game Over, nivel completado) y `CombatHUD` (armas, granadas, ayuda). No es un bug, pero duplican munición/vida y en mundo abierto se pisarán. Decisión propuesta: **`UIManager` = HUD de estado del jugador; `CombatHUD` = HUD de combate**. Se separan por responsabilidad con un flag, sin reescribir ninguno.

---

## 6. Sistema de guerra dinámica

### 6.1 Estados

| Estado | Significado jugable |
|---|---|
`Operational` | Control propio. POIs activos, comercio y misiones disponibles. |
`Threatened` | Presión enemiga. Patrullas extra, eventos inminentes. |
`Contested` | Combate activo. POIs disputados, spawns elevados. |
`Lost` | Control enemigo. Servicios cortados, misiones alternativas. |
`Recovered` | Recién recuperado. Servicios degradados temporalmente. |

### 6.2 Modelo (deliberadamente pequeño)

Cada región tiene dos valores, no un ejército simulado:

```
pressure  (0..100)  → amenaza acumulada
control   (0..100)  → control del jugador
```

Tick cada **60 s** de juego, solo para regiones **no visibles** (la región actual no simula: sus cambios llegan por eventos con aviso previo).

```
pressure += baseThreat(region) * dt
          + sum(modificadores de eventos activos)
          - garrison(control) * supply(adjacency)
control  += acciones del jugador (misiones, defensas, recuperaciones)
          - pressure * 0.1 * dt
```

Transiciones por umbrales con histéresis. Sin economía, sin unidades, sin facciones simuladas a nivel de soldado.

### 6.3 Eventos

`WorldEventDefinition`: id, tipo, peso, cooldown, condiciones (estado, región, misión activa), duración, efectos (cambio de estado, modificador de spawn, POI tomado, misión generada).

`WarDirector` selecciona **como máximo 1 evento por región y tick**, con semilla determinista por partida → mismo resultado al recargar.

### 6.4 Protección de la campaña (requisito 3)

Reglas duras, implementadas en `MissionService`:

1. Un POI `missionCritical` **nunca** puede quedar inaccesible: la simulación puede cambiar su estado visual pero no borrar contenido.
2. Si una región `Lost` contiene el siguiente paso de una misión principal, la misión **cambia de variante** (recuperación) en lugar de bloquearse.
3. Los eventos aleatorios **no pueden cancelar** una misión narrativa en curso; como mucho la retrasan (cola con prioridad).
4. Toda consecuencia automática se anuncia antes (radio/HUD) o es reversible.

**Por qué este diseño:** genera consecuencias creíbles con coste O(regiones) por tick y sin riesgo de romper la campaña, que es el fallo clásico de los mundos con simulación agresiva.

**Alternativas descartadas:** simulación por unidades (coste y ningún beneficio perceptible) y guerra puramente scriptada (no cumple "la guerra evoluciona alrededor del jugador").

---

## 7. Primera región jugable propuesta

### 7.1 Elección: **Applacian Restes** (nombre canónico del mapa)

**Por qué esta y no otra:**

| Criterio | Applacian Restes |
|---|---|
Geografía auténtica y diferenciada | Zona de ruinas industriales en el oeste del continente central, junto al borde árido |
Variedad en un solo slice | Zona natural (cañón/meseta), industrial (ruinas), asentamiento y mirador |
Conexión de mundo | Limita con **Central Contingent** (hub) y con la ruta a **Reen-see Mining Platforms** |
Escala manejable | 2 × 2 km basta para validar streaming y exploración |
Ampliable | Se puede extender hacia el desierto o hacia la costa sin rehacer nada |

**Alternativa considerada:** *Galor-Fort Outpost* (instalación militar al sur, junto a Mwimoo Jungles). Se descarta **para el primer slice** porque su interés principal (base militar + selva) exige dos biomas a la vez; queda como **R02** natural.

### 7.2 Especificación del slice

| Parámetro | Valor |
|---|---|
ID | `R01` |
Superficie | 2048 × 2048 m |
Sectores | 8 × 8 de 256 m (solo se autoran los que tienen contenido) |
Estado inicial | `Threatened` |
Escena de terreno | `R01_Terrain.unity` |
Escenas de sector | 5 iniciales |

### 7.3 POIs (etiquetas **provisionales**, pendientes de narrativa)

| ID | Tipo | Función | Estado |
|---|---|---|---|
`R01_P01` | Gateway | Control de carretera de entrada desde Central Contingent. Tutorial de controles. | Seguro |
`R01_P02` | IndustrialSite | Complejo de procesado en ruinas. Espacio de combate principal. | Disputado |
`R01_P03` | Settlement | Asentamiento minero. Zona segura, PNJ, reaparición. | Operativo |
`R01_P04` | Landmark | Antena/mirador sobre la meseta. Objetivo de misión y de evento. | Amenazado |
`R01_P05` | NaturalArea | Cañón con patrullas enemigas. Exploración y recursos. | Amenazado |

Carreteras: `P01 → P03 → P02 → P04` (eje principal) y senda secundaria `P03 → P05`.

### 7.4 Misión narrativa `M01` (provisional)

> **Objetivo:** restablecer la retransmisión de la región para reabrir el enlace con Central Contingent.

Pasos: llegar a `P01` → hablar con el contacto → recuperar una célula de energía en `P02` → escoltarla a `P04` → defender la antena durante un asalto corto → estado de región pasa a `Operational`.

Diseñada con `MissionDefinition` y pasos como datos, no como una escena scriptada monolítica.

### 7.5 Evento dinámico `EVT_01` (provisional)

> **Ataque al asentamiento (`P03`).** Se dispara si `pressure(R01) > 60` o cada N ticks con probabilidad sembrada.

Consecuencia: oleada en `P03` durante 3 min. Si el jugador lo defiende → `control +15`, `Recovered` temporal. Si lo ignora → `P03` pasa a `Contested`, servicios cortados 10 min y `pressure +10`.

Bloqueado mientras `M01` esté en curso (regla §6.4).

### 7.6 Criterios de aceptación del slice

- [ ] Recorrer 2 km a pie sin hitches > 100 ms.
- [ ] Los 5 POIs se cargan/descargan correctamente al entrar y salir de su sector.
- [ ] Combate completo (armas, granadas, escudo, cobertura, muerte) fuera del sandbox.
- [ ] `M01` completable de principio a fin.
- [ ] `EVT_01` cambia el estado de la región y se refleja en HUD y mapa.
- [ ] Reaparición en `P03` tras morir, sin recargar escena.
- [ ] Guardado/carga restaura estado regional, posición y progreso de `M01`.

---

## 8. Riesgos técnicos, decisiones y dependencias

### 8.1 Riesgos

| # | Riesgo | Impacto | Mitigación |
|---|---|---|---|
R1 | Hitches de streaming | Alto | 1 carga en vuelo, precarga al 60 %, presupuesto medido en E3 |
R2 | `CharacterController` en pendientes/cañón | Medio | Ajustar `slopeLimit` y validar puntos de paso; evitar rampas > 45° |
R3 | IA atascada en terreno abierto | Medio | Criterio §5.5 (si > 20 %, añadir NavMesh por región) |
R4 | Duplicación de assets entre sectores (sin Addressables) | Medio | Compartir materiales/mallas de forma explícita; revisar en E3 |
R5 | Duplicidad de HUD | Bajo | Separar responsabilidades en E5 |
R6 | Escena dirty + 8.412 archivos sin commitear | Alto | Bloqueante §0.1: commit de línea base antes de empezar |
R7 | Jugador no es prefab | Medio | Extraer a `PF_Player` en E1 (cambio mínimo) |
R8 | Región `Lost` bloquea campaña | Alto | Reglas de protección §6.4 |
R9 | Sin tests | Medio | 3 smoke tests desde E2 (movimiento, daño, carga de sector) |
R10 | `CombatBootstrap` actúa fuera del sandbox | Bajo | Guarda por escena en E1 |

### 8.2 Dependencias nuevas

**Ninguna.** Se usa lo ya instalado: `SceneManager`, `Terrain`, `Input System`, `AI Navigation` (solo si R3 se materializa), `Cinemachine` (no se usa).

### 8.3 Decisiones y alternativas descartadas (resumen)

| Decisión | Alternativa descartada | Motivo |
|---|---|---|
Mundo plano en rejilla + mapa 2D como capa geográfica | Planeta esférico jugable | Coste desproporcionado; rompe física/cámara actuales |
Escenas aditivas por sector | Escena única por región | Picos de carga y bloqueo de trabajo paralelo |
Sin Addressables en esta fase | Addressables desde el inicio | Dependencia y complejidad sin contenido que la justifique |
Reutilizar `EnemySpawner` + `EncounterDirector` | Nuevo sistema de spawns | No duplicar una pieza que ya cumple |
IA actual con `CharacterController` | Migrar todo a NavMesh | Refactor no justificado sin datos de atasco |
5 estados con presión/control | Simulación por unidades | Coste alto, beneficio imperceptible |
`UIManager` + `CombatHUD` separados por rol | Un solo HUD nuevo | Evita reescribir UI funcional |

---

## 9. Orden de implementación (etapas pequeñas y verificables)

| Etapa | Contenido | Entregable verificable | Estimación |
|---|---|---|---|
**E0** | Commit de línea base, etiqueta, build limpio | Repo reproducible; `SampleScene` sigue jugable | 0,5 d |
**E1** | `PF_Player`, `00_Bootstrap`, `WorldService` + `RegionTracker`, guarda de `CombatBootstrap` | Se entra en bootstrap, se ve región/sector en consola; sandbox intacto | 1–2 d |
**E2** | Terreno R01 (2 km), materiales URP, colisión, carreteras base | Caminar por el terreno sin caídas ni huecos | 2–3 d |
**E3** | `StreamingService` + 5 escenas de sector | Recorrido completo sin hitches > 100 ms | 2–3 d |
**E4** | POIs, `EncounterDirector`, `SafeZone`, combate en mundo | Enemigos, daño y muerte funcionando fuera del sandbox | 3–4 d |
**E5** | HUD de mundo, mapa del planeta, separación de HUDs | Región/sector/estado visibles; mapa con pines | 2 d |
**E6** | `WarSimulationService` + `EVT_01` | Un evento cambia el estado y se nota en el juego | 2–3 d |
**E7** | `MissionService` + `M01` | Misión completable con progreso persistente | 2–3 d |
**E8** | Guardado/carga | Restaura estado, posición y misión | 1–2 d |
**E9** | Validación del vertical slice | Checklist §7.6 en verde | 1 d |

Cada etapa termina con: build que compila, playtest corto y commit propio. Ninguna etapa modifica sistemas de combate salvo las excepciones ya justificadas (§0.3).

---

## 10. Resumen ejecutable

- **No se recupera** el greybox antiguo ni `_ThirdParty`.
- **No se toca** `SampleScene` como banco de pruebas de combate.
- El mundo se construye **en escenas nuevas**, con datos en ScriptableObjects y servicios en una escena de bootstrap.
- La geografía sale del mapa `North Hemisphere`; el espacio jugable es una rejilla plana contigua.
- El primer territorio es **Applacian Restes** (R01): 2 × 2 km, 5 POIs, 1 misión y 1 evento dinámico.
- La guerra dinámica son **5 estados + presión/control + eventos con semilla**, no una simulación de ejércitos.
- Todo el plan es incremental: cada etapa deja el juego jugable y verificable.
