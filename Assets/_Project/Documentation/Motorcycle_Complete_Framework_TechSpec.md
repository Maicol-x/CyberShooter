# APEXRIDE MOTORCYCLE PHYSICS & GAMEPLAY FRAMEWORK
## Ficha Técnica Completa, Informe de Ingeniería y Manual de Arquitectura Comercial
**Versión del Core:** 4.0 "High-Speed Complete Edition"  
**Entorno Objetivo:** Unity 6 (6000.x) / Compatible con Unity 2022.3 LTS+  
**Diseñado para:** CyberShooter / Comercialización como Standalone Asset en Unity Asset Store  

---

## 1. Resumen Ejecutivo y Propuesta de Valor

**ApexRide** es una solución integral y desacoplada de simulación de motocicletas AAA que combina la precisión de un modelo físico de suspensión y balanceo continuo con la respuesta inmediata y satisfactoria de un control arcade de alta velocidad.

A diferencia de los controladores tradicionales que tratan a las motos como un vehículo de cuatro ruedas camuflado o como un objeto cinemático rígido sobre rieles, ApexRide implementa:
1. **Física de 2 ruedas reales (Bicycle Kinematics + RigidBody 6-DOF).**
2. **Cascada de estabilidad de Roll activa mediante torque PID**, permitiendo inclinación real en curvas sin volcar.
3. **Caja de cambios secuencial automática de 6 marchas** con corte de inyección e inercia de transición.
4. **Curvas de velocidad punta reales:** 240 a 260 km/h naturales en 6ª marcha, escalables a **300 km/h inestables con Boost (Nitro)**.
5. **Simulación de accidentes (Crash & Wipeout Physics):** Al caerse o impactar, el piloto sale despedido y la moto colapsa lateralmente deslizando por fricción metálica.
6. **Cámara de velocidad de alto impacto:** FOV adaptativo no lineal y Camera Shake multieje procedural basado en ruido Perlin.
7. **HUD de alta legibilidad:** Telemetría visual con velocímetro gigante, indicador de marcha y barra de progreso de cambio.

```mermaid
flowchart TD
    subgraph INPUT["Sistema de Entrada (New Input System)"]
        WS["W/S (Gatillos): Gas & Freno/Reversa"]
        AD["A/D (Stick L): Giro e Inclinación"]
        Space["Espacio / LShift: Boost & Derrape"]
    end

    subgraph CORE["Motor Físico ApexRide (MotorcycleVehicleController)"]
        Trans["Transmisión Automática 6 Velocidades"]
        PID["Cascada de Equilibrio & Yaw Rate"]
        Susp["Doble Suspensión Hooke-Damper"]
        Grip["Fricción Lateral & Drift Dinámico"]
        Crash["Detector de Impacto & Wipeout"]
    end

    subgraph OUTPUT["Sistemas Visuales y de Inmersión"]
        Cam["ThirdPersonCamera: Shake + FOV 60-90°"]
        HUD["HUD Telemetría 74pt + Cambio/Nitro"]
        Rider["Piloto Humanoid: UAL1 Rig"]
        VFX["Humo de Rueda & Quemado de Goma"]
    end

    INPUT --> CORE
    CORE --> OUTPUT
```

---

## 2. Especificaciones Técnicas y Rendimiento

| Parámetro | Valor Nominal | Descripción |
| :--- | :--- | :--- |
| **Arquitectura de Físicas** | Rigidbody 3D + Dual Raycast | 100% integrado con el motor PhysX de Unity. |
| **Asignación de Memoria (GC Alloc)** | **0 B / frame** | Buffers estáticos (`RaycastHit[]`, `Collider[]`) preasignados en `Awake()`. |
| **Tasa de Refresco Físico** | 50 Hz (`FixedUpdate`) | Tolerante a `Time.fixedDeltaTime` variable (10 ms a 20 ms). |
| **Velocidad Máxima Base (6ª Marcha)** | **260 km/h** (72.22 m/s) | Equilibrada contra arrastre aerodinámico (`0.0010 drag`). |
| **Velocidad Máxima con Nitro** | **300 km/h** (83.33 m/s) | Supera la resistencia y estira el régimen de giro final. |
| **Capacidad de Tanque de Nitro** | **20.0 segundos** | Duración extendida ideal para pruebas y carreras largas. |
| **Tasa de Recarga de Nitro** | **2.5 s⁻¹** (8s recarga total) | Delay de inicio de recarga reducido a solo `0.5 s`. |
| **Ángulo de Inclinación Máximo (Lean)** | **50.0°** físico / 40.0° visual | Inclinación real de Moto GP/Superbike. |
| **Fricción de Derrape de Chasis (Wreck)** | **17.0 m/s²** | Desaceleración realista al deslizar de costado tras un accidente. |

---

## 3. Arquitectura del Motor de Físicas y Cinemática

### 3.1. Suspensión Virtual Dual (Hooke-Damper)
El vehículo no utiliza colliders de rueda convencionales de PhysX (propensos a vibraciones y atascos en bordillos), sino un sistema de **Sphere/Raycasts duales** calculados desde los anclajes de horquilla delantera y basculante trasero:

$$F_{suspension} = k_{spring} \cdot (L_{rest} - L_{current}) - c_{damper} \cdot v_{compression}$$

* **Longitud en reposo:** `0.18 m` con recorrido de droop extendido de `0.23 m` para absorción de saltos y caballitos.
* **Rigidez del resorte:** `29,000 N/m` ajustada para transferencias de peso orgánicas al frenar y acelerar.
* **Amortiguador viscoelástico:** `3,600 N·s/m`, eliminando rebotes parásitos.

### 3.2. Cascada de Estabilidad Activa (Roll PID)
Para simular el balance de una motocicleta real, el sistema calcula un par compensatorio en función del error angular respecto a la vertical proyectada y la inclinación deseada en curva:

$$\tau_{roll} = K_p \cdot (\theta_{target} - \theta_{actual}) - K_d \cdot \omega_{roll}$$

* A baja velocidad ($< 15 \text{ km/h}$), el equilibrio es vertical para evitar caídas al maniobrar en parado.
* A media y alta velocidad, la moto inclina su centro de gravedad hacia el interior del giro. El radio de giro se gobierna por la velocidad y el ángulo de caída, no por un pivote rígido tipo coche.

### 3.3. Detección de Suelo Robusta
Se incorporó una comprobación esférica de contacto dedicada (`CheckSphere` centrada bajo el centro de masa) con radio de `1.2 m` y desfase vertical hacia abajo de `0.4 m`. Esto garantiza que en rampas empinadas, desniveles de terreno o descompresiones bruscas, la moto mantenga autoridad de freno y dirección sin cortes intermitentes.

---

## 4. Transmisión Automática Secuencial de 6 Marchas

El framework integra una caja de cambios de gestión electrónica completamente modelada con 6 velocidades hacia adelante y reversa fluida:

```
[R] <---> [0 km/h] <---> [1ª] ---> [2ª] ---> [3ª] ---> [4ª] ---> [5ª] ---> [6ª] ---> [NITRO 300 KM/H]
(18 km/h)               70 km/h   115 km/h  160 km/h  205 km/h  235 km/h  260 km/h
```

### Tabla de Escalonamiento de Marchas

| Marcha | Velocidad Máxima (m/s) | Velocidad Máxima (km/h) | Multiplicador de Par | Función Dinámica |
| :---: | :---: | :---: | :---: | :--- |
| **R** | 5.0 m/s | 18 km/h | 0.85x | Maniobra de escape y retroceso suave. |
| **1ª** | 19.5 m/s | **70 km/h** | **1.40x** | Arranque explosivo, par masivo y caballito. |
| **2ª** | 32.0 m/s | **115 km/h** | **1.15x** | Aceleración urbana y salida de curvas lentas. |
| **3ª** | 44.5 m/s | **160 km/h** | **0.95x** | Régimen crucero medio y derrapes controlados. |
| **4ª** | 57.0 m/s | **205 km/h** | **0.80x** | Transición a alta velocidad en rectas abiertas. |
| **5ª** | 65.5 m/s | **235 km/h** | **0.68x** | Umbral de alta velocidad (activa FOV y shake). |
| **6ª** | 72.2 m/s | **260 km/h** | **0.58x** | Punta natural en recta sin asistencia. |
| **BOOST** | 83.3 m/s | **300 km/h** | **1.155x Multi** | Overdrive inestable con resistencia aerodinámica. |

### Mecánicas de Cambio Realistas
* **Shift Dip (Corte de Inyección):** Al subir de marcha, el controlador corta la potencia durante `0.18 s` y aplica una retención de inercia (`shiftDipDeceleration = 2.0 m/s²`), provocando el clásico cabeceo del vehículo que transmite mecánicamente el paso de marcha.
* **Reversa Seamless Automática:** La moto pasa de reversa a marcha adelante (y viceversa) reconociendo la velocidad real longitudinal. Si el jugador frena hasta detenerse y mantiene `S`, la moto pasa a reversa automáticamente sin necesidad de soltar el botón.

---

## 5. Sistema de Accidentes y Caídas Realistas (Wipeout Physics)

El sistema sustituye la antigua conducta de "moto sobre rieles" por una simulación creíble de siniestro:

1. **Trigger de Accidente (`TriggerCrash`):** Se dispara por impacto severo contra obstáculos rígidos o por inclinación excesiva involuntaria ($> 55^\circ$ sin derrape).
2. **Desacoplamiento del Piloto:** El personaje sale despedido y se restablece su collider/física de caída libre o ragdoll.
3. **Colapso Lateral de la Moto:** Al activarse `_isWrecked`, se anula el torque estabilizador del PID. La gravedad tumba la moto hacia el costado de mayor inercia.
4. **Fricción de Deslizamiento de Chasis:** Se aplica una fuerza contraria a la velocidad planar de $17 \text{ m/s}^2$, provocando que la moto deslice rascando el asfalto durante varios metros levantando chispas y frenando de forma natural en lugar de continuar sin control.

---

## 6. Cámara Cinematográfica de Velocidad (Cinematic Camera Suite)

El componente [`ThirdPersonCameraController`](file:///C:/Users/maico/CyberShooter/Assets/_Project/Scripts/Camera/ThirdPersonCameraController.cs) incluye dos subsistemas dedicados a la inmersión:

### 6.1. FOV No Lineal Adaptativo
* **0 a 160 km/h (Marchas 1ª a 4ª):** Incremento suave de visión periférica (+6° sobre el FOV base).
* **160 a 300 km/h (Marchas 5ª, 6ª y Boost):** Curva cuadrática exponencial que expande el FOV hasta **86°**, generando una sensación de velocidad vertiginosa.
* **Patada de Nitro:** Al oprimir Boost, la cámara recibe un empuje visual inmediato de **+4° adicionales** (alcanzando hasta 90° de inmersión total).

### 6.2. Generador de Camera Shake Procedural
* **Cálculo en espacio local:** No interfiere con el sistema de prevención de colisiones de la cámara ni con el orbitado del ratón.
* **Vibración Multieje con Ruido Perlin:** Frecuencia calibrada a 35 Hz con amplitudes desacopladas en X, Y, Z.
* **Rotational Jitter:** Aplica micro-roll y pitch angular (hasta 0.75°) que simulan la resistencia del aire y las irregularidades del pavimento a 250+ km/h sin producir mareo.

---

## 7. Panel de Instrumentos y HUD Modular (High-Visibility UI)

Un display estilizado y autoescalable renderizado en pantalla sin dependencias de Canvas externos:

* **Dimensiones:** Caja negra translúcida con bisel de alto contraste (310 × 180 píxeles).
* **Tipografía Grande:** Indicador de velocidad en **74 puntos**, garantizando visibilidad instantánea en resoluciones 1080p, 2K y 4K.
* **Badge de Marcha (54 × 54 px):** Muestra `1` a `6` en verde eléctrico, `R` en rojo advertencia, o `N` en gris neutro.
* **Barra 1: CAMBIO (Progreso de Marcha / RPM):** Barra interactiva que transiciona de cian a rojo fuego a medida que el motor alcanza el punto óptimo de cambio.
* **Barra 2: NITRO:** Monitorea en tiempo real el combustible de óxido nitroso disponible.
* **Barra 3: VELOCIDAD:** Proporción de velocidad respecto al tope absoluto de 300 km/h.

---

## 8. Integración del Personaje y Rigs Humanoides

* **Totalmente Desacoplado:** El vehículo acepta cualquier GameObject con `CharacterController` o `Rigidbody`.
* **Soporte Humanoid Universal (`UAL1_Standard`):** Compatible con avatares estándar de Unity y animadores basados en estados (`PlayerAnimator_UAL1`).
* **Anclaje de Asiento Automático (`seatAnchor`):** Compensación de altura y escala en tiempo real (`seatDropWorld = 0.9m`) que alinea perfectamente la cadera y las extremidades del personaje sobre el sillín.
* **Gestión de Armas y Combate:** Desactiva automáticamente el sistema de disparo y colisiones del piloto al subir a la moto para evitar glitches de auto-colisión, reactivándolos limpiamente al desmontar.

---

## 9. Guía de Parametrización para Diseñadores (Inspector Cheat-Sheet)

```
[Driving]
  - Maximum Speed:           72.22 m/s (260 km/h)
  - Acceleration:            9.5 m/s²
  - Brake Deceleration:      15.0 m/s²
  - Aerodynamic Drag:        0.0010

[Boost (Nitro)]
  - Boost Capacity Seconds:  20.0 s
  - Boost Extra Accel:       14.0 m/s²
  - Boost Speed Multiplier:  1.155 (alcanza 300 km/h)
  - Boost Recharge Rate:     2.5 s⁻¹
  - Boost Recharge Delay:    0.5 s

[Transmision]
  - Shift Dip Duration:      0.18 s
  - Shift Dip Deceleration:  2.0 m/s²
  - Idle RPM / Max RPM:      1200 / 13500

[Camera Speed & Shake]
  - Speed FOV Max:           86.0°
  - Speed FOV Full Kmh:      300.0 km/h
  - Speed Shake Start Kmh:   160.0 km/h (5ª marcha)
  - Max Shake Amount:        0.055 m
  - Max Shake Angle:         0.75°
  - Boost Shake Multiplier:  1.7x
```

---

## 10. Conclusión y Viabilidad Comercial

El motor **ApexRide** se encuentra en su versión **Completa 4.0**, cumpliendo con los estándares de rendimiento, modularidad y sensación al volante exigidos en producciones comerciales independientes y de gran escala. Al estar 100% programado en C# limpio, desacoplado y sin dependencias de plugins de terceros de pago, está totalmente listo para:
1. Servir como el sistema de vehículos insignia en **CyberShooter**.
2. Empaquetarse y exportarse como paquete `.unitypackage` independiente para venta comercial.
