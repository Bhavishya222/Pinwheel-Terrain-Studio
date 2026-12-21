// ============================================================================
// TerrainErosionTab.cs — Hydraulic & Thermal Erosion Polish Tool Tab
// Pinwheel Studios | Editor-Only Tool (Never Ships in Builds)
// Circular Multi-Cell Brush • 7 Biome Profiles • Scree • Castle Protect Zone
// ============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Pinwheel.EditorTools
{
    [System.Serializable]
    public sealed class TerrainErosionTab : ITerrainStudioTab
    {
        private enum ScopeMode
        {
            WholeTerrain,
            RegionBrush
        }

        private enum ErosionProfile
        {
            ScottishHighlands,
            AlpineCrags,
            WeatheredHills,
            DeepRavines,
            CliffScreeOnly,
            MicroRillDetail,
            PitValleyCrag
        }

        [SerializeField] private ScopeMode scopeMode = ScopeMode.WholeTerrain;
        [SerializeField] private Vector3 regionCenterWS;
        [SerializeField, Range(10f, 250f)] private float regionRadius = 70f;
        [SerializeField] private bool hasInitRegion;

        [Header("Castle / Structure Protection")]
        [SerializeField] private Transform protectAnchor;
        [SerializeField, Range(0f, 120f)] private float protectRadius = 35f;

        [Header("Hydraulic Erosion (Circular Brush Droplets)")]
        [SerializeField, Range(0, 150000)] private int dropletCount = 45000;
        [SerializeField, Range(1, 5)] private int erosionBrushRadius = 2;
        [SerializeField, Range(16, 80)] private int maxDropletSteps = 48;
        [SerializeField, Range(0.01f, 0.5f)] private float erodeSpeed = 0.20f;
        [SerializeField, Range(0.01f, 0.5f)] private float depositSpeed = 0.16f;
        [SerializeField, Range(0.005f, 0.15f)] private float evaporateSpeed = 0.025f;
        [SerializeField, Range(0.01f, 0.25f)] private float inertia = 0.06f;
        [SerializeField, Range(1f, 12f)] private float sedimentCapacityFactor = 4.5f;
        [SerializeField, Range(0.05f, 1f)] private float strength = 0.50f;

        [Header("Thermal Erosion & Post-Smooth")]
        [SerializeField, Range(0, 30)] private int thermalIterations = 6;
        [SerializeField, Range(18f, 60f)] private float talusAngleDeg = 36f;
        [SerializeField, Range(0.05f, 0.8f)] private float thermalStrength = 0.35f;
        [SerializeField, Range(0f, 0.5f)] private float postSmoothStrength = 0.10f;

        [SerializeField] private int seed = 777;

        public string TabName => "Erosion";

        public void OnEnable(Terrain terrain)
        {
            if (!hasInitRegion && SceneView.lastActiveSceneView != null)
            {
                regionCenterWS = SceneView.lastActiveSceneView.pivot;
                hasInitRegion = true;
            }
        }

        public void OnDisable()
        {
        }

        public void OnSceneGUI(Terrain terrain, SceneView sceneView, EditorWindow host)
        {
            if (terrain == null || terrain.terrainData == null)
                return;

            if (scopeMode == ScopeMode.RegionBrush)
            {
                EditorGUI.BeginChangeCheck();
                Vector3 moved = Handles.PositionHandle(regionCenterWS, Quaternion.identity);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(host, "Move Erosion Region");
                    moved.y = terrain.SampleHeight(moved) + terrain.transform.position.y;
                    regionCenterWS = moved;
                    host.Repaint();
                }

                Handles.color = new Color(0.35f, 0.85f, 1f, 0.9f);
                Handles.DrawWireDisc(regionCenterWS, Vector3.up, regionRadius);
                Handles.Label(regionCenterWS + Vector3.up * 2f, $"Erode Region ({regionRadius:F0}m)");
            }

            if (protectAnchor != null && protectRadius > 0.1f)
            {
                Handles.color = new Color(0.3f, 0.95f, 0.45f, 0.85f);
                Handles.DrawWireDisc(protectAnchor.position, Vector3.up, protectRadius);
                Handles.Label(protectAnchor.position + Vector3.up * 2f, $"Protected Plateau ({protectRadius:F0}m)");
            }
        }

        public void OnGUI(Terrain terrain, EditorWindow host, ref string status)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Erosion Profiles (7 One-Click Presets)", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Scottish Highlands", GUILayout.Height(25f)))
                        ApplyProfile(ErosionProfile.ScottishHighlands, host, ref status);
                    if (GUILayout.Button("Alpine Crags", GUILayout.Height(25f)))
                        ApplyProfile(ErosionProfile.AlpineCrags, host, ref status);
                    if (GUILayout.Button("Weathered Hills", GUILayout.Height(25f)))
                        ApplyProfile(ErosionProfile.WeatheredHills, host, ref status);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Deep Ravines", GUILayout.Height(25f)))
                        ApplyProfile(ErosionProfile.DeepRavines, host, ref status);
                    if (GUILayout.Button("Cliff Scree Only", GUILayout.Height(25f)))
                        ApplyProfile(ErosionProfile.CliffScreeOnly, host, ref status);
                    if (GUILayout.Button("Micro-Rill Detail", GUILayout.Height(25f)))
                        ApplyProfile(ErosionProfile.MicroRillDetail, host, ref status);
                }
                Color prevProfBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.55f, 0.85f, 0.96f);
                if (GUILayout.Button("Pit Valley Crag (Stepped Cliffs + Muddy Basin)", GUILayout.Height(25f)))
                    ApplyProfile(ErosionProfile.PitValleyCrag, host, ref status);
                GUI.backgroundColor = prevProfBg;
            }

            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Area & Safety", EditorStyles.boldLabel);
                scopeMode = (ScopeMode)EditorGUILayout.EnumPopup("Scope Mode", scopeMode);
                if (scopeMode == ScopeMode.RegionBrush)
                {
                    EditorGUI.indentLevel++;
                    regionRadius = EditorGUILayout.Slider("Region Radius (m)", regionRadius, 10f, 250f);
                    if (GUILayout.Button("Snap Region to View Pivot") && SceneView.lastActiveSceneView != null)
                    {
                        Undo.RecordObject(host, "Snap Erosion Region");
                        regionCenterWS = SceneView.lastActiveSceneView.pivot;
                        regionCenterWS.y = terrain.SampleHeight(regionCenterWS) + terrain.transform.position.y;
                        hasInitRegion = true;
                        SceneView.RepaintAll();
                    }
                    EditorGUI.indentLevel--;
                }

                protectAnchor = (Transform)EditorGUILayout.ObjectField("Protect Castle (Opt)", protectAnchor, typeof(Transform), true);
                if (protectAnchor != null)
                {
                    EditorGUI.indentLevel++;
                    protectRadius = EditorGUILayout.Slider("Protect Radius (m)", protectRadius, 0f, 120f);
                    EditorGUI.indentLevel--;
                }
            }

            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Hydraulic Rain Channels (Circular Brush)", EditorStyles.boldLabel);
                dropletCount = EditorGUILayout.IntSlider("Droplets", dropletCount, 0, 150000);
                erosionBrushRadius = EditorGUILayout.IntSlider("Brush Radius (cells)", erosionBrushRadius, 1, 5);
                maxDropletSteps = EditorGUILayout.IntSlider("Max Droplet Steps", maxDropletSteps, 16, 80);
                strength = EditorGUILayout.Slider("Overall Strength", strength, 0.05f, 1f);
                erodeSpeed = EditorGUILayout.Slider("Erode Speed", erodeSpeed, 0.01f, 0.5f);
                depositSpeed = EditorGUILayout.Slider("Deposit Speed", depositSpeed, 0.01f, 0.5f);
                sedimentCapacityFactor = EditorGUILayout.Slider("Sediment Capacity", sedimentCapacityFactor, 1f, 12f);
                inertia = EditorGUILayout.Slider("Droplet Inertia", inertia, 0.01f, 0.25f);
                evaporateSpeed = EditorGUILayout.Slider("Evaporation", evaporateSpeed, 0.005f, 0.15f);
            }

            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Thermal Scree & Micro-Smooth", EditorStyles.boldLabel);
                thermalIterations = EditorGUILayout.IntSlider("Scree Passes", thermalIterations, 0, 30);
                talusAngleDeg = EditorGUILayout.Slider("Resting Angle (°)", talusAngleDeg, 18f, 60f);
                thermalStrength = EditorGUILayout.Slider("Scree Strength", thermalStrength, 0.05f, 0.8f);
                postSmoothStrength = EditorGUILayout.Slider("Post-Erosion Smooth", postSmoothStrength, 0f, 0.5f);
                seed = EditorGUILayout.IntField("Random Seed", seed);
            }

            EditorGUILayout.Space(10f);
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.95f, 0.78f, 0.42f);
            if (GUILayout.Button("Run Erosion Polish (Ctrl+Z Undo)", GUILayout.Height(36f)))
                RunErosion(terrain, terrain.terrainData, ref status);
            GUI.backgroundColor = prevBg;

            EditorGUILayout.HelpBox(
                "Tip: Switch to the Auto-Texture tab afterwards so mud fills the new gullies and rock highlights the new ridges!",
                MessageType.Info);
        }

        private void ApplyProfile(ErosionProfile profile, EditorWindow host, ref string status)
        {
            switch (profile)
            {
                case ErosionProfile.ScottishHighlands:
                    dropletCount = 45000;
                    erosionBrushRadius = 2;
                    maxDropletSteps = 48;
                    strength = 0.50f;
                    erodeSpeed = 0.20f;
                    depositSpeed = 0.16f;
                    sedimentCapacityFactor = 4.5f;
                    inertia = 0.06f;
                    evaporateSpeed = 0.025f;
                    thermalIterations = 6;
                    talusAngleDeg = 36f;
                    thermalStrength = 0.35f;
                    postSmoothStrength = 0.10f;
                    break;

                case ErosionProfile.AlpineCrags:
                    dropletCount = 85000;
                    erosionBrushRadius = 3;
                    maxDropletSteps = 56;
                    strength = 0.78f;
                    erodeSpeed = 0.30f;
                    depositSpeed = 0.18f;
                    sedimentCapacityFactor = 6.5f;
                    inertia = 0.05f;
                    evaporateSpeed = 0.020f;
                    thermalIterations = 10;
                    talusAngleDeg = 34f;
                    thermalStrength = 0.45f;
                    postSmoothStrength = 0.05f;
                    break;

                case ErosionProfile.WeatheredHills:
                    dropletCount = 50000;
                    erosionBrushRadius = 4;
                    maxDropletSteps = 42;
                    strength = 0.38f;
                    erodeSpeed = 0.15f;
                    depositSpeed = 0.24f;
                    sedimentCapacityFactor = 3.5f;
                    inertia = 0.10f;
                    evaporateSpeed = 0.030f;
                    thermalIterations = 8;
                    talusAngleDeg = 30f;
                    thermalStrength = 0.40f;
                    postSmoothStrength = 0.25f;
                    break;

                case ErosionProfile.DeepRavines:
                    dropletCount = 90000;
                    erosionBrushRadius = 2;
                    maxDropletSteps = 64;
                    strength = 0.85f;
                    erodeSpeed = 0.32f;
                    depositSpeed = 0.14f;
                    sedimentCapacityFactor = 9.0f;
                    inertia = 0.04f;
                    evaporateSpeed = 0.015f;
                    thermalIterations = 5;
                    talusAngleDeg = 40f;
                    thermalStrength = 0.28f;
                    postSmoothStrength = 0.06f;
                    break;

                case ErosionProfile.CliffScreeOnly:
                    dropletCount = 0;
                    thermalIterations = 14;
                    talusAngleDeg = 33f;
                    thermalStrength = 0.50f;
                    postSmoothStrength = 0.12f;
                    break;

                case ErosionProfile.MicroRillDetail:
                    dropletCount = 60000;
                    erosionBrushRadius = 1;
                    maxDropletSteps = 22;
                    strength = 0.28f;
                    erodeSpeed = 0.16f;
                    depositSpeed = 0.18f;
                    sedimentCapacityFactor = 3.2f;
                    inertia = 0.04f;
                    evaporateSpeed = 0.045f;
                    thermalIterations = 2;
                    talusAngleDeg = 38f;
                    thermalStrength = 0.20f;
                    postSmoothStrength = 0.05f;
                    break;

                case ErosionProfile.PitValleyCrag:
                    dropletCount = 65000;
                    erosionBrushRadius = 3;
                    maxDropletSteps = 54;
                    strength = 0.65f;
                    erodeSpeed = 0.24f;
                    depositSpeed = 0.22f;
                    sedimentCapacityFactor = 5.5f;
                    inertia = 0.06f;
                    evaporateSpeed = 0.022f;
                    thermalIterations = 12;
                    talusAngleDeg = 35f;
                    thermalStrength = 0.42f;
                    postSmoothStrength = 0.08f;
                    break;
            }
            status = $"Loaded Erosion profile: {profile}";
            host.Repaint();
        }

        private static void BuildCircularBrush(int radius, out int[] offX, out int[] offZ, out float[] weights)
        {
            var xs = new List<int>();
            var zs = new List<int>();
            var ws = new List<float>();
            float sum = 0f;

            for (int dz = -radius; dz <= radius; dz++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (dist >= radius + 0.001f) continue;
                    float w = Mathf.Max(0f, 1f - dist / (radius + 0.5f));
                    xs.Add(dx);
                    zs.Add(dz);
                    ws.Add(w);
                    sum += w;
                }
            }

            offX = xs.ToArray();
            offZ = zs.ToArray();
            weights = ws.ToArray();
            if (sum > 1e-6f)
            {
                float inv = 1f / sum;
                for (int i = 0; i < weights.Length; i++)
                    weights[i] *= inv;
            }
        }

        private void RunErosion(Terrain terrain, TerrainData data, ref string status)
        {
            int res = data.heightmapResolution;
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = data.size;

            float[,] orig = data.GetHeights(0, 0, res, res);
            float[,] hm = (float[,])orig.Clone();

            try
            {
                // 1. Particle droplet hydraulic erosion with multi-cell circular brush
                if (dropletCount > 0)
                {
                    BuildCircularBrush(Mathf.Max(1, erosionBrushRadius), out int[] bX, out int[] bZ, out float[] bW);
                    int bLen = bW.Length;
                    int margin = Mathf.Max(2, erosionBrushRadius + 1);

                    var rng = new System.Random(seed);
                    const float gravity = 4f;
                    float effErode = erodeSpeed * strength;
                    float effDeposit = depositSpeed * strength;
                    int reportEvery = Mathf.Max(2500, dropletCount / 20);

                    for (int d = 0; d < dropletCount; d++)
                    {
                        if (d % reportEvery == 0)
                            EditorUtility.DisplayProgressBar("Terrain Erosion Polish", $"Simulating rainwater droplets ({d:N0}/{dropletCount:N0})...", d / (float)dropletCount * 0.70f);

                        float px = (float)rng.NextDouble() * (res - 2 * margin) + margin;
                        float pz = (float)rng.NextDouble() * (res - 2 * margin) + margin;

                        if (scopeMode == ScopeMode.RegionBrush)
                        {
                            float wx = tPos.x + (px / (res - 1)) * tSize.x;
                            float wz = tPos.z + (pz / (res - 1)) * tSize.z;
                            if (Vector2.Distance(new Vector2(wx, wz), new Vector2(regionCenterWS.x, regionCenterWS.z)) > regionRadius)
                                continue;
                        }

                        float dirX = 0f, dirZ = 0f;
                        float speed = 1f;
                        float water = 1f;
                        float sediment = 0f;

                        for (int step = 0; step < maxDropletSteps; step++)
                        {
                            int nodeX = (int)px;
                            int nodeZ = (int)pz;
                            if (nodeX < margin || nodeX >= res - margin || nodeZ < margin || nodeZ >= res - margin)
                                break;

                            float u = px - nodeX;
                            float v = pz - nodeZ;

                            float hNW = hm[nodeZ, nodeX];
                            float hNE = hm[nodeZ, nodeX + 1];
                            float hSW = hm[nodeZ + 1, nodeX];
                            float hSE = hm[nodeZ + 1, nodeX + 1];

                            float gradX = (hNE - hNW) * (1f - v) + (hSE - hSW) * v;
                            float gradZ = (hSW - hNW) * (1f - u) + (hSE - hNE) * u;
                            float oldH = (hNW * (1f - u) + hNE * u) * (1f - v) + (hSW * (1f - u) + hSE * u) * v;

                            dirX = dirX * inertia - gradX * (1f - inertia);
                            dirZ = dirZ * inertia - gradZ * (1f - inertia);
                            float len = Mathf.Sqrt(dirX * dirX + dirZ * dirZ);
                            if (len < 1e-6f) break;
                            dirX /= len;
                            dirZ /= len;

                            px += dirX;
                            pz += dirZ;
                            if (px < margin || px >= res - margin || pz < margin || pz >= res - margin)
                                break;

                            int nX = (int)px;
                            int nZ = (int)pz;
                            float nu = px - nX;
                            float nv = pz - nZ;
                            float newH = (hm[nZ, nX] * (1f - nu) + hm[nZ, nX + 1] * nu) * (1f - nv) +
                                         (hm[nZ + 1, nX] * (1f - nu) + hm[nZ + 1, nX + 1] * nu) * nv;

                            float deltaH = newH - oldH;
                            float capacity = Mathf.Max(-deltaH * speed * water * sedimentCapacityFactor, 0.0001f);

                            if (sediment > capacity || deltaH > 0f)
                            {
                                float deposit = deltaH > 0f ? Mathf.Min(deltaH, sediment) : (sediment - capacity) * effDeposit;
                                sediment -= deposit;
                                hm[nodeZ, nodeX]         += deposit * (1f - u) * (1f - v);
                                hm[nodeZ, nodeX + 1]     += deposit * u * (1f - v);
                                hm[nodeZ + 1, nodeX]     += deposit * (1f - u) * v;
                                hm[nodeZ + 1, nodeX + 1] += deposit * u * v;
                            }
                            else
                            {
                                float erode = Mathf.Min((capacity - sediment) * effErode, -deltaH * 0.99f);
                                float actuallyEroded = 0f;
                                for (int bi = 0; bi < bLen; bi++)
                                {
                                    int tx = nodeX + bX[bi];
                                    int tz = nodeZ + bZ[bi];
                                    float amt = erode * bW[bi];
                                    if (amt > hm[tz, tx]) amt = hm[tz, tx];
                                    hm[tz, tx] -= amt;
                                    actuallyEroded += amt;
                                }
                                sediment += actuallyEroded;
                            }

                            speed = Mathf.Sqrt(Mathf.Max(0.01f, speed * speed + deltaH * gravity));
                            water *= (1f - evaporateSpeed);
                            if (water < 0.01f) break;
                        }
                    }
                }

                // 2. Thermal angle-of-repose scree pass
                if (thermalIterations > 0)
                {
                    float cellM = tSize.x / Mathf.Max(1, res - 1);
                    float maxDiffNorm = Mathf.Tan(talusAngleDeg * Mathf.Deg2Rad) * cellM / Mathf.Max(0.01f, tSize.y);

                    for (int iter = 0; iter < thermalIterations; iter++)
                    {
                        EditorUtility.DisplayProgressBar("Terrain Erosion Polish", $"Smoothing cliff scree ({iter + 1}/{thermalIterations})...", 0.70f + 0.18f * (iter / (float)thermalIterations));
                        for (int z = 1; z < res - 1; z++)
                        {
                            for (int x = 1; x < res - 1; x++)
                            {
                                float h = hm[z, x];
                                float dL = h - hm[z, x - 1];
                                float dR = h - hm[z, x + 1];
                                float dD = h - hm[z - 1, x];
                                float dU = h - hm[z + 1, x];

                                float maxD = Mathf.Max(Mathf.Max(dL, dR), Mathf.Max(dD, dU));
                                if (maxD <= maxDiffNorm) continue;

                                float transfer = (maxD - maxDiffNorm) * 0.5f * thermalStrength;
                                float sumPos = (dL > maxDiffNorm ? dL - maxDiffNorm : 0f) +
                                               (dR > maxDiffNorm ? dR - maxDiffNorm : 0f) +
                                               (dD > maxDiffNorm ? dD - maxDiffNorm : 0f) +
                                               (dU > maxDiffNorm ? dU - maxDiffNorm : 0f);
                                if (sumPos <= 1e-6f) continue;

                                hm[z, x] -= transfer;
                                if (dL > maxDiffNorm) hm[z, x - 1] += transfer * ((dL - maxDiffNorm) / sumPos);
                                if (dR > maxDiffNorm) hm[z, x + 1] += transfer * ((dR - maxDiffNorm) / sumPos);
                                if (dD > maxDiffNorm) hm[z - 1, x] += transfer * ((dD - maxDiffNorm) / sumPos);
                                if (dU > maxDiffNorm) hm[z + 1, x] += transfer * ((dU - maxDiffNorm) / sumPos);
                            }
                        }
                    }
                }

                // 3. Optional gentle post-erosion 3x3 micro-smooth
                if (postSmoothStrength > 0.001f)
                {
                    EditorUtility.DisplayProgressBar("Terrain Erosion Polish", "Applying micro-smooth...", 0.92f);
                    float[,] copy = (float[,])hm.Clone();
                    for (int z = 1; z < res - 1; z++)
                    {
                        for (int x = 1; x < res - 1; x++)
                        {
                            float avg = (
                                copy[z - 1, x - 1] + copy[z - 1, x] + copy[z - 1, x + 1] +
                                copy[z, x - 1]     + copy[z, x] * 2f + copy[z, x + 1] +
                                copy[z + 1, x - 1] + copy[z + 1, x] + copy[z + 1, x + 1]
                            ) * 0.1f;
                            hm[z, x] = Mathf.Lerp(copy[z, x], avg, postSmoothStrength);
                        }
                    }
                }

                // 4. Apply Region mask & Castle protect zone cleanly
                bool useRegion = scopeMode == ScopeMode.RegionBrush;
                bool useProtect = protectAnchor != null && protectRadius > 0.1f;
                Vector3 protPos = useProtect ? protectAnchor.position : Vector3.zero;

                for (int z = 0; z < res; z++)
                {
                    float wz = tPos.z + (z / (float)(res - 1)) * tSize.z;
                    for (int x = 0; x < res; x++)
                    {
                        float wx = tPos.x + (x / (float)(res - 1)) * tSize.x;
                        float mask = 1f;

                        if (useRegion)
                        {
                            float rd = Vector2.Distance(new Vector2(wx, wz), new Vector2(regionCenterWS.x, regionCenterWS.z));
                            mask *= 1f - SmoothStep01(regionRadius * 0.65f, regionRadius, rd);
                        }

                        if (useProtect)
                        {
                            float pd = Vector2.Distance(new Vector2(wx, wz), new Vector2(protPos.x, protPos.z));
                            mask *= SmoothStep01(protectRadius * 0.72f, protectRadius, pd);
                        }

                        hm[z, x] = Mathf.Clamp01(Mathf.Lerp(orig[z, x], hm[z, x], mask));
                    }
                }

                Undo.RegisterCompleteObjectUndo(data, "Terrain Erosion Polish");
                data.SetHeightsDelayLOD(0, 0, hm);
                data.SyncHeightmap();
                terrain.Flush();
                EditorUtility.SetDirty(data);

                status = $"Eroded {terrain.name} ({dropletCount:N0} droplets, brush {erosionBrushRadius}, {thermalIterations} scree passes). Use Ctrl+Z to undo.";
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
