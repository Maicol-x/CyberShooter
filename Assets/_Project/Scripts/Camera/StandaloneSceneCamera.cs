using UnityEngine;

namespace CyberShooter.World
{
    /// <summary>
    /// Camara de escena para jugar la region directamente (sin Bootstrap).
    /// Si ya existe una MainCamera de otra escena (flujo Bootstrap con region additiva),
    /// esta camara se autodestruye para no renderizar dos veces.
    /// </summary>
    public class StandaloneSceneCamera : MonoBehaviour
    {
        private void Awake()
        {
            Camera mine = GetComponent<Camera>();
            Camera[] all = FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            foreach (Camera other in all)
            {
                if (other == null || other == mine) continue;
                if (!other.CompareTag("MainCamera")) continue;
                if (other.gameObject.scene != gameObject.scene)
                {
                    Destroy(gameObject);
                    return;
                }
            }
        }
    }
}
