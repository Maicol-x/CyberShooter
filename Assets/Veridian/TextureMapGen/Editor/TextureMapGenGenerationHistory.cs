using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Veridian.TextureMapGen.Editor
{
    [System.Serializable]
    public class TextureMapGenGenerationHistory
    {
        public List<string> GeneratedAssetPaths = new List<string>();
        public List<string> CreatedFolderPaths = new List<string>();

        public bool HasHistory
        {
            get
            {
                return GeneratedAssetPaths.Count > 0 || CreatedFolderPaths.Count > 0;
            }
        }

        public void RecordAsset(string path)
        {
            if (!string.IsNullOrEmpty(path) && !GeneratedAssetPaths.Contains(path))
            {
                GeneratedAssetPaths.Add(path);
            }
        }

        public void RecordFolder(string path)
        {
            if (!string.IsNullOrEmpty(path) && !CreatedFolderPaths.Contains(path))
            {
                CreatedFolderPaths.Add(path);
            }
        }

        public void Clear()
        {
            GeneratedAssetPaths.Clear();
            CreatedFolderPaths.Clear();
        }

        public void DeleteLastGeneration()
        {
            if (!HasHistory)
            {
                return;
            }

            try
            {
                AssetDatabase.StartAssetEditing();

                for (int i = 0; i < GeneratedAssetPaths.Count; i++)
                {
                    string path = GeneratedAssetPaths[i];

                    if (!string.IsNullOrEmpty(path) &&
                        AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path) != null)
                    {
                        AssetDatabase.DeleteAsset(path);
                    }
                }

                List<string> sortedFolders = CreatedFolderPaths
                    .Where(p => !string.IsNullOrEmpty(p))
                    .OrderByDescending(p => p.Length)
                    .ToList();

                for (int i = 0; i < sortedFolders.Count; i++)
                {
                    string folder = sortedFolders[i];

                    if (!AssetDatabase.IsValidFolder(folder))
                    {
                        continue;
                    }

                    string absoluteFolder = TextureMapGenGUIUtility.AssetPathToAbsolutePath(folder);

                    if (!Directory.Exists(absoluteFolder))
                    {
                        continue;
                    }

                    string[] files = Directory.GetFiles(absoluteFolder);
                    string[] directories = Directory.GetDirectories(absoluteFolder);

                    if (files.Length == 0 && directories.Length == 0)
                    {
                        AssetDatabase.DeleteAsset(folder);
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh();
                Clear();
            }
        }
    }
}