// Copyright (c) 2026 Brendo Otavio Carvalho de Matos. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using GrassSystem;
using GrassSystem.Consoles;

namespace GrassSystem.Consoles.Editor
{
    public static class GrassConsoleDataBakeService
    {
        public static TextAsset Bake(List<GrassData> source, string sceneName, string originAssetPath, GrassDataConsoleAsset target)
        {
            var slim = new GrassDataConsole[source.Count];
            for (int i = 0; i < source.Count; i++)
            {
                GrassData g = source[i];
                slim[i] = new GrassDataConsole(g.position, g.widthHeight.x, g.widthHeight.y);
            }

            target.SaveData(slim, sceneName, originAssetPath);
            EditorUtility.SetDirty(target);
            AssetDatabase.SaveAssets();

            return WriteSwitchBinary(target);
        }

        public static byte[] SerializeGrassInstances(GrassDataConsole[] data)
        {
            if (data == null || data.Length == 0)
                return System.Array.Empty<byte>();

            return MemoryMarshal.AsBytes<GrassDataConsole>(data).ToArray();
        }

        public static TextAsset WriteSwitchBinary(GrassDataConsoleAsset target)
        {
            if (target == null)
                return null;

            string assetPath = AssetDatabase.GetAssetPath(target);
            if (string.IsNullOrEmpty(assetPath))
                return null;

            string bytesPath = Path.ChangeExtension(assetPath, ".bytes");
            byte[] bytes = SerializeGrassInstances(target.GrassInstances);

            if (File.Exists(bytesPath))
            {
                byte[] existing = File.ReadAllBytes(bytesPath);
                if (BytesEqual(existing, bytes))
                    return AssetDatabase.LoadAssetAtPath<TextAsset>(bytesPath);
            }

            File.WriteAllBytes(bytesPath, bytes);
            AssetDatabase.ImportAsset(bytesPath);
            return AssetDatabase.LoadAssetAtPath<TextAsset>(bytesPath);
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
                return false;

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                    return false;
            }

            return true;
        }
    }
}
