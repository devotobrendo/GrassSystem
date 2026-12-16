// Copyright (c) 2026 Brendo Otavio Carvalho de Matos. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using GrassSystem.Consoles;

namespace GrassSystem.Consoles.Editor
{
    public class GrassSwitchDataStripper : IProcessSceneWithReport
    {
        public const string BypassEnvVar = "GRASS_SKIP_SWITCH_STRIP_GUARD";

        public int callbackOrder => -1;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null) return;

            Strip(scene, report.summary.platform);
        }

        public static void Strip(Scene scene, BuildTarget target)
        {
            GameObject[] roots = scene.GetRootGameObjects();

            if (target != BuildTarget.Switch)
            {
                for (int i = 0; i < roots.Length; i++)
                {
                    GrassRendererConsole[] renderers = roots[i].GetComponentsInChildren<GrassRendererConsole>(true);
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        if (renderers[r] != null)
                            renderers[r].switchData = null;
                    }
                }
                return;
            }

            var violations = new List<GrassRendererConsole>();

            for (int i = 0; i < roots.Length; i++)
            {
                GrassRendererConsole[] renderers = roots[i].GetComponentsInChildren<GrassRendererConsole>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    GrassRendererConsole renderer = renderers[r];
                    if (renderer == null) continue;

                    if (renderer.switchData == null)
                    {
                        if (renderer.dataAsset != null && renderer.dataAsset.InstanceCount > 0)
                            violations.Add(renderer);
                        continue;
                    }

                    if (IsSwitchDataValid(renderer.switchData, renderer.dataAsset))
                        renderer.dataAsset = null;
                    else
                        violations.Add(renderer);
                }
            }

            if (violations.Count == 0) return;

            var paths = new List<string>(violations.Count);
            for (int i = 0; i < violations.Count; i++)
                paths.Add(BuildHierarchyPath(violations[i].transform));

            string message =
                $"GrassSwitchDataStripper: scene \"{scene.name}\" ships {violations.Count} grass renderer(s) whose Switch binary is missing, invalid or out of date with dataAsset - " +
                string.Join("; ", paths) + ". " +
                $"Run Tools/Grass System/Rebuild Switch Binaries (All) to generate/wire the .bytes companion, or set {BypassEnvVar}=1 to bypass (ships the managed array instead and keeps the GC growth this tool exists to remove).";

            if (Environment.GetEnvironmentVariable(BypassEnvVar) == "1")
            {
                for (int i = 0; i < violations.Count; i++)
                    violations[i].switchData = null;
                Debug.LogWarning(message);
                return;
            }

            throw new BuildFailedException(message);
        }

        private static bool IsSwitchDataValid(TextAsset switchData, GrassDataConsoleAsset dataAsset)
        {
            if (switchData == null)
                return false;

            long size = switchData.dataSize;
            if (size <= 0 || size % GrassDataConsole.Stride != 0)
                return false;

            if (dataAsset == null)
                return true;

            GrassDataConsole[] source = dataAsset.GrassInstances;
            if (source == null || size != (long)source.Length * GrassDataConsole.Stride)
                return false;

            return MemoryMarshal.AsBytes<GrassDataConsole>(source).SequenceEqual(new ReadOnlySpan<byte>(switchData.bytes));
        }

        private static string BuildHierarchyPath(Transform transform)
        {
            var parts = new List<string>();
            Transform current = transform;

            while (current != null)
            {
                parts.Add(current.name);
                current = current.parent;
            }

            parts.Reverse();

            var sb = new StringBuilder();
            for (int i = 0; i < parts.Count; i++)
            {
                if (i > 0) sb.Append('/');
                sb.Append(parts[i]);
            }

            return sb.ToString();
        }
    }
}
