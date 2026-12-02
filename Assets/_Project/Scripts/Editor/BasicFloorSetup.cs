#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CyberShooter.EditorTools
{
    /// <summary>
    /// Crea una escena minima de prueba: solo un piso basico gris.
    /// Menu: CyberShooter/Test/Piso Basico Gris
    /// </summary>
    public static class BasicFloorSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/Test_Greybox.unity";

        [MenuItem("CyberShooter/Test/Piso Basico Gris")]
        public static void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[BasicFloorSetup] No se puede crear la escena en Play Mode.");
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Piso: cubo plano con material por defecto (gris).
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "PisoBasico";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(120f, 1f, 120f);
            GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.BatchingStatic);

            // Luz direccional para que el gris se vea.
            GameObject sun = new GameObject("Sun");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1f;
            sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

            // Camara fija sobre el piso .
            GameObject cameraObj = new GameObject("Main Camera");
            cameraObj.tag = "MainCamera";
            Camera cam = cameraObj.AddComponent<Camera>();
            cameraObj.transform.position = new Vector3(0f, 5f, -10f);
            cam.clearFlags = CameraClearFlags.Skybox;

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[BasicFloorSetup] Escena creada con piso basico gris: " + ScenePath);
        }
    }
}
#endif