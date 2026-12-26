// ============================================================================
// TerrainAutoTextureTab.cs — 1-Click Procedural Terrain Auto-Texturer Tab
// Pinwheel Studios | Editor-Only Tool (Never Ships in Builds)
// Uses Height + Slope + 3x3 Curvature (Gullies/Ridges) + Multi-Octave FBM Noise
// ============================================================================
using UnityEditor;
using UnityEngine;

namespace Pinwheel.EditorTools
{
    [System.Serializable]
    public sealed class TerrainAutoTextureTab : ITerrainStudioTab
    {
        [SerializeField] private bool protectRoads = true;
        [SerializeField] private int legacyRoad = -1;
        private enum BiomePreset
        {
            PitValleyHighlands,
            RockyCrag,
            DarkDampForest
        }

        [Header("Layer Role Mapping")]
        [SerializeField] private int baseGrassIndex = 0;
        [SerializeField] private int biomePatchIndex = 1;
        [SerializeField] private int cliffRockIndex = 2;
        [SerializeField] private int valleyGullyIndex = 3;
        [SerializeField] private int highPeakIndex = -1; // -1 = None

        [Header("Height & Slope Rules")]
        [SerializeField, Range(0f, 1f)] private float valleyMaxHeight01 = 0.28f;
        [SerializeField, Range(0f, 1f)] private float heightNoiseAmount = 0.14f;
        [SerializeField, Range(5f, 70f)] private float rockStartSlopeDeg = 24f;
        [SerializeField, Range(10f, 85f)] private float rockFullSlopeDeg = 40f;
        [SerializeField, Range(0f, 20f)] private float slopeNoiseDegrees = 7f;
        [SerializeField, Range(0.4f, 1f)] private float highPeakStartHeight01 = 0.78f;

        [Header("Curvature (Gullies & Ridges)")]
        [SerializeField, Range(0f, 2f)] private float gullyConcavityStrength = 0.65f;
        [SerializeField, Range(0f, 2f)] private float ridgeConvexityStrength = 0.55f;

        [Header("Organic FBM Variation")]
        [SerializeField, Range(0.002f, 0.08f)] private float macroNoiseScale = 0.012f;
        [SerializeField, Range(0.01f, 0.2f)] private float detailNoiseScale = 0.055f;
        [SerializeField, Range(0f, 1f)] private float patchCoverage = 0.42f;
        [SerializeField, Range(1f, 4f)] private float blendSharpness = 1.8f;
        [SerializeField] private float noiseSeed = 13.7f;

        [SerializeField] private bool showAdvanced = false;

        public string TabName => "Auto-Texture";

        public void OnEnable(Terrain terrain)
        {
        }

        public void OnDisable()
        {
        }

        public void OnSceneGUI(Terrain terrain, SceneView sceneView, EditorWindow host)
        {
        }

        public void OnGUI(Terrain terrain, EditorWindow host, ref string status)
        {
            TerrainData data = terrain.terrainData;
            int layerCount = data.terrainLayers != null ? data.terrainLayers.Length : 0;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("1-Click Presets", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Pit Valley Highlands", GUILayout.Height(24f)))
                        ApplyPreset(BiomePreset.PitValleyHighlands, host, ref status);
                    if (GUILayout.Button("Rocky Crag", GUILayout.Height(24f)))
                        ApplyPreset(BiomePreset.RockyCrag, host, ref status);
                    if (GUILayout.Button("Dark Damp Forest", GUILayout.Height(24f)))
                        ApplyPreset(BiomePreset.DarkDampForest, host, ref status);
                }
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Road protection", EditorStyles.boldLabel);
            protectRoads = EditorGUILayout.Toggle("Preserve road strokes", protectRoads);
            var roads = RoadPaint.Load(data);
            EditorGUILayout.LabelField($"Saved masks: {roads.Count}");
            if (layerCount > 0 && !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(data)))
            {
                DrawLayerPopup("Existing road layer", ref legacyRoad, data.terrainLayers, true);
                EditorGUILayout.HelpBox("Capture once for older roads on a dedicated layer. This includes every painted use of that layer. Clear masks before intentionally removing roads.", MessageType.Info);
                using (new EditorGUI.DisabledScope(legacyRoad < 0 || legacyRoad >= layerCount))
                    if (GUILayout.Button("Capture existing road layer"))
                        RoadPaint.Capture(data, legacyRoad);
                if (roads.Count > 0 && GUILayout.Button("Clear saved masks (keep paint)") &&
                    EditorUtility.DisplayDialog("Clear road protection?", "The next auto texture can overwrite these roads.", "Clear", "Cancel"))
                    foreach (var road in roads) Undo.DestroyObjectImmediate(road);
            }
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.95f, 0.78f, 0.42f);
            if (GUILayout.Button("1-Click Setup Highland Layers + Auto-Texture", GUILayout.Height(36f)))
            {
                Undo.IncrementCurrentGroup();
                Undo.SetCurrentGroupName("Setup Highland Layers & Auto-Texture");
                RoadPaint.RecordUndo(data);
                if (LoadOptimalHighlandLayers(terrain, data, ref status))
                    ApplyAutoTexture(terrain, data, ref status);
                Undo.CollapseUndoOperations(Undo.GetCurrentGroup());
            }
            GUI.backgroundColor = new Color(0.55f, 0.85f, 0.58f);
            using (new EditorGUI.DisabledScope(layerCount == 0))
            {
                if (GUILayout.Button("Auto-Texture Current Layers", GUILayout.Height(28f)))
                    ApplyAutoTexture(terrain, data, ref status);
            }
            GUI.backgroundColor = prevBg;

            if (layerCount > 4)
            {
                EditorGUILayout.HelpBox(
                    $"This Terrain has {layerCount} layers. Extra road layers can require another terrain pass. Reuse a biome layer for new strokes to stay within four layers.",
                    MessageType.Info);
            }

            EditorGUILayout.Space(8f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Layer Mapping", EditorStyles.boldLabel);
                if (layerCount == 0)
                {
                    EditorGUILayout.HelpBox("No TerrainLayers assigned yet. Click '1-Click Setup Highland Layers + Auto-Texture' above.", MessageType.Info);
                }
                else
                {
                    DrawLayerPopup("Base Grass", ref baseGrassIndex, data.terrainLayers, false);
                    DrawLayerPopup("Biome Patch (Heather/Soil)", ref biomePatchIndex, data.terrainLayers, true);
                    DrawLayerPopup("Cliff & Ridge Rock", ref cliffRockIndex, data.terrainLayers, false);
                    DrawLayerPopup("Valley & Gully (Mud/Pebbles)", ref valleyGullyIndex, data.terrainLayers, true);
                    DrawLayerPopup("High Peak (Optional)", ref highPeakIndex, data.terrainLayers, true);
                }

                EditorGUILayout.Space(2f);
                if (GUILayout.Button("Load Optimal 4 Highland Layers Only"))
                    LoadOptimalHighlandLayers(terrain, data, ref status);
            }

            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Quick Tuning", EditorStyles.boldLabel);
                rockStartSlopeDeg = EditorGUILayout.Slider("Rock Start Slope (°)", rockStartSlopeDeg, 5f, 70f);
                rockFullSlopeDeg = EditorGUILayout.Slider("Rock Full Slope (°)", Mathf.Max(rockStartSlopeDeg + 2f, rockFullSlopeDeg), 10f, 85f);
                valleyMaxHeight01 = EditorGUILayout.Slider("Valley Floor Height (0–1)", valleyMaxHeight01, 0f, 1f);
                patchCoverage = EditorGUILayout.Slider("Patch Variation", patchCoverage, 0f, 1f);
                blendSharpness = EditorGUILayout.Slider("Blend Crispness", blendSharpness, 1f, 4f);
                noiseSeed = EditorGUILayout.FloatField("Variation Seed", noiseSeed);
            }

            showAdvanced = EditorGUILayout.Foldout(showAdvanced, "Advanced Noise & Curvature", true);
            if (showAdvanced)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    heightNoiseAmount = EditorGUILayout.Slider("Height Edge Breakup", heightNoiseAmount, 0f, 0.35f);
                    slopeNoiseDegrees = EditorGUILayout.Slider("Slope Edge Breakup (°)", slopeNoiseDegrees, 0f, 20f);
                    gullyConcavityStrength = EditorGUILayout.Slider("Gully Mud Strength", gullyConcavityStrength, 0f, 2f);
                    ridgeConvexityStrength = EditorGUILayout.Slider("Ridge Rock Strength", ridgeConvexityStrength, 0f, 2f);
                    macroNoiseScale = EditorGUILayout.Slider("Macro Noise Scale", macroNoiseScale, 0.002f, 0.08f);
                    detailNoiseScale = EditorGUILayout.Slider("Detail Noise Scale", detailNoiseScale, 0.01f, 0.2f);
                    if (highPeakIndex >= 0)
                        highPeakStartHeight01 = EditorGUILayout.Slider("High Peak Start (0–1)", highPeakStartHeight01, 0.4f, 1f);
                }
            }
        }

        private static void DrawLayerPopup(string label, ref int index, TerrainLayer[] layers, bool allowNone)
        {
            int offset = allowNone ? 1 : 0;
            string[] options = new string[layers.Length + offset];
            if (allowNone)
                options[0] = "None";

            for (int i = 0; i < layers.Length; i++)
                options[i + offset] = layers[i] != null ? $"{i}: {layers[i].name}" : $"{i}: (Empty)";

            int current = allowNone ? Mathf.Clamp(index + 1, 0, options.Length - 1) : Mathf.Clamp(index, 0, options.Length - 1);
            int picked = EditorGUILayout.Popup(label, current, options);
            index = allowNone ? picked - 1 : picked;
        }

        private void ApplyPreset(BiomePreset preset, EditorWindow host, ref string status)
        {
            switch (preset)
            {
                case BiomePreset.PitValleyHighlands:
                    valleyMaxHeight01 = 0.28f;
                    heightNoiseAmount = 0.14f;
                    rockStartSlopeDeg = 24f;
                    rockFullSlopeDeg = 40f;
                    slopeNoiseDegrees = 7f;
                    gullyConcavityStrength = 0.65f;
                    ridgeConvexityStrength = 0.55f;
                    macroNoiseScale = 0.012f;
                    detailNoiseScale = 0.055f;
                    patchCoverage = 0.42f;
                    blendSharpness = 1.8f;
                    break;

                case BiomePreset.RockyCrag:
                    valleyMaxHeight01 = 0.22f;
                    heightNoiseAmount = 0.12f;
                    rockStartSlopeDeg = 19f;
                    rockFullSlopeDeg = 33f;
                    slopeNoiseDegrees = 6f;
                    gullyConcavityStrength = 0.45f;
                    ridgeConvexityStrength = 0.95f;
                    macroNoiseScale = 0.016f;
                    detailNoiseScale = 0.065f;
                    patchCoverage = 0.28f;
                    blendSharpness = 2.2f;
                    break;

                case BiomePreset.DarkDampForest:
                    valleyMaxHeight01 = 0.36f;
                    heightNoiseAmount = 0.16f;
                    rockStartSlopeDeg = 28f;
                    rockFullSlopeDeg = 44f;
                    slopeNoiseDegrees = 8f;
                    gullyConcavityStrength = 0.90f;
                    ridgeConvexityStrength = 0.45f;
                    macroNoiseScale = 0.010f;
                    detailNoiseScale = 0.048f;
                    patchCoverage = 0.34f;
                    blendSharpness = 1.6f;
                    break;
            }
            status = $"Loaded Auto-Texture preset: {preset}";
            host.Repaint();
        }

        private bool LoadOptimalHighlandLayers(Terrain terrain, TerrainData data, ref string status)
        {
            TerrainLayer grass = FindTerrainLayer("Grass_Moss_TerrainLayer", "Grass_A_TerrainLayer", "Terrain_Layer_Grass");
            TerrainLayer patch = FindTerrainLayer("Heather_TerrainLayer", "Soil_Rocks_TerrainLayer", "Grass_Dry_TerrainLayer");
            TerrainLayer rock = FindTerrainLayer("Rock_TerrainLayer", "Terrain_Layer_Rock", "Layer Cliff");
            TerrainLayer valley = FindTerrainLayer("Muddy_TerrainLayer", "Pebbles_C_TerrainLayer", "Grass_Soil_TerrainLayer");

            if (grass == null || rock == null)
            {
                status = "Could not find Grass_Moss_TerrainLayer / Rock_TerrainLayer in Assets.";
                Debug.LogWarning("[Pinwheel Terrain Studio] " + status);
                return false;
            }

            // Build a clean 4-layer palette so Unity 6 URP renders in 1 single Base Pass with full Height-Based Blend
            var list = new System.Collections.Generic.List<TerrainLayer>(4) { grass };
            baseGrassIndex = 0;

            if (patch != null)
            {
                biomePatchIndex = list.Count;
                list.Add(patch);
            }
            else
            {
                biomePatchIndex = -1;
            }

            cliffRockIndex = list.Count;
            list.Add(rock);

            if (valley != null)
            {
                valleyGullyIndex = list.Count;
                list.Add(valley);
            }
            else
            {
                valleyGullyIndex = -1;
            }

            highPeakIndex = -1;

            Undo.RegisterCompleteObjectUndo(data, "Assign Highland Terrain Layers");
            if (protectRoads)
                foreach (var mask in RoadPaint.Load(data))
                {
                    var layer = RoadPaint.Layer(mask);
                    if (layer && !list.Contains(layer)) list.Add(layer);
                }
            data.terrainLayers = list.ToArray();
            EditorUtility.SetDirty(data);

            status = $"Assigned {list.Count} highland layers to {terrain.name}.";
            return true;
        }

        private static TerrainLayer FindTerrainLayer(params string[] preferredNames)
        {
            string[] guids = AssetDatabase.FindAssets("t:TerrainLayer");
            for (int n = 0; n < preferredNames.Length; n++)
            {
                string target = preferredNames[n];
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
                    if (layer != null && layer.name == target)
                        return layer;
                }
            }
            return null;
        }

        private void ApplyAutoTexture(Terrain terrain, TerrainData data, ref string status)
        {
            int layerCount = data.alphamapLayers;
            if (layerCount == 0)
            {
                status = "No terrain layers available to paint.";
                return;
            }

            int grassIdx = Mathf.Clamp(baseGrassIndex, 0, layerCount - 1);
            int rockIdx = Mathf.Clamp(cliffRockIndex, 0, layerCount - 1);
            int patchIdx = (biomePatchIndex >= 0 && biomePatchIndex < layerCount) ? biomePatchIndex : -1;
            int valleyIdx = (valleyGullyIndex >= 0 && valleyGullyIndex < layerCount) ? valleyGullyIndex : -1;
            int peakIdx = (highPeakIndex >= 0 && highPeakIndex < layerCount) ? highPeakIndex : -1;

            int hmRes = data.heightmapResolution;
            float[,] hm = data.GetHeights(0, 0, hmRes, hmRes);

            // Auto-calibrate against the terrain's REAL min/max elevation so height rules work on any map
            float minH = float.MaxValue;
            float maxH = float.MinValue;
            for (int y = 0; y < hmRes; y++)
            {
                for (int x = 0; x < hmRes; x++)
                {
                    float h = hm[y, x];
                    if (h < minH) minH = h;
                    if (h > maxH) maxH = h;
                }
            }
            float hSpan = Mathf.Max(0.0001f, maxH - minH);

            int alphaW = data.alphamapWidth;
            int alphaH = data.alphamapHeight;
            Vector3 tSize = data.size;
            Vector3 tPos = terrain.transform.position;

            float stepX = tSize.x / Mathf.Max(1, hmRes - 1);
            float stepZ = tSize.z / Mathf.Max(1, hmRes - 1);
            float curScale = tSize.y / Mathf.Max(0.01f, (stepX + stepZ) * 0.5f);

            float[,,] alpha = new float[alphaH, alphaW, layerCount];
            float[] weights = new float[layerCount];

            int lastHm = hmRes - 1;
            float rockRangeStart = rockStartSlopeDeg;
            float rockRangeEnd = Mathf.Max(rockStartSlopeDeg + 1f, rockFullSlopeDeg);

            for (int ay = 0; ay < alphaH; ay++)
            {
                float normY = alphaH > 1 ? ay / (float)(alphaH - 1) : 0f;
                float worldZ = tPos.z + normY * tSize.z;
                int hy = Mathf.Clamp(Mathf.RoundToInt(normY * lastHm), 0, lastHm);
                int hyD = Mathf.Max(0, hy - 1);
                int hyU = Mathf.Min(lastHm, hy + 1);

                for (int ax = 0; ax < alphaW; ax++)
                {
                    float normX = alphaW > 1 ? ax / (float)(alphaW - 1) : 0f;
                    float worldX = tPos.x + normX * tSize.x;
                    int hx = Mathf.Clamp(Mathf.RoundToInt(normX * lastHm), 0, lastHm);
                    int hxL = Mathf.Max(0, hx - 1);
                    int hxR = Mathf.Min(lastHm, hx + 1);

                    // Exact central-difference slope in degrees (matching Unity's [y, x] heightmap orientation)
                    float hC = hm[hy, hx];
                    float hL = hm[hy, hxL];
                    float hR = hm[hy, hxR];
                    float hD = hm[hyD, hx];
                    float hU = hm[hyU, hx];

                    float dX = (hR - hL) * tSize.y / Mathf.Max(0.0001f, (hxR - hxL) * stepX);
                    float dZ = (hU - hD) * tSize.y / Mathf.Max(0.0001f, (hyU - hyD) * stepZ);
                    Vector3 normal = new Vector3(-dX, 1f, -dZ).normalized;
                    float slopeDeg = Mathf.Acos(Mathf.Clamp(normal.y, 0f, 1f)) * Mathf.Rad2Deg;

                    // 3x3 discrete Laplacian curvature: positive = concave gully/pit, negative = convex ridge/crest
                    float avgNeighbors = (hL + hR + hD + hU) * 0.25f;
                    float curvature = Mathf.Clamp((avgNeighbors - hC) * curScale * 18f, -1f, 1f);
                    float concavity = Mathf.Max(0f, curvature);
                    float convexity = Mathf.Max(0f, -curvature);

                    // Multi-octave FBM noise breakup (eliminates horizontal stripes & repetitive patches)
                    float macroN = Fbm3(worldX * macroNoiseScale, worldZ * macroNoiseScale, noiseSeed);
                    float detailN = Fbm3(worldX * detailNoiseScale, worldZ * detailNoiseScale, noiseSeed + 41.9f);
                    float edgeN = (macroN * 0.6f + detailN * 0.4f) - 0.5f;

                    float h01 = (hC - minH) / hSpan;
                    float perturbedH = Mathf.Clamp01(h01 + edgeN * heightNoiseAmount * 2f);
                    float perturbedSlope = slopeDeg + edgeN * slopeNoiseDegrees * 2f;

                    // 1. Cliff & Ridge Rock (dominant on steep slopes + convex ridges)
                    float wRock = SmoothStep01(rockRangeStart, rockRangeEnd, perturbedSlope);
                    wRock = Mathf.Clamp01(wRock + convexity * ridgeConvexityStrength * Mathf.Lerp(0.35f, 1f, detailN));

                    float flatMask = 1f - wRock;

                    // 2. Valley Floor & Concave Gullies (low elevation + concave depressions on gentler slopes)
                    float wValley = 0f;
                    if (valleyIdx >= 0)
                    {
                        float lowZone = 1f - SmoothStep01(valleyMaxHeight01 * 0.35f, Mathf.Max(0.05f, valleyMaxHeight01), perturbedH);
                        float gullyZone = concavity * gullyConcavityStrength;
                        wValley = Mathf.Clamp01(Mathf.Max(lowZone * 0.85f, gullyZone) * flatMask * Mathf.Lerp(0.6f, 1.25f, detailN));
                    }

                    // 3. Optional High Peak layer
                    float wPeak = 0f;
                    if (peakIdx >= 0)
                    {
                        wPeak = SmoothStep01(highPeakStartHeight01 - 0.08f, highPeakStartHeight01 + 0.08f, perturbedH) * flatMask;
                    }

                    // 4. Biome Patch variation (Heather / Soil patches across grassy slopes)
                    float remainFlat = Mathf.Clamp01(flatMask - wValley * 0.75f - wPeak * 0.85f);
                    float wPatch = 0f;
                    if (patchIdx >= 0 && patchCoverage > 0.001f)
                    {
                        float patchSignal = macroN * 0.68f + detailN * 0.32f;
                        float threshold = Mathf.Lerp(0.88f, 0.22f, patchCoverage);
                        wPatch = SmoothStep01(threshold - 0.14f, threshold + 0.14f, patchSignal) * remainFlat;
                    }

                    // 5. Base Grass fills remaining flat area
                    float wGrass = Mathf.Max(0f, remainFlat - wPatch * 0.88f);

                    for (int l = 0; l < layerCount; l++)
                        weights[l] = 0f;

                    weights[grassIdx] += wGrass;
                    weights[rockIdx] += wRock;
                    if (patchIdx >= 0) weights[patchIdx] += wPatch;
                    if (valleyIdx >= 0) weights[valleyIdx] += wValley;
                    if (peakIdx >= 0) weights[peakIdx] += wPeak;

                    // Crispness sharpening + safe normalization to exactly 1.0
                    float sum = 0f;
                    for (int l = 0; l < layerCount; l++)
                    {
                        if (weights[l] > 0.0001f)
                        {
                            float sharpened = Mathf.Pow(weights[l], blendSharpness);
                            weights[l] = sharpened;
                            sum += sharpened;
                        }
                        else
                        {
                            weights[l] = 0f;
                        }
                    }

                    if (sum > 0.0001f)
                    {
                        float invSum = 1f / sum;
                        for (int l = 0; l < layerCount; l++)
                            alpha[ay, ax, l] = weights[l] * invSum;
                    }
                    else
                    {
                        alpha[ay, ax, grassIdx] = 1f;
                    }
                }
            }

            Undo.RegisterCompleteObjectUndo(data, "Auto-Texture Terrain");
            RoadPaint.RecordUndo(data);
            if (protectRoads) RoadPaint.Restore(data, alpha);
            data.SetAlphamaps(0, 0, alpha);
            EditorUtility.SetDirty(data);

            status = $"Auto-textured {terrain.name} ({alphaW}x{alphaH} splatmap, {layerCount} layers). Use Ctrl+Z to undo.";
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float Fbm3(float x, float z, float seed)
        {
            float n0 = Mathf.PerlinNoise(x + seed, z - seed);
            float n1 = Mathf.PerlinNoise(x * 2.07f - seed * 1.3f, z * 2.07f + seed * 0.7f);
            float n2 = Mathf.PerlinNoise(x * 4.19f + seed * 0.5f, z * 4.19f - seed * 1.7f);
            return n0 * 0.55f + n1 * 0.30f + n2 * 0.15f;
        }
    }
}
