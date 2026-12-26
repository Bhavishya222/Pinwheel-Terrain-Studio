using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Pinwheel.EditorTools
{
    // One linear 8-bit stroke mask per road material. Keep it with the TerrainData
    // so copying a map or changing the terrain layer order preserves its roads.
    internal static class RoadPaint
    {
        const string Prefix = "PinwheelRoad_";
        public static List<Texture2D> Load(TerrainData data)
        {
            var result = new List<Texture2D>();
            var path = AssetDatabase.GetAssetPath(data);
            if (!string.IsNullOrEmpty(path))
                foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (obj is Texture2D tex && tex.name.StartsWith(Prefix)) result.Add(tex);
            return result;
        }

        public static TerrainLayer Layer(Texture2D mask) =>
            AssetDatabase.LoadAssetAtPath<TerrainLayer>(AssetDatabase.GUIDToAssetPath(mask.name.Substring(Prefix.Length)));

        public static void RecordUndo(TerrainData data)
        {
            foreach (var tex in data.alphamapTextures)
                Undo.RegisterCompleteObjectUndo(tex, "Paint terrain");
        }

        static int Pixel(Texture2D t, int x, int y, int w, int h) =>
            (y * t.height / h) * t.width + x * t.width / w;

        public static void Capture(TerrainData data, int layer)
        {
            int w = data.alphamapWidth, h = data.alphamapHeight;
            var paint = data.GetAlphamaps(0, 0, w, h);
            var mask = new float[h,w];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) mask[y,x] = paint[y,x,layer];
            Remember(data, layer, mask, true);
        }

        public static void Remember(TerrainData data, int index, float[,] stroke, bool capture = false)
        {
            var layer = data.terrainLayers[index];
            var guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(layer));
            if (string.IsNullOrEmpty(guid) || !AssetDatabase.IsMainAsset(data))
            {
                Debug.LogWarning("Save TerrainData and the road layer as assets to enable road protection.");
                return;
            }
            int w = stroke.GetLength(1), h = stroke.GetLength(0);
            var masks = Load(data);
            if (!masks.Exists(m => Layer(m) == layer))
            {
                var tex = new Texture2D(w,h,TextureFormat.R8,false,true) { name = Prefix + guid };
                tex.LoadRawTextureData(new byte[w*h]);
                tex.Apply();
                AssetDatabase.AddObjectToAsset(tex, data);
                Undo.RegisterCreatedObjectUndo(tex, "Create road mask");
                masks.Add(tex);
            }
            foreach (var tex in masks)
            {
                bool same = Layer(tex) == layer;
                if (capture && !same) continue;
                Undo.RegisterCompleteObjectUndo(tex, "Save road paint");
                var old = tex.GetRawTextureData();
                var bytes = new byte[w*h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float value = old[Pixel(tex,x,y,w,h)];
                        float a = stroke[y,x];
                        bytes[y*w+x] = (byte)Mathf.RoundToInt(capture ? a*255 : Mathf.Lerp(value, same ? 255 : 0, a));
                    }
                if (tex.width != w || tex.height != h) tex.Reinitialize(w,h);
                tex.LoadRawTextureData(bytes);
                tex.Apply();
                EditorUtility.SetDirty(tex);
            }
            EditorUtility.SetDirty(data);
        }

        public static void Restore(TerrainData data, float[,,] paint)
        {
            var layers = data.terrainLayers;
            int h = paint.GetLength(0), w = paint.GetLength(1);
            float[,] total = null;
            foreach (var tex in Load(data))
            {
                var layer = Layer(tex);
                int slot = System.Array.IndexOf(layers,layer);
                if (!layer || slot < 0) continue;
                total ??= new float[h,w];
                var bytes = tex.GetRawTextureData();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float weight = bytes[Pixel(tex,x,y,w,h)] / 255f;
                        if (weight <= 0) continue;
                        // Accumulate contributions first, then subtract the covered biome share.
                        total[y,x] += weight;
                    }
            }
            if (total == null) return;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (total[y,x] > 0)
                        for (int l = 0; l < layers.Length; l++)
                            paint[y,x,l] *= Mathf.Max(0,1-total[y,x]);
            foreach (var tex in Load(data))
            {
                var layer = Layer(tex);
                int slot = System.Array.IndexOf(layers,layer);
                if (!layer || slot < 0) continue;
                var bytes = tex.GetRawTextureData();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        paint[y,x,slot] += bytes[Pixel(tex,x,y,w,h)] / (255f * Mathf.Max(1,total[y,x]));
            }
        }
    }
}
