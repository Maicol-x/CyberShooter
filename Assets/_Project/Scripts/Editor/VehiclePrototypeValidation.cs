using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CyberShooter.World;

namespace CyberShooter.Editor
{
    public static class VehiclePrototypeValidation
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Vehicles/PF_Motorcycle_Prototype.prefab";
        private const string RegionScenePath = "Assets/_Project/Scenes/World/R01_Applacian/R01_Terrain.unity";

        [MenuItem("CyberShooter/Vehicles/Validate Motorcycle Prototype")]
        public static void ValidatePrototype()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
                throw new InvalidOperationException("Motorcycle prototype prefab was not found at " + PrefabPath);

            Rigidbody body = prefab.GetComponent<Rigidbody>();
            BoxCollider frameCollider = prefab.GetComponent<BoxCollider>();
            MotorcycleVehicleController controller = prefab.GetComponent<MotorcycleVehicleController>();
            if (body == null || frameCollider == null || controller == null)
                throw new InvalidOperationException("Prototype root must have a Rigidbody, BoxCollider, and MotorcycleVehicleController.");
            if (!(controller is IControllableVehicle))
                throw new InvalidOperationException("Motorcycle controller does not implement the shared vehicle contract.");

            SerializedObject serializedController = new SerializedObject(controller);
            float maximumLean = serializedController.FindProperty("maximumLeanAngle").floatValue;
            float leanStartSpeed = serializedController.FindProperty("leanStartSpeed").floatValue;
            float leanFullSpeed = serializedController.FindProperty("leanFullSpeed").floatValue;
            float rollStiffness = serializedController.FindProperty("rollStiffness").floatValue;
            float rollResponse = serializedController.FindProperty("rollResponse").floatValue;
            float maximumRollAcceleration = serializedController.FindProperty("maximumRollAcceleration").floatValue;
            if (maximumLean > 45f || leanStartSpeed < 0f || leanFullSpeed <= leanStartSpeed ||
                rollStiffness <= 0f || rollResponse <= 0f || maximumRollAcceleration <= 0f)
            {
                throw new InvalidOperationException("Motorcycle lean and balance tuning is outside its safe arcade range.");
            }

            Collider[] colliders = prefab.GetComponentsInChildren<Collider>(true);
            if (colliders.Length != 1 || colliders[0] != frameCollider)
                throw new InvalidOperationException("Prototype visuals must remain collider-free; only the root frame collider is expected.");

            string[] referenceNames =
            {
                "visualRoot",
                "frontSuspensionPoint",
                "rearSuspensionPoint",
                "frontWheelPivot",
                "rearWheelPivot",
                "frontWheelVisual",
                "rearWheelVisual",
                "seatAnchor",
                "exitPoint",
                "cameraAnchor"
            };
            foreach (string referenceName in referenceNames)
            {
                SerializedProperty reference = serializedController.FindProperty(referenceName);
                if (reference == null || reference.objectReferenceValue == null)
                    throw new InvalidOperationException("Prototype reference is missing: " + referenceName);
            }

            Scene regionScene = SceneManager.GetSceneByPath(RegionScenePath);
            bool openedForValidation = !regionScene.IsValid() || !regionScene.isLoaded;
            if (openedForValidation)
                regionScene = EditorSceneManager.OpenScene(RegionScenePath, OpenSceneMode.Additive);
            Scene bootstrapScene = SceneManager.GetSceneByPath("Assets/_Project/Scenes/00_Bootstrap.unity");
            bool openedBootstrapForValidation = !bootstrapScene.IsValid() || !bootstrapScene.isLoaded;
            if (openedBootstrapForValidation)
                bootstrapScene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/00_Bootstrap.unity", OpenSceneMode.Additive);

            try
            {
                GameObject instance = null;
                foreach (GameObject root in regionScene.GetRootGameObjects())
                {
                    if (root.name == "Motorcycle_Prototype_R01")
                    {
                        instance = root;
                        break;
                    }
                }

                if (instance == null || PrefabUtility.GetCorrespondingObjectFromSource(instance) != prefab)
                    throw new InvalidOperationException("R01_Terrain must contain the prototype prefab instance.");

                Terrain terrain = null;
                foreach (GameObject root in regionScene.GetRootGameObjects())
                {
                    terrain = root.GetComponent<Terrain>();
                    if (terrain != null) break;
                }

                if (terrain == null)
                    throw new InvalidOperationException("R01_Terrain does not contain its expected Terrain component.");

                PlayerMotor playerMotor = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Project/Prefabs/Player/PF_Player.prefab").GetComponent<PlayerMotor>();
                if (playerMotor == null || playerMotor.InputActions == null ||
                    playerMotor.InputActions.FindAction("Player/Move", false) == null ||
                    playerMotor.InputActions.FindAction("Player/Interact", false) == null)
                {
                    throw new InvalidOperationException("Player prefab must provide the existing Move and Interact actions.");
                }

                WorldEntryPoint entryPoint = null;
                foreach (GameObject root in bootstrapScene.GetRootGameObjects())
                {
                    entryPoint = root.GetComponentInChildren<WorldEntryPoint>(true);
                    if (entryPoint != null) break;
                }

                if (entryPoint == null ||
                    Vector2.Distance(entryPoint.SpawnXZ, new Vector2(instance.transform.position.x, instance.transform.position.z)) >
                    controller.InteractionRange)
                {
                    throw new InvalidOperationException("The motorcycle must be within interaction range of the world entry point.");
                }
            }
            finally
            {
                if (openedBootstrapForValidation)
                    EditorSceneManager.CloseScene(bootstrapScene, true);
                if (openedForValidation)
                    EditorSceneManager.CloseScene(regionScene, true);
            }

            Debug.Log("[VehiclePrototypeValidation] Vehicle contract, collider separation, arcade lean/balance tuning, player input actions, prefab references, world-entry proximity, and R01_Terrain placement validated.");
        }
    }
}
