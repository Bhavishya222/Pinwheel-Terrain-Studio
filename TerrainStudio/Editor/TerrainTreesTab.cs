// ============================================================================
// TerrainTreesTab.cs — 1-Click Organic Terrain Tree Auto-Placer Tab
// Pinwheel Studios | Editor-Only Tool (Never Ships in Builds)
// Slope • Height • Splatmap Mask • FBM Groves • Spatial Hash • Structure Avoid
// ============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Pinwheel.EditorTools
{
    [System.Serializable]
    public sealed class TerrainTreesTab : ITerrainStudioTab
    {
        private enum ForestPreset
        {
            PitValleyPineForest,
            SparseHighlandWoods,
            DenseDarkCanopy
        }

        [Header("Density & Spacing")]
        [SerializeField, Range(50, 8000)] private int targetTreeCount = 1800;
        [SerializeField, Range(1.5f, 20f)] private float minSpacing = 4.8f;
        [SerializeField] private int seed = 427;

        [Header("Slope & Elevation Rules")]
        [SerializeField, Range(5f, 65f)] private float maxSlopeDeg = 28f;
        [SerializeField, Range(0f, 1f)] private float minHeight01 = 0.04f;
        [SerializeField, Range(0f, 1f)] private float maxHeight01 = 0.92f;

        [Header("Organic Groves & Clearings")]
        [SerializeField, Range(0.004f, 0.08f)] private float groveNoiseScale = 0.018f;
        [SerializeField, Range(0f, 1f)] private float clearingStrength = 0.55f;

        [Header("Splatmap Layer Filtering")]
        [SerializeField] private bool onlyOnAllowedLayers = true;
        [SerializeField, Range(0.1f, 0.9f)] private float minAllowedLayerWeight = 0.45f;
        [SerializeField] private bool[] allowedLayers = System.Array.Empty<bool>();

        [Header("Structure & Keep-Out Clearance")]
        [SerializeField] private bool avoidColliders = true;
        [SerializeField, Range(0.5f, 15f)] private float colliderClearanceRadius = 4.5f;
        [SerializeField] private LayerMask obstacleLayers = ~0;
        [SerializeField] private Transform keepOutCenter;
        [SerializeField, Range(0f, 160f)] private float keepOutRadius = 40f;
        [SerializeField] private bool showKeepOutPreview = true;

        [Header("Tree Scale & Tint Variation")]
        [SerializeField, Range(0.4f, 2.0f)] private float minScale = 0.78f;
        [SerializeField, Range(0.5f, 2.5f)] private float maxScale = 1.32f;
        [SerializeField, Range(0f, 0.4f)] private float colorVariation = 0.14f;

        [SerializeField] private bool[] prototypeEnabled = System.Array.Empty<bool>();
        [SerializeField] private float[] prototypeWeights = System.Array.Empty<float>();

        private readonly Collider[] _overlapBuffer = new Collider[16];
        private TerrainData _cachedData;

        public string TabName => "Trees";

        public void OnEnable(Terrain terrain)
        {
            SyncArraySizes(terrain);
        }

        public void OnDisable()
        {
        }

        public void OnSceneGUI(Terrain terrain, SceneView sceneView, EditorWindow host)
        {
            if (!showKeepOutPreview || keepOutCenter == null || keepOutRadius <= 0.1f)
                return;

            Handles.color = new Color(1f, 0.30f, 0.25f, 0.90f);
            Handles.DrawWireDisc(keepOutCenter.position, Vector3.up, keepOutRadius);
            Handles.Label(keepOutCenter.position + Vector3.up * 2.5f, $"Tree Keep-Out ({keepOutRadius:F0}m)");
        }

        public void OnGUI(Terrain terrain, EditorWindow host, ref string status)
        {
            TerrainData data = terrain.terrainData;
            if (data != _cachedData)
                SyncArraySizes(terrain);

            int protoCount = data.treePrototypes != null ? data.treePrototypes.Length : 0;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("1-Click Presets", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Pit Valley Pines", GUILayout.Height(24f)))
                        ApplyPreset(ForestPreset.PitValleyPineForest, host, ref status);
                    if (GUILayout.Button("Sparse Highland", GUILayout.Height(24f)))
                        ApplyPreset(ForestPreset.SparseHighlandWoods, host, ref status);
                    if (GUILayout.Button("Dense Canopy", GUILayout.Height(24f)))
                        ApplyPreset(ForestPreset.DenseDarkCanopy, host, ref status);
                }
            }

            EditorGUILayout.Space(6f);
            using (new EditorGUI.DisabledScope(protoCount == 0))
            {
                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.95f, 0.78f, 0.42f);
                if (GUILayout.Button("1-Click Populate Forest (Replace)", GUILayout.Height(34f)))
                    PopulateTrees(terrain, data, false, ref status);

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUI.backgroundColor = new Color(0.55f, 0.85f, 0.58f);
                    if (GUILayout.Button("Add Trees (Keep Existing)", GUILayout.Height(26f)))
                        PopulateTrees(terrain, data, true, ref status);

                    GUI.backgroundColor = new Color(0.92f, 0.48f, 0.45f);
                    if (GUILayout.Button("Clear All Trees", GUILayout.Height(26f)))
                        ClearTrees(terrain, data, ref status);
                }
                GUI.backgroundColor = prevBg;
            }

            if (protoCount == 0)
            {
                EditorGUILayout.HelpBox(
                    "No Tree Prototypes found on this Terrain. Add at least one tree prefab under Terrain → Paint Trees → Edit Trees → Add Tree.",
                    MessageType.Warning);
            }

            EditorGUILayout.Space(8f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Density & Groves", EditorStyles.boldLabel);
                targetTreeCount = EditorGUILayout.IntSlider("Target Tree Count", targetTreeCount, 50, 8000);
                minSpacing = EditorGUILayout.Slider("Min Spacing (m)", minSpacing, 1.5f, 20f);
                clearingStrength = EditorGUILayout.Slider("Natural Clearings", clearingStrength, 0f, 1f);
                groveNoiseScale = EditorGUILayout.Slider("Grove Noise Scale", groveNoiseScale, 0.004f, 0.08f);
                seed = EditorGUILayout.IntField("Random Seed", seed);
            }

            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Slope & Elevation", EditorStyles.boldLabel);
                maxSlopeDeg = EditorGUILayout.Slider("Max Slope (°)", maxSlopeDeg, 5f, 65f);
                EditorGUILayout.MinMaxSlider($"Height Range ({minHeight01:F2} – {maxHeight01:F2})", ref minHeight01, ref maxHeight01, 0f, 1f);
                minScale = EditorGUILayout.Slider("Min Tree Scale", minScale, 0.4f, 2.0f);
                maxScale = EditorGUILayout.Slider("Max Tree Scale", Mathf.Max(minScale + 0.05f, maxScale), 0.5f, 2.5f);
                colorVariation = EditorGUILayout.Slider("Tint Variation", colorVariation, 0f, 0.4f);
            }

            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Structure & Castle Clearance", EditorStyles.boldLabel);
                avoidColliders = EditorGUILayout.Toggle("Avoid Colliders (Castles/Rocks)", avoidColliders);
                if (avoidColliders)
                {
                    EditorGUI.indentLevel++;
                    colliderClearanceRadius = EditorGUILayout.Slider("Clearance Radius (m)", colliderClearanceRadius, 0.5f, 15f);
                    obstacleLayers = LayerMaskField("Obstacle Layers", obstacleLayers);
                    EditorGUI.indentLevel--;
                }

                keepOutCenter = (Transform)EditorGUILayout.ObjectField("Keep-Out Center (Opt)", keepOutCenter, typeof(Transform), true);
                if (keepOutCenter != null)
                {
                    EditorGUI.indentLevel++;
                    keepOutRadius = EditorGUILayout.Slider("Keep-Out Radius (m)", keepOutRadius, 0f, 160f);
                    showKeepOutPreview = EditorGUILayout.Toggle("Show Red Keep-Out Ring", showKeepOutPreview);
                    EditorGUI.indentLevel--;
                }
            }

            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Splatmap Layer Filter", EditorStyles.boldLabel);
                onlyOnAllowedLayers = EditorGUILayout.Toggle("Only Grow on Allowed Layers", onlyOnAllowedLayers);
                if (onlyOnAllowedLayers && data.terrainLayers != null && data.terrainLayers.Length > 0)
                {
                    minAllowedLayerWeight = EditorGUILayout.Slider("Min Layer Weight", minAllowedLayerWeight, 0.1f, 0.9f);
                    EditorGUI.indentLevel++;
                    for (int i = 0; i < data.terrainLayers.Length && i < allowedLayers.Length; i++)
                    {
                        string name = data.terrainLayers[i] != null ? data.terrainLayers[i].name : $"(Empty {i})";
                        allowedLayers[i] = EditorGUILayout.Toggle($"{i}: {name}", allowedLayers[i]);
                    }
                    EditorGUI.indentLevel--;
                }
            }

            if (protoCount > 0)
            {
                EditorGUILayout.Space(6f);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField("Tree Prototypes & Weights", EditorStyles.boldLabel);
                    for (int i = 0; i < protoCount && i < prototypeEnabled.Length; i++)
                    {
                        var prefab = data.treePrototypes[i].prefab;
                        string label = prefab != null ? prefab.name : $"Prototype {i}";
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            prototypeEnabled[i] = EditorGUILayout.Toggle(prototypeEnabled[i], GUILayout.Width(18f));
                            EditorGUILayout.LabelField(label, GUILayout.Width(140f));
                            using (new EditorGUI.DisabledScope(!prototypeEnabled[i]))
                            {
                                prototypeWeights[i] = EditorGUILayout.Slider(prototypeWeights[i], 0.1f, 3f);
                            }
                        }
                    }
                }
            }
        }

        private static LayerMask LayerMaskField(string label, LayerMask selected)
        {
            var names = new List<string>(32);
            var numbers = new List<int>(32);
            for (int i = 0; i < 32; i++)
            {
                string layerName = LayerMask.LayerToName(i);
                if (!string.IsNullOrEmpty(layerName))
                {
                    names.Add(layerName);
                    numbers.Add(i);
                }
            }

            int maskWithoutEmpty = 0;
            for (int i = 0; i < numbers.Count; i++)
            {
                if (((1 << numbers[i]) & selected.value) != 0)
                    maskWithoutEmpty |= 1 << i;
            }

            maskWithoutEmpty = EditorGUILayout.MaskField(label, maskWithoutEmpty, names.ToArray());

            int mask = 0;
            for (int i = 0; i < numbers.Count; i++)
            {
                if ((maskWithoutEmpty & (1 << i)) != 0)
                    mask |= 1 << numbers[i];
            }

            selected.value = mask;
            return selected;
        }

        private void SyncArraySizes(Terrain terrain)
        {
            if (terrain == null || terrain.terrainData == null)
                return;

            TerrainData data = terrain.terrainData;
            _cachedData = data;

            // Sync allowed splatmap layers (auto-allow Grass/Heather/Soil, auto-block Rock/Cliff/Mud/Stone)
            int layerCount = data.terrainLayers != null ? data.terrainLayers.Length : 0;
            if (allowedLayers == null || allowedLayers.Length != layerCount)
            {
                allowedLayers = new bool[layerCount];
                for (int i = 0; i < layerCount; i++)
                {
                    string n = data.terrainLayers[i] != null ? data.terrainLayers[i].name.ToLowerInvariant() : string.Empty;
                    bool looksLikeRock = n.Contains("rock") || n.Contains("cliff") || n.Contains("stone") ||
                                         n.Contains("pebble") || n.Contains("mud") || n.Contains("sand") ||
                                         n.Contains("tidal") || n.Contains("snow") || n.Contains("scaled");
                    allowedLayers[i] = !looksLikeRock;
                }
            }

            // Sync tree prototype toggles & weights
            int protoCount = data.treePrototypes != null ? data.treePrototypes.Length : 0;
            if (prototypeEnabled == null || prototypeEnabled.Length != protoCount)
            {
                prototypeEnabled = new bool[protoCount];
                prototypeWeights = new float[protoCount];
                for (int i = 0; i < protoCount; i++)
                {
                    prototypeEnabled[i] = true;
                    prototypeWeights[i] = 1f;
                }
            }
        }

        private void ApplyPreset(ForestPreset preset, EditorWindow host, ref string status)
        {
            switch (preset)
            {
                case ForestPreset.PitValleyPineForest:
                    targetTreeCount = 1800;
                    minSpacing = 4.8f;
                    maxSlopeDeg = 28f;
                    minHeight01 = 0.04f;
                    maxHeight01 = 0.92f;
                    groveNoiseScale = 0.018f;
                    clearingStrength = 0.55f;
                    onlyOnAllowedLayers = true;
                    break;

                case ForestPreset.SparseHighlandWoods:
                    targetTreeCount = 850;
                    minSpacing = 8.0f;
                    maxSlopeDeg = 25f;
                    minHeight01 = 0.08f;
                    maxHeight01 = 0.85f;
                    groveNoiseScale = 0.014f;
                    clearingStrength = 0.65f;
                    onlyOnAllowedLayers = true;
                    break;

                case ForestPreset.DenseDarkCanopy:
                    targetTreeCount = 3000;
                    minSpacing = 3.6f;
                    maxSlopeDeg = 32f;
                    minHeight01 = 0.02f;
                    maxHeight01 = 0.96f;
                    groveNoiseScale = 0.022f;
                    clearingStrength = 0.35f;
                    onlyOnAllowedLayers = true;
                    break;
            }
            status = $"Loaded Trees preset: {preset}";
            host.Repaint();
        }

        private void ClearTrees(Terrain terrain, TerrainData data, ref string status)
        {
            Undo.RegisterCompleteObjectUndo(data, "Clear Terrain Trees");
            data.SetTreeInstances(System.Array.Empty<TreeInstance>(), true);
            terrain.Flush();
            EditorUtility.SetDirty(data);
            status = $"Cleared all trees on {terrain.name}. Use Ctrl+Z to undo.";
        }

        private void PopulateTrees(Terrain terrain, TerrainData data, bool keepExisting, ref string status)
        {
            SyncArraySizes(terrain);

            var activeProtos = new List<int>();
            var activeWeights = new List<float>();
            float weightSum = 0f;
            for (int i = 0; i < prototypeEnabled.Length; i++)
            {
                if (!prototypeEnabled[i] || data.treePrototypes[i].prefab == null)
                    continue;
                float w = Mathf.Max(0.05f, prototypeWeights[i]);
                activeProtos.Add(i);
                activeWeights.Add(w);
                weightSum += w;
            }

            if (activeProtos.Count == 0)
            {
                status = "Enable at least one valid tree prototype.";
                return;
            }

            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = data.size;
            int hmRes = data.heightmapResolution;
            float[,] hm = data.GetHeights(0, 0, hmRes, hmRes);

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

            bool useSplatFilter = onlyOnAllowedLayers && data.alphamapLayers > 0 && allowedLayers.Length == data.alphamapLayers;
            int alphaW = data.alphamapWidth;
            int alphaH = data.alphamapHeight;
            int alphaLayers = data.alphamapLayers;
            float[,,] alpha = useSplatFilter ? data.GetAlphamaps(0, 0, alphaW, alphaH) : null;

            TerrainCollider terrainCollider = terrain.GetComponent<TerrainCollider>();
            bool hasKeepOut = keepOutCenter != null && keepOutRadius > 0.1f;
            Vector3 keepOutPos = hasKeepOut ? keepOutCenter.position : Vector3.zero;
            float keepOutSq = keepOutRadius * keepOutRadius;

            float cellSize = Mathf.Max(1.0f, minSpacing);
            float minSpacingSq = minSpacing * minSpacing;
            var grid = new Dictionary<Vector2Int, List<Vector2>>(targetTreeCount);

            bool CheckAndAddSpacing(float wx, float wz)
            {
                int cx = Mathf.FloorToInt((wx - tPos.x) / cellSize);
                int cz = Mathf.FloorToInt((wz - tPos.z) / cellSize);
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        var key = new Vector2Int(cx + dx, cz + dz);
                        if (!grid.TryGetValue(key, out var list))
                            continue;
                        for (int i = 0; i < list.Count; i++)
                        {
                            float ddx = list[i].x - wx;
                            float ddz = list[i].y - wz;
                            if (ddx * ddx + ddz * ddz < minSpacingSq)
                                return false;
                        }
                    }
                }

                var home = new Vector2Int(cx, cz);
                if (!grid.TryGetValue(home, out var homeList))
                {
                    homeList = new List<Vector2>(2);
                    grid.Add(home, homeList);
                }
                homeList.Add(new Vector2(wx, wz));
                return true;
            }

            var results = new List<TreeInstance>(targetTreeCount + (keepExisting ? data.treeInstanceCount : 0));
            if (keepExisting && data.treeInstanceCount > 0)
            {
                TreeInstance[] existing = data.treeInstances;
                for (int i = 0; i < existing.Length; i++)
                {
                    results.Add(existing[i]);
                    float wx = tPos.x + existing[i].position.x * tSize.x;
                    float wz = tPos.z + existing[i].position.z * tSize.z;
                    CheckAndAddSpacing(wx, wz);
                }
            }

            var rng = new System.Random(seed);
            float noiseOffset = (float)rng.NextDouble() * 500f;
            int added = 0;
            int maxAttempts = targetTreeCount * 16;

            for (int attempt = 0; attempt < maxAttempts && added < targetTreeCount; attempt++)
            {
                float normX = (float)rng.NextDouble();
                float normZ = (float)rng.NextDouble();
                float worldX = tPos.x + normX * tSize.x;
                float worldZ = tPos.z + normZ * tSize.z;

                // Keep-out ring (e.g. Castle courtyard & crag peak)
                if (hasKeepOut)
                {
                    float kx = worldX - keepOutPos.x;
                    float kz = worldZ - keepOutPos.z;
                    if (kx * kx + kz * kz < keepOutSq)
                        continue;
                }

                // Slope check
                float slopeDeg = data.GetSteepness(normX, normZ);
                if (slopeDeg > maxSlopeDeg)
                    continue;

                // Auto-calibrated elevation range check
                float normH = data.GetInterpolatedHeight(normX, normZ) / Mathf.Max(0.01f, tSize.y);
                float h01 = (normH - minH) / hSpan;
                if (h01 < minHeight01 || h01 > maxHeight01)
                    continue;

                // Organic FBM groves & clearings
                if (clearingStrength > 0.01f)
                {
                    float n = Fbm3(worldX * groveNoiseScale, worldZ * groveNoiseScale, noiseOffset);
                    float keepProb = Mathf.Clamp01(Mathf.Lerp(1f, (n - 0.18f) * 1.45f, clearingStrength));
                    if (rng.NextDouble() > keepProb)
                        continue;
                }

                // Splatmap grass/biome mask (skip solid rock/mud/pebbles)
                if (useSplatFilter && alpha != null)
                {
                    int ax = Mathf.Clamp(Mathf.RoundToInt(normX * (alphaW - 1)), 0, alphaW - 1);
                    int ay = Mathf.Clamp(Mathf.RoundToInt(normZ * (alphaH - 1)), 0, alphaH - 1);
                    float allowedSum = 0f;
                    for (int l = 0; l < alphaLayers; l++)
                    {
                        if (allowedLayers[l])
                            allowedSum += alpha[ay, ax, l];
                    }
                    if (allowedSum < minAllowedLayerWeight)
                        continue;
                }

                // Automatic structure/castle/rock collider avoidance
                float worldY = tPos.y + data.GetInterpolatedHeight(normX, normZ);
                if (avoidColliders)
                {
                    int hits = Physics.OverlapSphereNonAlloc(
                        new Vector3(worldX, worldY + 1.5f, worldZ),
                        colliderClearanceRadius,
                        _overlapBuffer,
                        obstacleLayers,
                        QueryTriggerInteraction.Ignore);

                    bool blocked = false;
                    for (int h = 0; h < hits; h++)
                    {
                        Collider col = _overlapBuffer[h];
                        if (col != null && col != terrainCollider && !col.isTrigger)
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (blocked)
                        continue;
                }

                // O(1) minimum spacing check
                if (!CheckAndAddSpacing(worldX, worldZ))
                    continue;

                // Weighted random prototype selection
                float pick = (float)rng.NextDouble() * weightSum;
                int protoIdx = activeProtos[activeProtos.Count - 1];
                float acc = 0f;
                for (int i = 0; i < activeProtos.Count; i++)
                {
                    acc += activeWeights[i];
                    if (pick <= acc)
                    {
                        protoIdx = activeProtos[i];
                        break;
                    }
                }

                // Natural scale variation (slightly shorter near high/steep treeline edges)
                float edgeTaper = Mathf.Lerp(1f, 0.80f, Mathf.InverseLerp(maxSlopeDeg * 0.65f, maxSlopeDeg, slopeDeg));
                float scale = Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble()) * edgeTaper;
                float widthScale = scale * Mathf.Lerp(0.92f, 1.08f, (float)rng.NextDouble());

                byte shade = (byte)Mathf.RoundToInt(Mathf.Lerp(1f - colorVariation, 1f, (float)rng.NextDouble()) * 255f);
                Color32 tint = new Color32(shade, shade, shade, 255);

                results.Add(new TreeInstance
                {
                    position = new Vector3(normX, normH, normZ),
                    prototypeIndex = protoIdx,
                    widthScale = widthScale,
                    heightScale = scale,
                    rotation = (float)(rng.NextDouble() * Mathf.PI * 2.0),
                    color = tint,
                    lightmapColor = tint
                });
                added++;
            }

            Undo.RegisterCompleteObjectUndo(data, keepExisting ? "Add Forest Trees" : "Populate Forest Trees");
            data.SetTreeInstances(results.ToArray(), true);
            terrain.Flush();
            EditorUtility.SetDirty(data);

            status = $"Placed {added} trees (total: {results.Count}) on {terrain.name}. Use Ctrl+Z to undo.";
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
