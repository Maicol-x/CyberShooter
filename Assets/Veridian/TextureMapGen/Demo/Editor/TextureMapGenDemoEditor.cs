using UnityEditor;
using UnityEngine;
using Veridian.TextureMapGen.Demo;
using Veridian.TextureMapGen.Editor;

namespace Veridian.TextureMapGen.Demo.Editor
{
    [CustomEditor(typeof(TextureMapGenDemo))]
    public class TextureMapGenDemoEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "This component exists only as a lightweight scene launcher for the Texture Map Gen demo. " +
                "It does not run texture generation at runtime. Use the buttons below in the Unity Editor.",
                MessageType.Info
            );

            DrawDefaultInspector();

            GUILayout.Space(10);

            TextureMapGenDemo demo = (TextureMapGenDemo)target;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Demo Controls", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();

            Color oldColor = GUI.backgroundColor;
            GUI.backgroundColor = TextureMapGenGUIUtility.ColorUpdate;

            if (GUILayout.Button(
                    new GUIContent(
                        "Open Main Window",
                        "Opens the main Texture Map Gen editor window."
                    ),
                    TextureMapGenGUIUtility.GetActionButtonStyle(),
                    GUILayout.Height(30)))
            {
                TextureMapGenMainWindow.OpenWindow();
            }

            if (GUILayout.Button(
                    new GUIContent(
                        "Open Demo Window",
                        "Opens the procedural demo texture generator."
                    ),
                    TextureMapGenGUIUtility.GetActionButtonStyle(),
                    GUILayout.Height(30)))
            {
                TextureMapGenDemoWindow.OpenWindow();
            }

            GUI.backgroundColor = oldColor;

            EditorGUILayout.EndHorizontal();

            GUILayout.Space(5);

            GUI.backgroundColor = TextureMapGenGUIUtility.ColorGenerate;

            if (GUILayout.Button(
                    new GUIContent(
                        "Generate Procedural Demo Textures",
                        "Creates procedural albedo textures and optionally sends them to the main Texture Map Gen window."
                    ),
                    TextureMapGenGUIUtility.GetActionButtonStyle(),
                    GUILayout.Height(36)))
            {
                TextureMapGenDemoWindow.GenerateFromDemoComponent(demo);
            }

            GUI.backgroundColor = oldColor;

            EditorGUILayout.EndVertical();

            serializedObject.ApplyModifiedProperties();
        }
    }
}