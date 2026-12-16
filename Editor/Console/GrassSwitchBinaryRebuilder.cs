// Copyright (c) 2026 Brendo Otavio Carvalho de Matos. All rights reserved.

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GrassSystem.Consoles;

namespace GrassSystem.Consoles.Editor
{
    public static class GrassSwitchBinaryRebuilder
    {
        private const string ProgressTitle = "Rebuild Switch Binaries";

        [MenuItem("Tools/Grass System/Rebuild Switch Binaries (All)")]
        public static void RebuildAll()
        {
            try
            {
                Rebuild();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.UnloadUnusedAssetsImmediate();
            }
        }

        private static void Rebuild()
        {
            string[] dataAssetGuids = AssetDatabase.FindAssets("t:GrassDataConsoleAsset");
            var assetPathToBinary = new Dictionary<string, TextAsset>(dataAssetGuids.Length);
            int binariesWritten = 0;

            for (int i = 0; i < dataAssetGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(dataAssetGuids[i]);
                EditorUtility.DisplayProgressBar(ProgressTitle, path, (float)i / dataAssetGuids.Length);
                GrassDataConsoleAsset asset = AssetDatabase.LoadAssetAtPath<GrassDataConsoleAsset>(path);
                if (asset == null) continue;

                TextAsset binary = GrassConsoleDataBakeService.WriteSwitchBinary(asset);
                if (binary != null)
                {
                    assetPathToBinary[path] = binary;
                    binariesWritten++;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab");
            int prefabsReferencing = 0;
            int prefabsUpdated = 0;
            int renderersWired = 0;

            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                if ((i & 127) == 0)
                    EditorUtility.DisplayProgressBar(ProgressTitle, "Scanning prefabs", (float)i / prefabGuids.Length);
                string[] deps = AssetDatabase.GetDependencies(prefabPath, false);

                bool referencesConsoleData = false;
                for (int d = 0; d < deps.Length; d++)
                {
                    if (assetPathToBinary.ContainsKey(deps[d]))
                    {
                        referencesConsoleData = true;
                        break;
                    }
                }

                if (!referencesConsoleData)
                    continue;

                prefabsReferencing++;

                GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    GrassRendererConsole[] renderers = root.GetComponentsInChildren<GrassRendererConsole>(true);
                    bool changed = false;

                    for (int r = 0; r < renderers.Length; r++)
                    {
                        GrassRendererConsole renderer = renderers[r];
                        if (renderer == null || renderer.dataAsset == null) continue;

                        string rendererAssetPath = AssetDatabase.GetAssetPath(renderer.dataAsset);
                        if (!assetPathToBinary.TryGetValue(rendererAssetPath, out TextAsset binary))
                            continue;

                        if (renderer.switchData != binary)
                        {
                            renderer.switchData = binary;
                            changed = true;
                            renderersWired++;
                        }
                    }

                    if (changed)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                        prefabsUpdated++;
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            var referencingScenes = new List<string>();
            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            for (int i = 0; i < buildScenes.Length; i++)
            {
                EditorBuildSettingsScene buildScene = buildScenes[i];
                if (string.IsNullOrEmpty(buildScene.path)) continue;
                EditorUtility.DisplayProgressBar(ProgressTitle, buildScene.path, (float)i / buildScenes.Length);

                string[] sceneDeps = AssetDatabase.GetDependencies(buildScene.path, false);
                bool referencesConsoleData = false;
                for (int d = 0; d < sceneDeps.Length; d++)
                {
                    if (assetPathToBinary.ContainsKey(sceneDeps[d]))
                    {
                        referencesConsoleData = true;
                        break;
                    }
                }

                if (referencesConsoleData)
                    referencingScenes.Add(buildScene.path);
            }

            string scenesSummary = referencingScenes.Count > 0 ? string.Join(", ", referencingScenes) : "none";

            Debug.Log(
                $"GrassSwitchBinaryRebuilder: {binariesWritten} switch binary(ies) up to date from {dataAssetGuids.Length} data asset(s) found. " +
                $"{prefabsReferencing} prefab(s) reference them directly, {prefabsUpdated} updated, {renderersWired} renderer(s) wired. " +
                $"{referencingScenes.Count} build-settings scene(s) reference these data assets directly and need switchData wired by hand: {scenesSummary}.");
        }
    }
}
