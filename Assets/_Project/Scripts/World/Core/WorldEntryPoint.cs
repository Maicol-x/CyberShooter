using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CyberShooter.World
{
    /// <summary>
    /// Entrada al mundo desde la escena persistente.
    ///
    /// Carga la escena de terreno de la region inicial (una sola escena, no es
    /// streaming de sectores) y coloca al jugador en el punto de entrada. El
    /// StreamingService de la etapa E3 sustituira esta carga por el sistema
    /// definitivo, manteniendo el mismo punto de aparicion.
    /// </summary>
    public class WorldEntryPoint : MonoBehaviour
    {
        [Header("Region inicial")]
        [SerializeField] private string initialRegionScene = "R01_Terrain";
        [SerializeField] private bool loadOnStart = true;

        [Header("Punto de aparicion (XZ)")]
        [Tooltip("Se usa la altura del terreno para colocar al jugador sobre el.")]
        [SerializeField] private Vector2 spawnXZ = new Vector2(1905f, 1024f);
        [SerializeField] private float spawnYaw = 270f;
        [SerializeField] private float spawnHeightOffset = 1.2f;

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

            // Se inmoviliza al jugador mientras el terreno termina de cargar.
            if (motor != null) motor.enabled = false;
            if (controller != null) controller.enabled = false;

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

            Terrain terrain = Terrain.activeTerrain;
            if (terrain == null)
            {
                Debug.LogError("[WorldEntryPoint] La region no contiene un Terrain.", this);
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
