using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CyberShooter.World
{
    public class WorldEntryPoint : MonoBehaviour
    {
        [Header("Region inicial")]
        [SerializeField] private string initialRegionId = "R01";
        [SerializeField] private string initialRegionScene = "R01_Terrain";
        [SerializeField] private bool loadOnStart = true;

        [Header("Punto de aparicion (XZ)")]
        [SerializeField] private Vector2 spawnXZ = new Vector2(1905f, 1024f);
        [SerializeField] private float spawnYaw = 270f;
        [SerializeField] private float spawnHeightOffset = 1.2f;

        public string InitialRegionId => initialRegionId;
        public string InitialRegionScene => initialRegionScene;
        public Vector2 SpawnXZ => spawnXZ;

        private void Start()
        {
            if (loadOnStart) StartCoroutine(EnterWorld());
        }

        private IEnumerator EnterWorld()
        {
            GameObject player = GameObject.FindWithTag("Player");
            PlayerMotor motor = player != null ? player.GetComponent<PlayerMotor>() : null;
            CharacterController controller = player != null ? player.GetComponent<CharacterController>() : null;

            if (motor != null) motor.enabled = false;
            if (controller != null) controller.enabled = false;

            WorldStreamingManager streaming = WorldStreamingManager.Instance
                                              ?? WorldStreamingManager.EnsureInstance();
            if (streaming != null && streaming.IsInitialized)
            {
                streaming.RequestLoadRegion(initialRegionId, initialRegionScene);

                float timeout = 30f;
                float elapsed = 0f;
                while (elapsed < timeout)
                {
                    if (!streaming.IsRegionLoaded(initialRegionId))
                    {
                        elapsed += Time.deltaTime;
                        yield return null;
                        continue;
                    }
                    break;
                }

                if (elapsed >= timeout)
                {
                    Debug.LogWarning("[WorldEntryPoint] Timeout esperando a que la region " + initialRegionId + " se active.", this);
                }
            }
            else
            {
                Scene regionScene = SceneManager.GetSceneByName(initialRegionScene);
                if (!regionScene.IsValid() || !regionScene.isLoaded)
                {
                    AsyncOperation op = SceneManager.LoadSceneAsync(initialRegionScene, LoadSceneMode.Additive);
                    if (op != null)
                    {
                        while (!op.isDone) yield return null;
                    }
                    else
                    {
                        Debug.LogError("[WorldEntryPoint] No se pudo cargar la escena de region: " + initialRegionScene, this);
                    }
                }
            }

            Terrain terrain = Terrain.activeTerrain;
            if (terrain == null)
            {
                // La region puede ser una caja de pruebas de piso basico (sin heightmap).
                Debug.Log("[WorldEntryPoint] La region no contiene un Terrain; usando altura base del piso.", this);
            }

            if (player != null)
            {
                float y = terrain != null
                    ? terrain.SampleHeight(new Vector3(spawnXZ.x, 0f, spawnXZ.y)) + terrain.transform.position.y
                    : 0f;

                Vector3 position = new Vector3(spawnXZ.x, y + spawnHeightOffset, spawnXZ.y);
                player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, spawnYaw, 0f));
                Physics.SyncTransforms();

                Debug.Log("[WorldEntryPoint] Jugador en " + initialRegionScene + " " + position.ToString("F1"), this);
            }

            if (controller != null) controller.enabled = true;
            if (motor != null) motor.enabled = true;
        }
    }
}
