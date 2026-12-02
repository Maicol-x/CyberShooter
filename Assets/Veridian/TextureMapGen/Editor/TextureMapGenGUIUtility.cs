using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Veridian.TextureMapGen.Editor
{
    public static class TextureMapGenGUIUtility
    {
        private const string PrefOutputPath = "Veridian_TextureMapGen_OutputPath";

        public const string DefaultOutputRoot = "Assets/VeridianData/TextureMapGen";
        public const string DefaultGeneratedPath = DefaultOutputRoot + "/Generated";

        public static Color ColorGenerate
        {
            get
            {
                return EditorGUIUtility.isProSkin
                    ? new Color(0.25f, 0.55f, 0.25f)
                    : new Color(0.4f, 0.9f, 0.4f);
            }
        }

        public static Color ColorUpdate
        {
            get
            {
                return EditorGUIUtility.isProSkin
                    ? new Color(0.2f, 0.45f, 0.7f)
                    : new Color(0.4f, 0.7f, 1.0f);
            }
        }

        public static Color ColorDelete
        {
            get
            {
                return EditorGUIUtility.isProSkin
                    ? new Color(0.7f, 0.25f, 0.25f)
                    : new Color(0.9f, 0.4f, 0.4f);
            }
        }

        public static string GetOutputPath()
        {
            string stored = EditorPrefs.GetString(PrefOutputPath, DefaultGeneratedPath);
            return NormalizeProjectAssetFolderPath(stored, DefaultGeneratedPath);
        }

        public static void SetOutputPath(string path)
        {
            EditorPrefs.SetString(PrefOutputPath, path ?? "");
        }

        public static void DrawToolHeader(string title, string subtitle)
        {
            GUILayout.Space(10);

            GUIStyle titleStyle = new GUIStyle(EditorStyles.largeLabel)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            GUIStyle subtitleStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };

            EditorGUILayout.LabelField(title, titleStyle);
            EditorGUILayout.LabelField(subtitle, subtitleStyle);

            GUILayout.Space(10);
        }

        public static bool DrawGroupHeader(ref bool foldoutState, string title)
        {
            GUILayout.Space(5);
            EditorGUILayout.BeginVertical("box");

            GUIStyle headerStyle = EditorStyles.foldoutHeader;
            foldoutState = EditorGUILayout.Foldout(foldoutState, title, true, headerStyle);

            return foldoutState;
        }

        public static void EndGroup()
        {
            EditorGUILayout.EndVertical();
        }

        public static void DrawQuickStartGuide(string prefKey, System.Action drawContent)
        {
            bool showHelp = EditorPrefs.GetBool(prefKey, true);

            GUILayout.Space(5);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUI.BeginChangeCheck();

            GUIStyle foldoutStyle = new GUIStyle(EditorStyles.foldout)
            {
                fontStyle = FontStyle.Bold
            };

            bool newShowHelp = EditorGUILayout.Foldout(showHelp, " Quick Start Guide", true, foldoutStyle);

            if (EditorGUI.EndChangeCheck())
            {
                EditorPrefs.SetBool(prefKey, newShowHelp);
            }

            if (newShowHelp)
            {
                GUILayout.Space(5);
                drawContent?.Invoke();
                GUILayout.Space(5);
            }

            EditorGUILayout.EndVertical();
            GUILayout.Space(5);
        }

        public static Rect DrawDragAndDropZone(string text)
        {
            return DrawDragAndDropZone(
                text,
                "Drag and drop one Texture2D asset directly into this zone."
            );
        }

        public static Rect DrawDragAndDropZone(string text, string tooltip)
        {
            Rect dropRect = GUILayoutUtility.GetRect(0f, 42f, GUILayout.ExpandWidth(true));
            Event currentEvent = Event.current;

            bool isHovering =
                dropRect.Contains(currentEvent.mousePosition) &&
                (currentEvent.type == EventType.DragUpdated || currentEvent.type == EventType.DragPerform) &&
                DragAndDrop.objectReferences != null &&
                DragAndDrop.objectReferences.Length > 0;

            Color oldBackground = GUI.backgroundColor;

            if (isHovering)
            {
                GUI.backgroundColor = ColorUpdate;
            }

            GUIStyle boxStyle = new GUIStyle(EditorStyles.helpBox)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };

            GUI.Box(
                dropRect,
                new GUIContent(text, tooltip),
                boxStyle
            );

            GUI.backgroundColor = oldBackground;

            GUILayout.Space(5);
            return dropRect;
        }

        public static GUIStyle GetActionButtonStyle()
        {
            GUIStyle style = new GUIStyle(GUI.skin.button)
            {
                fontStyle = FontStyle.Bold
            };

            if (EditorGUIUtility.isProSkin)
            {
                style.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
                style.hover.textColor = Color.white;
            }
            else
            {
                style.normal.textColor = new Color(0.1f, 0.1f, 0.1f);
                style.hover.textColor = Color.black;
            }

            return style;
        }

        public static bool DrawDestructiveButton(
            string buttonText,
            string tooltip,
            string dialogTitle,
            string dialogMessage,
            params GUILayoutOption[] options)
        {
            Color oldColor = GUI.backgroundColor;
            GUI.backgroundColor = ColorDelete;

            bool execute = false;

            if (GUILayout.Button(new GUIContent(buttonText, tooltip), GetActionButtonStyle(), options))
            {
                if (string.IsNullOrEmpty(dialogTitle) ||
                    EditorUtility.DisplayDialog(dialogTitle, dialogMessage, "Yes, Proceed", "Cancel"))
                {
                    execute = true;
                }
            }

            GUI.backgroundColor = oldColor;
            return execute;
        }

        public static bool DrawDeleteLastGenerationButton(int count)
        {
            return DrawDestructiveButton(
                "Delete Last Generation (" + count + " files)",
                "Permanently deletes the files generated by the last run. This bypasses Unity Undo.",
                "Delete Last Generation",
                "Are you sure you want to permanently delete the files generated by the last run? This bypasses Unity Undo.",
                GUILayout.Height(36)
            );
        }

        public static void DrawPromotionalFooter()
        {
            GUILayout.Space(15);

            bool isProSkin = EditorGUIUtility.isProSkin;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };

            titleStyle.normal.textColor = isProSkin
                ? new Color(0.6f, 0.8f, 1f)
                : new Color(0.1f, 0.3f, 0.5f);

            GUIStyle descStyle = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                fontSize = 11
            };

            descStyle.normal.textColor = isProSkin
                ? new Color(0.8f, 0.8f, 0.8f)
                : new Color(0.2f, 0.2f, 0.2f);

            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("Need more texture workflow tools?", titleStyle);
            EditorGUILayout.Space(2);
            EditorGUILayout.LabelField(
                "Check out our other developer utilities on the Unity Asset Store.",
                descStyle
            );
            EditorGUILayout.Space(5);

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            Color oldColor = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.15f, 0.55f, 1.0f);

            if (GUILayout.Button(
                    "Visit Veridian Publisher Page",
                    new GUIStyle(GUI.skin.button)
                    {
                        fontStyle = FontStyle.Bold,
                        fontSize = 12
                    },
                    GUILayout.Height(30),
                    GUILayout.Width(250)))
            {
                Application.OpenURL("https://assetstore.unity.com/publishers/120204");
            }

            GUI.backgroundColor = oldColor;

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
            GUILayout.Space(5);
        }

        public static string BrowseForOutputDirectory(string currentPath)
        {
            string normalizedCurrent = NormalizeProjectAssetFolderPath(currentPath, DefaultGeneratedPath);
            string absoluteCurrent = AssetPathToAbsolutePath(normalizedCurrent);

            string path = EditorUtility.OpenFolderPanel("Select Output Directory", absoluteCurrent, "");

            if (string.IsNullOrEmpty(path))
            {
                return currentPath;
            }

            if (TryNormalizeProjectAssetPath(path, out string normalizedPath))
            {
                return NormalizeProjectAssetFolderPath(normalizedPath, DefaultGeneratedPath);
            }

            EditorUtility.DisplayDialog(
                "Invalid Directory",
                "The output directory must be inside the current project's Assets folder.",
                "OK"
            );

            return currentPath;
        }

        public static string SanitizeFileName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "";
            }

            char[] invalidChars = Path.GetInvalidFileNameChars();

            string clean = new string(
                name.Where(c => !invalidChars.Contains(c) && c != '\\' && c != '/').ToArray()
            );

            return clean.Trim();
        }

        public static bool TryNormalizeProjectAssetPath(string inputPath, out string normalizedPath)
        {
            normalizedPath = null;

            if (string.IsNullOrWhiteSpace(inputPath))
            {
                return false;
            }

            string path = inputPath.Trim().Replace("\\", "/");

            while (path.Contains("//"))
            {
                path = path.Replace("//", "/");
            }

            if (path.StartsWith("./", System.StringComparison.Ordinal))
            {
                path = path.Substring(2);
            }

            string dataPath = Application.dataPath.Replace("\\", "/").TrimEnd('/');
            string projectRoot = Path.GetDirectoryName(dataPath);

            if (string.IsNullOrEmpty(projectRoot))
            {
                return false;
            }

            projectRoot = projectRoot.Replace("\\", "/").TrimEnd('/');

            try
            {
                string absoluteCandidate;

                if (Path.IsPathRooted(path))
                {
                    absoluteCandidate = Path.GetFullPath(path).Replace("\\", "/").TrimEnd('/');
                }
                else
                {
                    bool startsInAssets =
                        path.Equals("Assets", System.StringComparison.OrdinalIgnoreCase) ||
                        path.StartsWith("Assets/", System.StringComparison.OrdinalIgnoreCase);

                    if (!startsInAssets)
                    {
                        return false;
                    }

                    absoluteCandidate = Path.GetFullPath(Path.Combine(projectRoot, path))
                        .Replace("\\", "/")
                        .TrimEnd('/');
                }

                if (absoluteCandidate.Equals(dataPath, System.StringComparison.OrdinalIgnoreCase))
                {
                    normalizedPath = "Assets";
                    return true;
                }

                if (!absoluteCandidate.StartsWith(dataPath + "/", System.StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                normalizedPath = "Assets" + absoluteCandidate.Substring(dataPath.Length);
                normalizedPath = normalizedPath.Replace("\\", "/").TrimEnd('/');

                return !string.IsNullOrEmpty(normalizedPath);
            }
            catch
            {
                normalizedPath = null;
                return false;
            }
        }

        public static string NormalizeProjectAssetPath(string inputPath, string fallbackPath)
        {
            if (TryNormalizeProjectAssetPath(inputPath, out string normalizedPath))
            {
                return normalizedPath;
            }

            if (TryNormalizeProjectAssetPath(fallbackPath, out normalizedPath))
            {
                return normalizedPath;
            }

            return "Assets";
        }

        public static string NormalizeProjectAssetFolderPath(string inputPath, string fallbackPath)
        {
            string normalizedPath = NormalizeProjectAssetPath(inputPath, fallbackPath);

            while (normalizedPath.Length > "Assets".Length &&
                   normalizedPath.EndsWith("/", System.StringComparison.Ordinal))
            {
                normalizedPath = normalizedPath.Substring(0, normalizedPath.Length - 1);
            }

            return normalizedPath;
        }

        public static string AssetPathToAbsolutePath(string assetPath)
        {
            string normalizedPath = NormalizeProjectAssetPath(assetPath, "Assets");
            string projectRoot = Path.GetDirectoryName(Application.dataPath);

            if (string.IsNullOrEmpty(projectRoot))
            {
                return normalizedPath;
            }

            return Path.GetFullPath(Path.Combine(projectRoot, normalizedPath)).Replace("\\", "/");
        }

        public static bool EnsureAssetFolderExists(string folderPath)
        {
            return EnsureAssetFolderExists(folderPath, null);
        }

        public static bool EnsureAssetFolderExists(string folderPath, TextureMapGenGenerationHistory history)
        {
            string normalizedFolder = NormalizeProjectAssetFolderPath(folderPath, DefaultGeneratedPath);

            if (!normalizedFolder.Equals("Assets", System.StringComparison.OrdinalIgnoreCase) &&
                !normalizedFolder.StartsWith("Assets/", System.StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError("[Texture Map Gen] Invalid asset folder path: " + folderPath);
                return false;
            }

            if (AssetDatabase.IsValidFolder(normalizedFolder))
            {
                return true;
            }

            string[] parts = normalizedFolder.Split('/');

            if (parts.Length == 0 || !parts[0].Equals("Assets", System.StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError("[Texture Map Gen] Folder must be inside Assets: " + folderPath);
                return false;
            }

            string current = "Assets";

            for (int i = 1; i < parts.Length; i++)
            {
                string folderName = parts[i];

                if (string.IsNullOrWhiteSpace(folderName))
                {
                    Debug.LogError("[Texture Map Gen] Invalid folder segment in path: " + folderPath);
                    return false;
                }

                string next = current + "/" + folderName;

                if (!AssetDatabase.IsValidFolder(next))
                {
                    string guid = AssetDatabase.CreateFolder(current, folderName);

                    if (string.IsNullOrEmpty(guid))
                    {
                        Debug.LogError("[Texture Map Gen] Failed to create folder: " + next);
                        return false;
                    }

                    history?.RecordFolder(next);
                }

                current = next;
            }

            return AssetDatabase.IsValidFolder(normalizedFolder);
        }
        public static bool EnforceTextureImportSettings(string path, bool isNormalMap, bool isSRGB)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            if (!TryNormalizeProjectAssetPath(path, out string normalizedPath))
            {
                Debug.LogWarning("[Texture Map Gen] Cannot enforce texture import settings outside Assets/: " + path);
                return false;
            }

            AssetDatabase.ImportAsset(normalizedPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(normalizedPath) as TextureImporter;

            if (importer == null)
            {
                AssetDatabase.Refresh();
                importer = AssetImporter.GetAtPath(normalizedPath) as TextureImporter;
            }

            if (importer == null)
            {
                Debug.LogWarning("[Texture Map Gen] TextureImporter was not available for generated asset: " + normalizedPath);
                return false;
            }

            bool needsReimport = false;

            TextureImporterType targetType = isNormalMap
                ? TextureImporterType.NormalMap
                : TextureImporterType.Default;

            if (importer.textureType != targetType)
            {
                importer.textureType = targetType;
                needsReimport = true;
            }

            if (isNormalMap)
            {
                isSRGB = false;

                if (importer.convertToNormalmap)
                {
                    importer.convertToNormalmap = false;
                    needsReimport = true;
                }
            }

            if (importer.sRGBTexture != isSRGB)
            {
                importer.sRGBTexture = isSRGB;
                needsReimport = true;
            }

            if (importer.wrapMode != TextureWrapMode.Repeat)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                needsReimport = true;
            }

            if (!importer.mipmapEnabled)
            {
                importer.mipmapEnabled = true;
                needsReimport = true;
            }

            if (needsReimport)
            {
                importer.SaveAndReimport();
            }

            return true;
        }
    }
}