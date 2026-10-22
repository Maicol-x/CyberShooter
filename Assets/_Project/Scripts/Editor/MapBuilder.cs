using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CyberShooter.EditorTools
{
    /// <summary>
    /// GENERADOR DE NIVELES POR TEXTO (grid-based) - GREYBOX PURO.
    ///
    /// Menu: Tools > CyberShooter > Construir Mapa
    ///
    /// Sin materiales en la geometria: paredes, suelos, coberturas y plataformas
    /// usan el material por defecto de los primitivos de Unity.
    ///
    /// Leyenda:
    ///   #  Pared solida           cubo de 6 m de alto
    ///   .  Suelo transitable      losa de 0,1 m de grosor
    ///   C  Cobertura              cubo de 2 m de alto
    ///   ^  Plataforma elevada     cubo de 3 m de alto
    ///   -  Hueco para puerta      suelo sin pared (abertura)
    ///   P  Jugador                mueve Player12 a esa celda
    ///   E  Enemigo                instancia EnemyHumanoid
    ///   H  Salud                  instancia HealthPickup.prefab
    ///   A  Municion               cubo + AmmoPickup
    ///   B  Encuentro principal    marcador (disco + poste)
    ///   G  Salida                 mueve/crea ExtractionZone aqui
    ///   J  Lanzador de salto      marcador (mecanica pendiente)
    ///   X  Zona peligrosa         marcador (mecanica pendiente)
    ///   S  Secreto                marcador (mecanica pendiente)
    ///   T  Interruptor            marcador (mecanica pendiente)
    ///   V  Ascensor               marcador (mecanica pendiente)
    ///   R  Ruta alternativa       marcador (mecanica pendiente)
    ///   D  Oleada                 marcador (mecanica pendiente)
    ///
    /// Idempotente: antes de construir borra el grupo "GeneratedMap".
    /// No guarda la escena automaticamente.
    /// </summary>
    public static class MapBuilder
    {
        // ------------------------------------------------------------------
        //  Configuracion
        // ------------------------------------------------------------------

        private const string GeneratedRootName = "GeneratedMap";
        private const string EnemyPrefabPath = "Assets/Prefabs/Enemies/EnemyHumanoid.prefab";
        private const string HealthPrefabPath = "Assets/Prefabs/HealCube/HealthPickup.prefab";

        /// <summary>Tamano de celda en metros.</summary>
        private const float TileSize = 3f;

        /// <summary>Altura de las paredes.</summary>
        private const float WallHeight = 6f;

        /// <summary>Altura de las coberturas.</summary>
        private const float CoverHeight = 2f;

        /// <summary>Altura de las plataformas.</summary>
        private const float PlatformHeight = 3f;

        /// <summary>
        /// Si es true, las celdas con simbolo (P, E, H, A, B, G, J, X, S, T, V, R, D)
        /// tambien generan suelo debajo. Sin esto los objetos caerian al vacio.
        /// </summary>
        private const bool FloorUnderMarkers = true;

        /// <summary>
        /// Mapa de prueba. Filas = Z, columnas = X.
        /// Puedes sustituir este array por cualquier otro mapa.
        /// </summary>
        private static readonly string[] TestMap =
        {
            "#############################################################",
            "#...............#...................#.......................#",
            "#..P....A.......-.....E.......H.....-...........A...........#",
            "#...............#...................#.......................#",
            "#..C.........^..#..C.............C..#..^..............C.....#",
            "#......E........-.........E.........-........E..............#",
            "#...............#...................#.......................#",
            "#############-###-###################-###-###################",
            "#...............#...................#.......................#",
            "#..A.....^......-..E...........E....-.......^...............#",
            "#...............#...................#.......................#",
            "#..C........C...#.....C.......C.....#..C..............C.....#",
            "#.......E.......-.........H.........-........E..............#",
            "#...............#...................#.......................#",
            "#############-###-###################-###-###################",
            "#...............#...................#.......................#",
            "#..H............-....E.........E....-...........A...........#",
            "#.......^.......#...................#.......^...............#",
            "#..C........C...#..C.............C..#..C..............C.....#",
            "#...............-..........B........-.......................#",
            "#..A............#...................#............H..........#",
            "#...............#...................#.......................#",
            "#############-###-###################-###-###################",
            "#...............#...................#.......................#",
            "#..E.......A....-.......^...........-........E..............#",
            "#...............#...................#.......................#",
            "#..C........C...#....C..........C...#..C..............C.....#",
            "#.......H.......-.........E.........-............G..........#",
            "#...............#...................#.......................#",
            "#############################################################"
        };

        // ------------------------------------------------------------------
        //  Menu
        // ------------------------------------------------------------------

        [MenuItem("Tools/CyberShooter/Construir Mapa")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[MapBuilder] No se puede construir el mapa en Play Mode.");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[MapBuilder] No hay una escena valida abierta.");
                return;
            }

            // --- Idempotencia: borrar el mapa anterior ---
            GameObject previous = GameObject.Find(GeneratedRootName);
            if (previous != null)
            {
                Undo.DestroyObjectImmediate(previous);
                Debug.Log("[MapBuilder] Mapa anterior eliminado.");
            }

            var root = new GameObject(GeneratedRootName);
            Undo.RegisterCreatedObjectUndo(root, "Construir Mapa");

            // --- Prefabs ---
            GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            if (enemyPrefab == null)
                Debug.LogError("[MapBuilder] No encontre el prefab en: " + EnemyPrefabPath);

            GameObject healthPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HealthPrefabPath);
            if (healthPrefab == null)
                Debug.LogError("[MapBuilder] No encontre el prefab en: " + HealthPrefabPath);

            // --- Zona de extraccion existente (se reutiliza para 'G') ---
            GameObject extractionZone = GameObject.Find("ExtractionZone");

            int walls = 0;
            int floors = 0;
            int covers = 0;
            int platforms = 0;
            int enemies = 0;
            int health = 0;
            int ammo = 0;
            int encounters = 0;
            int exits = 0;
            int markers = 0;

            bool foundPlayer = false;
            Vector3 playerPosition = Vector3.zero;

            bool foundExit = false;
            Vector3 exitPosition = Vector3.zero;

            // --- Recorrido fila por fila / columna por columna ---
            for (int row = 0; row < TestMap.Length; row++)
            {
                string line = TestMap[row];

                for (int col = 0; col < line.Length; col++)
                {
                    char cell = line[col];

                    // Centro de la celda en el mundo (X = columna, Z = fila).
                    Vector3 tile = new Vector3(col * TileSize, 0f, row * TileSize);

                    switch (cell)
                    {
                        case '#':
                            SpawnBox(
                                root.transform,
                                "Wall_" + row + "_" + col,
                                tile + Vector3.up * (WallHeight * 0.5f),
                                new Vector3(TileSize, WallHeight, TileSize));
                            walls++;
                            break;

                        case '.':
                            SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile);
                            floors++;
                            break;

                        case '-':
                            // Hueco para puerta: suelo sin pared.
                            SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile);
                            floors++;
                            break;

                        case 'C':
                            SpawnBox(
                                root.transform,
                                "Cover_" + row + "_" + col,
                                tile + Vector3.up * (CoverHeight * 0.5f),
                                new Vector3(TileSize, CoverHeight, TileSize));
                            covers++;
                            break;

                        case '^':
                            SpawnBox(
                                root.transform,
                                "Platform_" + row + "_" + col,
                                tile + Vector3.up * (PlatformHeight * 0.5f),
                                new Vector3(TileSize, PlatformHeight, TileSize));
                            platforms++;
                            break;

                        case 'P':
                            if (FloorUnderMarkers)
                            {
                                SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile);
                                floors++;
                            }
                            playerPosition = tile;
                            foundPlayer = true;
                            break;

                        case 'E':
                            if (FloorUnderMarkers)
                            {
                                SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile);
                                floors++;
                            }
                            if (enemyPrefab != null)
                            {
                                SpawnEnemy(root.transform, enemyPrefab, tile, row, col);
                                enemies++;
                            }
                            break;

                        case 'H':
                            if (FloorUnderMarkers)
                            {
                                SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile);
                                floors++;
                            }
                            if (healthPrefab != null)
                            {
                                SpawnHealth(root.transform, healthPrefab, tile, row, col);
                                health++;
                            }
                            break;

                        case 'A':
                            if (FloorUnderMarkers)
                            {
                                SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile);
                                floors++;
                            }
                            SpawnAmmo(root.transform, tile, row, col);
                            ammo++;
                            break;

                        case 'B':
                            if (FloorUnderMarkers)
                            {
                                SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile);
                                floors++;
                            }
                            SpawnBeacon(root.transform, "Encounter", tile, row, col);
                            encounters++;
                            markers++;
                            break;

                        case 'G':
                            if (FloorUnderMarkers)
                            {
                                SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile);
                                floors++;
                            }
                            SpawnBeacon(root.transform, "Exit", tile, row, col);
                            exits++;
                            markers++;
                            exitPosition = tile;
                            foundExit = true;
                            break;

                        case 'J':
                            if (FloorUnderMarkers) { SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile); floors++; }
                            SpawnMarker(root.transform, "JumpPad", tile, row, col);
                            markers++;
                            break;

                        case 'X':
                            if (FloorUnderMarkers) { SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile); floors++; }
                            SpawnMarker(root.transform, "Hazard", tile, row, col);
                            markers++;
                            break;

                        case 'S':
                            if (FloorUnderMarkers) { SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile); floors++; }
                            SpawnMarker(root.transform, "Secret", tile, row, col);
                            markers++;
                            break;

                        case 'T':
                            if (FloorUnderMarkers) { SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile); floors++; }
                            SpawnMarker(root.transform, "Switch", tile, row, col);
                            markers++;
                            break;

                        case 'V':
                            if (FloorUnderMarkers) { SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile); floors++; }
                            SpawnMarker(root.transform, "Elevator", tile, row, col);
                            markers++;
                            break;

                        case 'R':
                            if (FloorUnderMarkers) { SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile); floors++; }
                            SpawnMarker(root.transform, "Route", tile, row, col);
                            markers++;
                            break;

                        case 'D':
                            if (FloorUnderMarkers) { SpawnFloor(root.transform, "Floor_" + row + "_" + col, tile); floors++; }
                            SpawnMarker(root.transform, "Wave", tile, row, col);
                            markers++;
                            break;

                        default:
                            // Espacio u otro caracter: celda vacia.
                            break;
                    }
                }
            }

            // --- Salida: mover (o crear) la ExtractionZone ---
            if (foundExit)
            {
                MoveOrCreateExtraction(ref extractionZone, exitPosition);
            }
            else
            {
                Debug.LogWarning("[MapBuilder] El mapa no contiene ninguna 'G': no hay salida.");
            }

            // --- Mover al jugador ---
            if (foundPlayer)
            {
                MovePlayer(playerPosition);
            }
            else
            {
                Debug.LogWarning("[MapBuilder] El mapa no contiene ninguna 'P': el jugador no se movio.");
            }

            EditorSceneManager.MarkSceneDirty(scene);

            int width = TestMap.Length > 0 ? TestMap[0].Length : 0;
            int height = TestMap.Length;

            Debug.Log(
                "[MapBuilder] Greybox generado." +
                " Paredes=" + walls +
                " Suelos=" + floors +
                " Coberturas=" + covers +
                " Plataformas=" + platforms +
                " Enemigos=" + enemies +
                " Salud=" + health +
                " Municion=" + ammo +
                " Encuentros=" + encounters +
                " Salidas=" + exits +
                " Marcadores=" + markers +
                " Jugador=" + (foundPlayer ? playerPosition.ToString("F1") : "sin P") +
                " | Celda=" + TileSize + " m" +
                " | Mapa=" + width + "x" + height + " celdas (" + (width * TileSize) + "x" + (height * TileSize) + " m)");
        }

        [MenuItem("Tools/CyberShooter/Borrar Mapa Generado")]
        public static void Clear()
        {
            GameObject previous = GameObject.Find(GeneratedRootName);
            if (previous == null)
            {
                Debug.Log("[MapBuilder] No hay ningun mapa generado.");
                return;
            }

            Undo.DestroyObjectImmediate(previous);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log("[MapBuilder] Mapa generado eliminado.");
        }

        // ------------------------------------------------------------------
        //  Helpers de geometria
        // ------------------------------------------------------------------

        private static GameObject SpawnBox(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = size;

            // Sin materiales: se conserva el material por defecto del primitivo.
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

            return go;
        }

        private static GameObject SpawnFloor(Transform parent, string name, Vector3 tile)
        {
            // La losa tiene 0,1 m de grosor y su cara superior queda en y = 0.
            Vector3 center = tile + Vector3.up * -0.05f;
            return SpawnBox(parent, name, center, new Vector3(TileSize, 0.1f, TileSize));
        }

        // ------------------------------------------------------------------
        //  Helpers de gameplay
        // ------------------------------------------------------------------

        private static void SpawnEnemy(Transform parent, GameObject prefab, Vector3 position, int row, int col)
        {
            var enemy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            enemy.name = "Enemy_" + row + "_" + col;
            enemy.transform.position = position;
            enemy.transform.rotation = Quaternion.identity;
        }

        private static void SpawnHealth(Transform parent, GameObject prefab, Vector3 tile, int row, int col)
        {
            var pickup = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            pickup.name = "Health_" + row + "_" + col;
            // El prefab mide 0,6 m: centro a 0,35 m para que quede sobre la losa.
            pickup.transform.position = tile + Vector3.up * 0.35f;
            pickup.transform.rotation = Quaternion.identity;
        }

        private static void SpawnAmmo(Transform parent, Vector3 tile, int row, int col)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Ammo_" + row + "_" + col;
            go.transform.SetParent(parent, false);
            go.transform.position = tile + Vector3.up * 0.30f;
            go.transform.localScale = Vector3.one * 0.5f;

            // Sin material: gris por defecto (greybox).
            var box = go.GetComponent<BoxCollider>();
            if (box != null) box.isTrigger = true;

            go.AddComponent<AmmoPickup>();
        }

        /// <summary>Disco fino en el suelo, sin collider. Marca un punto de diseno.</summary>
        private static void SpawnMarker(Transform parent, string type, Vector3 tile, int row, int col)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Marker_" + type + "_" + row + "_" + col;

            var col3d = go.GetComponent<Collider>();
            if (col3d != null) Object.DestroyImmediate(col3d);

            go.transform.SetParent(parent, false);
            go.transform.position = tile + Vector3.up * 0.09f;
            go.transform.localScale = new Vector3(1.6f, 0.09f, 1.6f);
        }

        /// <summary>Disco grande + poste vertical: para Encuentro (B) y Salida (G).</summary>
        private static void SpawnBeacon(Transform parent, string type, Vector3 tile, int row, int col)
        {
            SpawnMarker(parent, type, tile, row, col);

            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "Marker_" + type + "_Post_" + row + "_" + col;

            var col3d = post.GetComponent<Collider>();
            if (col3d != null) Object.DestroyImmediate(col3d);

            post.transform.SetParent(parent, false);
            post.transform.position = tile + Vector3.up * 2f;
            post.transform.localScale = new Vector3(0.35f, 2f, 0.35f);
        }

        private static void MoveOrCreateExtraction(ref GameObject extractionZone, Vector3 tile)
        {
            if (extractionZone == null)
            {
                extractionZone = new GameObject("ExtractionZone");
                Undo.RegisterCreatedObjectUndo(extractionZone, "Crear ExtractionZone");
                extractionZone.AddComponent<ExtractionZone>();
                Debug.Log("[MapBuilder] ExtractionZone creada (no existia).");
            }

            Undo.RecordObject(extractionZone.transform, "Mover ExtractionZone");
            extractionZone.transform.position = tile + Vector3.up * 0.5f;
            Debug.Log("[MapBuilder] ExtractionZone movida a " + extractionZone.transform.position.ToString("F2"));
        }

        private static void MovePlayer(Vector3 position)
        {
            GameObject player = GameObject.Find("prota");
            if (player == null) player = GameObject.Find("Player12");
            if (player == null)
            {
                Debug.LogError("[MapBuilder] No encontre a 'prota' ni a 'Player12' en la escena.");
                return;
            }

            Undo.RecordObject(player.transform, "Mover prota");
            // 5 cm sobre la losa para evitar z-fighting con la cara superior.
            player.transform.position = position + Vector3.up * 0.05f;
            Physics.SyncTransforms();

            Debug.Log("[MapBuilder] prota movido a " + player.transform.position.ToString("F2"));
        }
    }
}
