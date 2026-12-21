// ============================================================================
// TerrainStampEngine.cs — Procedural Stamp Evaluation, Preview & Commit Engine
// Pinwheel Studios | Editor-Only Tool (Never Ships in Builds)
// 18 Presets • 1:1 Live Preview & Commit • Thermal Scree • Mini Hydraulic
// ============================================================================
using UnityEditor;
using UnityEngine;

namespace Pinwheel.EditorTools
{
    public static class TerrainStampEngine
    {
        private struct EvalContext
        {
            public StampParams P;
            public StampCategory Category;
            public float RadiusM;
            public float InnerFalloffR;
            public float HeightM;
            public float CosR;
            public float SinR;
            public float SeedX;
            public float SeedZ;
            public float RefBaseM;
            public bool IsTerrainRelativeCarve;
        }

        // ====================================================================
        // Public API
        // ====================================================================

        /// <summary>
        /// Deterministic S-curve meander shared identically by Scene View preview and commit.
        /// </summary>
        public static float EvaluateRiverOffsetM(StampParams p, float alongM)
        {
            if (p == null || p.riverMeanderM <= 0.01f)
                return 0f;

            float norm = alongM / Mathf.Max(1f, p.radiusM);
            float phase = (p.seed * 0.317f) % (Mathf.PI * 2f);
            float primary = Mathf.Sin(norm * Mathf.PI * p.riverMeanderFreq + phase);
            float secondary = Mathf.Sin(norm * Mathf.PI * (p.riverMeanderFreq * 2.13f) - phase * 0.7f) * 0.28f;
            float taper = 1f - SmoothStep01(0.75f, 1.05f, Mathf.Abs(norm));
            return (primary * 0.78f + secondary) * p.riverMeanderM * taper;
        }

        /// <summary>
        /// Evaluates a fast gridRes x gridRes 3D ghost preview matching ApplyStamp 1:1
        /// without running slow thermal/hydraulic iterations.
        /// </summary>
        public static bool EvaluatePreviewGrid(
            Terrain terrain,
            StampParams p,
            int gridRes,
            out Vector3[,] previewPointsWS,
            out float[,] deltaM,
            out float[,] slopeDeg,
            out float[,] maskOut)
        {
            previewPointsWS = null;
            deltaM = null;
            slopeDeg = null;
            maskOut = null;

            if (terrain == null || terrain.terrainData == null || p == null)
                return false;

            TerrainData data = terrain.terrainData;
            int hmRes = data.heightmapResolution;
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = data.size;
            float heightScale = Mathf.Max(0.0001f, tSize.y);
            float invHeightScale = 1f / heightScale;

            int res = Mathf.Clamp(gridRes, 4, 128);
            float radius = Mathf.Max(2f, p.radiusM);

            // Read terrain heightmap sub-rect once for zero per-sample Unity API overhead
            float cellSizeX = tSize.x / Mathf.Max(1, hmRes - 1);
            float cellSizeZ = tSize.z / Mathf.Max(1, hmRes - 1);
            float marginM = Mathf.Max(cellSizeX, cellSizeZ) * 2f + 1f;

            float localCenterX = p.centerWS.x - tPos.x;
            float localCenterZ = p.centerWS.z - tPos.z;

            int xMin = Mathf.Clamp(Mathf.FloorToInt((localCenterX - radius - marginM) / cellSizeX), 0, hmRes - 1);
            int xMax = Mathf.Clamp(Mathf.CeilToInt((localCenterX + radius + marginM) / cellSizeX), 0, hmRes - 1);
            int yMin = Mathf.Clamp(Mathf.FloorToInt((localCenterZ - radius - marginM) / cellSizeZ), 0, hmRes - 1);
            int yMax = Mathf.Clamp(Mathf.CeilToInt((localCenterZ + radius + marginM) / cellSizeZ), 0, hmRes - 1);

            int subW = xMax - xMin + 1;
            int subH = yMax - yMin + 1;
            if (subW < 2 || subH < 2)
                return false;

            float[,] hmSub = data.GetHeights(xMin, yMin, subW, subH);

            // Sample onto uniform preview grid [center - radius .. center + radius]
            float[,] origGridH = new float[res, res];
            float[,] workGridH = new float[res, res];
            float[,] workMask = new float[res, res];
            float stepM = (radius * 2f) / (res - 1);
            float startX = p.centerWS.x - radius;
            float startZ = p.centerWS.z - radius;
            float invCellX = 1f / Mathf.Max(0.0001f, cellSizeX);
            float invCellZ = 1f / Mathf.Max(0.0001f, cellSizeZ);

            for (int gz = 0; gz < res; gz++)
            {
                float worldZ = startZ + gz * stepM;
                float hmY = Mathf.Clamp((worldZ - tPos.z) * invCellZ - yMin, 0f, subH - 1.001f);

                for (int gx = 0; gx < res; gx++)
                {
                    float worldX = startX + gx * stepM;
                    float hmX = Mathf.Clamp((worldX - tPos.x) * invCellX - xMin, 0f, subW - 1.001f);
                    float h = SampleBilinear(hmSub, subW, subH, hmX, hmY);
                    origGridH[gz, gx] = h;
                    workGridH[gz, gx] = h;
                }
            }

            float refBaseM = ComputeReferenceBaseM(origGridH, res, res, startX, startZ, stepM, stepM, p.centerWS, radius, heightScale);
            EvalContext ctx = BuildEvalContext(p, refBaseM);

            bool isNaturalizeMode = ctx.Category == StampCategory.NaturalizeExisting || p.blendMode == StampBlendMode.Naturalize;
            if (isNaturalizeMode)
            {
                if (p.preset == StampPresetId.SmoothAndErodeBlend)
                {
                    EvaluateSmoothAndErodeField(
                        origGridH, workGridH, workMask, res, res,
                        startX, startZ, stepM, stepM, heightScale, invHeightScale, ctx);
                }
                else
                {
                    EvaluateNaturalizeCliffField(
                        origGridH, workGridH, workMask, res, res,
                        startX, startZ, stepM, stepM, tPos.y, heightScale, invHeightScale, ctx,
                        out _);
                }
            }
            else
            {
                EvaluateStampGrid(
                    origGridH, workGridH, workMask, null, res, res,
                    startX, startZ, stepM, stepM, heightScale, invHeightScale, ctx,
                    out _, out _);
            }

            previewPointsWS = new Vector3[res, res];
            deltaM = new float[res, res];
            maskOut = workMask;

            for (int gz = 0; gz < res; gz++)
            {
                float worldZ = startZ + gz * stepM;
                for (int gx = 0; gx < res; gx++)
                {
                    float worldX = startX + gx * stepM;
                    float finalH = Mathf.Clamp01(workGridH[gz, gx]);
                    workGridH[gz, gx] = finalH;
                    previewPointsWS[gz, gx] = new Vector3(worldX, tPos.y + finalH * heightScale, worldZ);
                    deltaM[gz, gx] = (finalH - origGridH[gz, gx]) * heightScale;
                }
            }

            slopeDeg = ComputeSlopeMap(workGridH, res, res, stepM, stepM, heightScale);
            return true;
        }

        /// <summary>
        /// Applies the procedural terrain stamp + optional thermal scree, mini hydraulic pass,
        /// and local splatmap repaint inside a single Ctrl+Z Undo group.
        /// </summary>
        public static bool ApplyStamp(Terrain terrain, StampParams p, out string status)
        {
            status = string.Empty;

            if (terrain == null || terrain.terrainData == null)
            {
                status = "No active Terrain or TerrainData selected.";
                return false;
            }

            if (p == null)
            {
                status = "StampParams is null.";
                return false;
            }

            TerrainData data = terrain.terrainData;
            int hmRes = data.heightmapResolution;
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = data.size;
            float heightScale = Mathf.Max(0.0001f, tSize.y);
            float invHeightScale = 1f / heightScale;

            float cellSizeX = tSize.x / Mathf.Max(1, hmRes - 1);
            float cellSizeZ = tSize.z / Mathf.Max(1, hmRes - 1);
            float radius = Mathf.Max(2f, p.radiusM);
            float marginM = Mathf.Max(cellSizeX, cellSizeZ) * 4f + 2f;

            float localCenterX = p.centerWS.x - tPos.x;
            float localCenterZ = p.centerWS.z - tPos.z;

            int xMin = Mathf.Clamp(Mathf.FloorToInt((localCenterX - radius - marginM) / cellSizeX), 0, hmRes - 1);
            int xMax = Mathf.Clamp(Mathf.CeilToInt((localCenterX + radius + marginM) / cellSizeX), 0, hmRes - 1);
            int yMin = Mathf.Clamp(Mathf.FloorToInt((localCenterZ - radius - marginM) / cellSizeZ), 0, hmRes - 1);
            int yMax = Mathf.Clamp(Mathf.CeilToInt((localCenterZ + radius + marginM) / cellSizeZ), 0, hmRes - 1);

            int subW = xMax - xMin + 1;
            int subH = yMax - yMin + 1;
            if (subW < 4 || subH < 4)
            {
                status = "Stamp region is outside terrain bounds or too small.";
                return false;
            }

            float[,] origH = data.GetHeights(xMin, yMin, subW, subH);
            float[,] workH = (float[,])origH.Clone();
            float[,] workMask = new float[subH, subW];
            float[,] bedMask = null;
            float[,] protectMaskForSplat = null;

            float originWorldX = tPos.x + xMin * cellSizeX;
            float originWorldZ = tPos.z + yMin * cellSizeZ;

            float refBaseM = ComputeReferenceBaseM(origH, subW, subH, originWorldX, originWorldZ, cellSizeX, cellSizeZ, p.centerWS, radius, heightScale);
            EvalContext ctx = BuildEvalContext(p, refBaseM);
            StampPresetMeta meta = TerrainStampLibrary.GetMeta(p.preset);

            bool needsBedMask =
                ctx.Category == StampCategory.WaterAndRivers ||
                p.preset == StampPresetId.SunkenPitCrater ||
                p.preset == StampPresetId.JaggedRavineGorge;
            if (needsBedMask)
                bedMask = new float[subH, subW];

            float minOrigM = float.MaxValue;
            bool hitZeroFloor = false;

            bool isNaturalizeMode = ctx.Category == StampCategory.NaturalizeExisting || p.blendMode == StampBlendMode.Naturalize;
            if (isNaturalizeMode)
            {
                if (p.preset == StampPresetId.SmoothAndErodeBlend)
                {
                    EvaluateSmoothAndErodeField(
                        origH, workH, workMask, subW, subH,
                        originWorldX, originWorldZ, cellSizeX, cellSizeZ, heightScale, invHeightScale, ctx);
                }
                else
                {
                    EvaluateNaturalizeCliffField(
                        origH, workH, workMask, subW, subH,
                        originWorldX, originWorldZ, cellSizeX, cellSizeZ, tPos.y, heightScale, invHeightScale, ctx,
                        out protectMaskForSplat);
                }
            }
            else
            {
                EvaluateStampGrid(
                    origH, workH, workMask, bedMask, subW, subH,
                    originWorldX, originWorldZ, cellSizeX, cellSizeZ, heightScale, invHeightScale, ctx,
                    out minOrigM, out hitZeroFloor);
            }

            // Optional localized Thermal Scree slumping
            if (p.screePasses > 0)
            {
                RunLocalThermalScree(
                    workH, workMask, subW, subH, cellSizeX, cellSizeZ, heightScale,
                    p.screePasses, p.talusAngleDeg);
            }

            // Optional localized Mini Hydraulic Erosion pass
            if (p.miniDroplets > 0)
            {
                RunLocalMiniHydraulic(
                    workH, workMask, subW, subH, tPos, xMin, yMin, cellSizeX, cellSizeZ, heightScale,
                    p.centerWS, radius, p.strength, p.miniDroplets, p.seed);
            }

            // Hard re-lock border / untouched cells so seams are bit-identical
            for (int y = 0; y < subH; y++)
            {
                for (int x = 0; x < subW; x++)
                {
                    if (workMask[y, x] <= 0.0001f)
                        workH[y, x] = origH[y, x];
                    else
                        workH[y, x] = Mathf.Clamp01(workH[y, x]);
                }
            }

            // Build regionMask for splatmap repaint (matches workMask, or radial * protectMask)
            float[,] splatMask = workMask;
            if (protectMaskForSplat != null)
            {
                splatMask = new float[subH, subW];
                for (int y = 0; y < subH; y++)
                    for (int x = 0; x < subW; x++)
                        splatMask[y, x] = workMask[y, x] * protectMaskForSplat[y, x];
            }

            // Single Ctrl+Z Undo group for heightmap + alphamap
            Undo.IncrementCurrentGroup();
            string undoName = $"Stamp {meta.DisplayName}";
            Undo.SetCurrentGroupName(undoName);
            int undoGroup = Undo.GetCurrentGroup();

            Undo.RegisterCompleteObjectUndo(data, undoName);
            if (p.autoRepaintSplatmap && data.alphamapLayers >= 2 && data.alphamapTextures != null && data.alphamapTextures.Length > 0)
            {
                Undo.RegisterCompleteObjectUndo(data.alphamapTextures, undoName);
            }

            data.SetHeightsDelayLOD(xMin, yMin, workH);
            data.SyncHeightmap();

            bool repainted = false;
            if (p.autoRepaintSplatmap && data.alphamapLayers >= 2)
            {
                repainted = RepaintLocalAlphamap(
                    terrain, data, workH, splatMask, bedMask,
                    p.centerWS, radius, p.seed,
                    xMin, yMin, subW, subH, cellSizeX, cellSizeZ, heightScale);
            }

            terrain.Flush();
            EditorUtility.SetDirty(data);
            Undo.CollapseUndoOperations(undoGroup);

            bool isCarvingOp =
                p.blendMode == StampBlendMode.MinCarve ||
                p.blendMode == StampBlendMode.Subtract ||
                ctx.Category == StampCategory.WaterAndRivers ||
                ctx.Category == StampCategory.ValleysAndPits;

            string floorWarning = string.Empty;
            if (isCarvingOp && (hitZeroFloor || (minOrigM < float.MaxValue && minOrigM < Mathf.Abs(p.heightM) * 0.4f)))
            {
                float shownFloor = minOrigM < float.MaxValue ? minOrigM : 0f;
                floorWarning = $" WARNING: Terrain floor here is {shownFloor:F1}m above 0m (heightmap clamped at 0m). Click 'Raise Base +15m' in the studio header to gain carving headroom.";
            }

            status = $"Stamped {meta.DisplayName} ({p.blendMode}, {subW}x{subH} cells, r={radius:F0}m)" +
                     (repainted ? " + repainted local splatmap." : ".") +
                     " Use Ctrl+Z to undo." + floorWarning;
            return true;
        }

        // ====================================================================
        // Core Stamp Field Evaluation (Shared 1:1 by Preview & Commit)
        // ====================================================================

        private static EvalContext BuildEvalContext(StampParams p, float refBaseM)
        {
            float radius = Mathf.Max(2f, p.radiusM);
            float rotRad = p.rotationDeg * Mathf.Deg2Rad;
            StampCategory cat = TerrainStampLibrary.GetCategory(p.preset);

            bool terrainRelativeCarve =
                p.preset == StampPresetId.MeanderingHighlandRiver ||
                p.preset == StampPresetId.RockyMountainStream ||
                p.preset == StampPresetId.JaggedRavineGorge;

            return new EvalContext
            {
                P = p,
                Category = cat,
                RadiusM = radius,
                InnerFalloffR = radius * Mathf.Clamp(p.falloffInner, 0.1f, 0.95f),
                HeightM = Mathf.Max(0.1f, p.heightM),
                CosR = Mathf.Cos(rotRad),
                SinR = Mathf.Sin(rotRad),
                SeedX = (p.seed * 0.137f) % 997f + 17.3f,
                SeedZ = (p.seed * 0.293f) % 991f + 43.1f,
                RefBaseM = refBaseM,
                IsTerrainRelativeCarve = terrainRelativeCarve
            };
        }

        private static float ComputeReferenceBaseM(
            float[,] origH,
            int w,
            int h,
            float originWorldX,
            float originWorldZ,
            float cellSizeX,
            float cellSizeZ,
            Vector3 centerWS,
            float radiusM,
            float heightScale)
        {
            // Sample perimeter ring (0.78..0.98 * radius) so MaxRaise/BlendLerp/Tarn anchor cleanly to surrounding ground
            float sum = 0f;
            int count = 0;
            float rMinSq = (radiusM * 0.78f) * (radiusM * 0.78f);
            float rMaxSq = (radiusM * 0.98f) * (radiusM * 0.98f);

            int stepY = Mathf.Max(1, h / 24);
            int stepX = Mathf.Max(1, w / 24);

            for (int y = 0; y < h; y += stepY)
            {
                float dz = (originWorldZ + y * cellSizeZ) - centerWS.z;
                for (int x = 0; x < w; x += stepX)
                {
                    float dx = (originWorldX + x * cellSizeX) - centerWS.x;
                    float dSq = dx * dx + dz * dz;
                    if (dSq >= rMinSq && dSq <= rMaxSq)
                    {
                        sum += origH[y, x] * heightScale;
                        count++;
                    }
                }
            }

            if (count > 0)
                return sum / count;

            return origH[h / 2, w / 2] * heightScale;
        }

        private static void EvaluateStampGrid(
            float[,] origH,
            float[,] workH,
            float[,] workMask,
            float[,] bedMask,
            int w,
            int h,
            float originWorldX,
            float originWorldZ,
            float cellSizeX,
            float cellSizeZ,
            float heightScale,
            float invHeightScale,
            EvalContext ctx,
            out float minOrigM,
            out bool hitZeroFloor)
        {
            StampParams p = ctx.P;
            minOrigM = float.MaxValue;
            hitZeroFloor = false;

            bool hasTilt = Mathf.Abs(p.tiltX) > 0.0001f || Mathf.Abs(p.tiltZ) > 0.0001f;
            bool useSafe = p.useManualSafePlatform && p.safePlatformRadius > 0.01f;
            float clampedStrength = Mathf.Max(0f, p.strength);
            float clampedStrength01 = Mathf.Clamp01(p.strength);

            for (int y = 0; y < h; y++)
            {
                float worldZ = originWorldZ + y * cellSizeZ;
                float dz = worldZ - p.centerWS.z;

                for (int x = 0; x < w; x++)
                {
                    float worldX = originWorldX + x * cellSizeX;
                    float dx = worldX - p.centerWS.x;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);

                    float radialMask = 1f - SmoothStep01(ctx.InnerFalloffR, ctx.RadiusM, dist);
                    float safeMask = useSafe ? SmoothStep01(p.safePlatformRadius, p.safePlatformRadius + 6f, dist) : 1f;
                    float eff = radialMask * safeMask;
                    workMask[y, x] = eff;

                    if (eff <= 0.0001f)
                        continue;

                    float origM = origH[y, x] * heightScale;
                    if (origM < minOrigM)
                        minOrigM = origM;

                    float alongM = dx * ctx.CosR + dz * ctx.SinR;
                    float acrossM = -dx * ctx.SinR + dz * ctx.CosR;

                    float localBed = 0f;
                    float rawDeltaM = EvaluatePresetDeltaM(
                        ctx, worldX, worldZ, dx, dz, dist, alongM, acrossM, origM, out localBed);

                    if (hasTilt)
                    {
                        float tiltM = (dx * p.tiltX + dz * p.tiltZ) * radialMask;
                        rawDeltaM += tiltM;
                    }

                    if (p.invert)
                        rawDeltaM = -rawDeltaM;

                    float finalM = BlendHeightM(ctx, origM, rawDeltaM, eff, clampedStrength, clampedStrength01);
                    if (finalM <= 0.001f && finalM < origM)
                        hitZeroFloor = true;

                    workH[y, x] = Mathf.Clamp01(finalM * invHeightScale);

                    if (bedMask != null && localBed > 0.001f)
                        bedMask[y, x] = Mathf.Clamp01(localBed * eff);
                }
            }
        }

        private static float BlendHeightM(
            EvalContext ctx,
            float origM,
            float deltaM,
            float effMask,
            float strength,
            float strength01)
        {
            switch (ctx.P.blendMode)
            {
                case StampBlendMode.MaxRaise:
                {
                    float targetM = ctx.RefBaseM + deltaM * strength;
                    float raised = Mathf.Max(origM, targetM);
                    return Mathf.Lerp(origM, raised, effMask);
                }

                case StampBlendMode.MinCarve:
                {
                    // Ensure positive-shaped presets still carve if user explicitly selects MinCarve (unless inverted)
                    float carveDelta = (!ctx.P.invert && deltaM > 0f) ? -deltaM : deltaM;
                    float targetM = ctx.IsTerrainRelativeCarve
                        ? (origM + carveDelta * strength)
                        : (ctx.RefBaseM + carveDelta * strength);
                    float carved = Mathf.Min(origM, targetM);
                    return Mathf.Lerp(origM, carved, effMask);
                }

                case StampBlendMode.Add:
                {
                    return origM + deltaM * strength * effMask;
                }

                case StampBlendMode.Subtract:
                {
                    float subDelta = (!ctx.P.invert && deltaM > 0f) ? -deltaM : deltaM;
                    return origM + subDelta * strength * effMask;
                }

                case StampBlendMode.BlendLerp:
                {
                    float targetM = ctx.RefBaseM + deltaM;
                    return Mathf.Lerp(origM, targetM, effMask * strength01);
                }

                case StampBlendMode.MixHeight:
                {
                    float targetM = ctx.RefBaseM + deltaM;
                    float mid = (origM + targetM) * 0.5f;
                    return Mathf.Lerp(origM, mid, effMask * strength01);
                }

                default:
                    return origM + deltaM * strength * effMask;
            }
        }

        private static float EvaluatePresetDeltaM(
            EvalContext ctx,
            float worldX,
            float worldZ,
            float dx,
            float dz,
            float dist,
            float alongM,
            float acrossM,
            float origM,
            out float bedFactor)
        {
            StampParams p = ctx.P;
            bedFactor = 0f;

            switch (p.preset)
            {
                // ============================================================
                // MOUNTAINS & CASTLES
                // ============================================================
                case StampPresetId.CastleCragPlateau:
                {
                    float crownR = ctx.RadiusM * Mathf.Clamp(p.flatTopRatio, 0.12f, 0.72f);
                    if (dist <= crownR)
                        return ctx.HeightM;

                    float flankT = Mathf.Clamp01((dist - crownR) / Mathf.Max(0.5f, ctx.RadiusM - crownR));
                    float flankFade = SmoothStep01(0.0f, 0.14f, flankT);

                    // Domain warp the flank coordinates so the castle crag silhouette is non-circular
                    float warpAmp = p.horizontalWarpM * flankFade;
                    float wx = worldX + (Fbm2(worldX * 0.028f, worldZ * 0.028f, ctx.SeedX) - 0.5f) * warpAmp * 2f;
                    float wz = worldZ + (Fbm2(worldX * 0.028f + 19.3f, worldZ * 0.028f - 11.7f, ctx.SeedZ) - 0.5f) * warpAmp * 2f;

                    float dirX = dist > 0.001f ? dx / dist : 1f;
                    float dirZ = dist > 0.001f ? dz / dist : 0f;

                    // Radiating granite buttress spurs
                    float ang1 = Mathf.PerlinNoise(dirX * 2.6f + ctx.SeedX, dirZ * 2.6f + ctx.SeedZ);
                    float ang2 = Mathf.PerlinNoise(dirX * 5.4f - ctx.SeedZ * 0.7f, dirZ * 5.4f + ctx.SeedX * 0.6f);
                    float ridge = RidgedFbm3(wx * 0.024f, wz * 0.024f, ctx.SeedX + 3.7f, ctx.SeedZ - 5.1f);
                    float spur01 = Mathf.Clamp01(ang1 * 0.48f + ang2 * 0.27f + ridge * 0.25f);

                    // Buttresses extend farther outward along ribs and drop steeper in clefts
                    float spurReach = Mathf.Lerp(0.74f, 1.0f + Mathf.Clamp(p.buttressExpansion, 0f, 2f) * 0.18f, spur01);
                    float slopeExp = Mathf.Lerp(1.65f, 0.85f, spur01) * Mathf.Clamp(p.buttressSlopeDeg / 40f, 0.6f, 1.6f);
                    float u = Mathf.Clamp01(flankT / Mathf.Max(0.25f, spurReach));
                    float profile = Mathf.Pow(1f - SmoothStep01(0f, 1f, u), slopeExp);
                    float hM = ctx.HeightM * profile;

                    // Worley rock crags + geological strata on the cliff walls (zero on flat crown)
                    float cliffMask = flankFade * Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                    if (p.cragStrength > 0.001f)
                    {
                        float crag = EvaluateCragNoise(wx, wz, p.cragScale, ctx.SeedX, ctx.SeedZ);
                        hM += crag * p.cragStrength * cliffMask;
                    }
                    if (p.strataStrength > 0.001f)
                    {
                        float strata = EvaluateStrataWave(wx, wz, ctx.RefBaseM + hM, p.strataSpacingM, ctx.SeedX, ctx.SeedZ);
                        hM += strata * p.strataStrength * 0.55f * cliffMask;
                    }

                    return Mathf.Max(0f, hM);
                }

                case StampPresetId.HighlandGranitePeak:
                {
                    // Asymmetric warped radial peak with prominent ridged ribs
                    float wx = worldX + (Fbm2(worldX * 0.025f, worldZ * 0.025f, ctx.SeedX) - 0.5f) * p.horizontalWarpM * 2f;
                    float wz = worldZ + (Fbm2(worldX * 0.025f + 13.7f, worldZ * 0.025f - 9.2f, ctx.SeedZ) - 0.5f) * p.horizontalWarpM * 2f;

                    float offX = (Mathf.PerlinNoise(ctx.SeedX, ctx.SeedZ) - 0.5f) * ctx.RadiusM * 0.16f;
                    float offZ = (Mathf.PerlinNoise(ctx.SeedZ, ctx.SeedX) - 0.5f) * ctx.RadiusM * 0.16f;
                    float rdx = (wx - (p.centerWS.x + offX));
                    float rdz = (wz - (p.centerWS.z + offZ));
                    float normR = Mathf.Clamp01(Mathf.Sqrt(rdx * rdx + rdz * rdz) / ctx.RadiusM);

                    float baseCone = Mathf.Pow(1f - SmoothStep01(0f, 1f, normR), 1.35f);
                    float ridges = RidgedFbm3(wx * 0.026f, wz * 0.026f, ctx.SeedX + 5.2f, ctx.SeedZ - 3.8f);
                    float spine = Mathf.Lerp(0.68f, 1.22f, ridges) * baseCone;
                    float hM = ctx.HeightM * spine;

                    float flankMask = SmoothStep01(0.05f, 0.25f, normR) * (1f - SmoothStep01(0.75f, 1.0f, normR));
                    if (p.cragStrength > 0.001f)
                        hM += EvaluateCragNoise(wx, wz, p.cragScale, ctx.SeedX, ctx.SeedZ) * p.cragStrength * 0.9f * flankMask;
                    if (p.strataStrength > 0.001f)
                        hM += EvaluateStrataWave(wx, wz, ctx.RefBaseM + hM, p.strataSpacingM, ctx.SeedX, ctx.SeedZ) * p.strataStrength * 0.45f * flankMask;

                    return Mathf.Max(0f, hM);
                }

                case StampPresetId.SerratedRidgeWall:
                {
                    float wx = worldX + (Fbm2(worldX * 0.026f, worldZ * 0.026f, ctx.SeedX) - 0.5f) * p.horizontalWarpM * 1.6f;
                    float wz = worldZ + (Fbm2(worldX * 0.026f + 17f, worldZ * 0.026f - 11f, ctx.SeedZ) - 0.5f) * p.horizontalWarpM * 1.6f;

                    float wdx = wx - p.centerWS.x;
                    float wdz = wz - p.centerWS.z;
                    float wAlong = wdx * ctx.CosR + wdz * ctx.SinR;
                    float wAcross = -wdx * ctx.SinR + wdz * ctx.CosR;

                    // Longitudinal envelope along rotationDeg
                    float alongNorm = Mathf.Abs(wAlong) / ctx.RadiusM;
                    float alongEnv = 1f - SmoothStep01(0.55f, 1.0f, alongNorm);

                    // Slight meander of the ridge crest
                    float crestShift = (Fbm2(wAlong * 0.022f, ctx.SeedZ, ctx.SeedX) - 0.5f) * ctx.RadiusM * 0.22f;
                    float acrossDist = Mathf.Abs(wAcross - crestShift);
                    float ridgeHalfW = ctx.RadiusM * 0.52f;
                    float acrossNorm = Mathf.Clamp01(acrossDist / ridgeHalfW);

                    // Serrated crest height modulation
                    float serration = RidgedFbm3(wAlong * 0.032f, ctx.SeedX, ctx.SeedX + 2.1f, ctx.SeedZ);
                    float crestHeight = ctx.HeightM * Mathf.Lerp(0.62f, 1.08f, serration) * alongEnv;

                    float slopeProf = Mathf.Pow(1f - SmoothStep01(0f, 1f, acrossNorm), 1.45f);
                    float hM = crestHeight * slopeProf;

                    float flankMask = alongEnv * Mathf.Sin(acrossNorm * Mathf.PI);
                    if (p.cragStrength > 0.001f)
                        hM += EvaluateCragNoise(wx, wz, p.cragScale, ctx.SeedX, ctx.SeedZ) * p.cragStrength * flankMask;
                    if (p.strataStrength > 0.001f)
                        hM += EvaluateStrataWave(wx, wz, ctx.RefBaseM + hM, p.strataSpacingM, ctx.SeedX, ctx.SeedZ) * p.strataStrength * 0.50f * flankMask;

                    return Mathf.Max(0f, hM);
                }

                case StampPresetId.SteppedLimestoneCliff:
                {
                    float wx = worldX + (Fbm2(worldX * 0.024f, worldZ * 0.024f, ctx.SeedX) - 0.5f) * p.horizontalWarpM * 1.4f;
                    float wz = worldZ + (Fbm2(worldX * 0.024f + 11.4f, worldZ * 0.024f - 8.3f, ctx.SeedZ) - 0.5f) * p.horizontalWarpM * 1.4f;

                    float rdx = wx - p.centerWS.x;
                    float rdz = wz - p.centerWS.z;
                    float wDist = Mathf.Sqrt(rdx * rdx + rdz * rdz);

                    float crownR = ctx.RadiusM * Mathf.Clamp(p.flatTopRatio, 0.12f, 0.65f);
                    if (dist <= crownR * 0.92f)
                        return ctx.HeightM;

                    float t = Mathf.Clamp01((wDist - crownR) / Mathf.Max(0.5f, ctx.RadiusM - crownR));
                    float baseProfile = ctx.HeightM * (1f - SmoothStep01(0f, 1f, t));

                    // Quantize into stratified limestone benches
                    float stepM = Mathf.Max(1.0f, p.strataSpacingM);
                    float coord = baseProfile / stepM;
                    float fl = Mathf.Floor(coord);
                    float fr = coord - fl;
                    float sharpBench = SmoothStep01(0.24f, 0.78f, fr);
                    float steppedH = (fl + sharpBench) * stepM;
                    float strataBlend = Mathf.Clamp01(p.strataStrength * 0.55f);
                    float hM = Mathf.Lerp(baseProfile, steppedH, strataBlend);

                    float cliffMask = SmoothStep01(0.02f, 0.18f, t) * (1f - SmoothStep01(0.82f, 1.0f, t));
                    if (p.cragStrength > 0.001f)
                    {
                        float joint = WorleyFacet(wx * p.cragScale, wz * p.cragScale, ctx.SeedX, ctx.SeedZ) - 0.40f;
                        hM += joint * p.cragStrength * 0.85f * cliffMask;
                    }

                    return Mathf.Max(0f, hM);
                }

                case StampPresetId.RockyOutcropAndScree:
                {
                    float wx = worldX + (Fbm2(worldX * 0.030f, worldZ * 0.030f, ctx.SeedX) - 0.5f) * p.horizontalWarpM * 1.5f;
                    float wz = worldZ + (Fbm2(worldX * 0.030f + 15.1f, worldZ * 0.030f - 12.6f, ctx.SeedZ) - 0.5f) * p.horizontalWarpM * 1.5f;

                    float rdx = wx - p.centerWS.x;
                    float rdz = wz - p.centerWS.z;
                    float normR = Mathf.Clamp01(Mathf.Sqrt(rdx * rdx + rdz * rdz) / ctx.RadiusM);

                    // Sharp craggy core (0..0.46) + wide concave talus/scree apron (0.46..1.0)
                    float core = Mathf.Pow(1f - SmoothStep01(0f, 0.52f, normR), 1.25f);
                    float apron = Mathf.Pow(1f - SmoothStep01(0.18f, 1.0f, normR), 2.15f) * 0.42f;
                    float hM = ctx.HeightM * Mathf.Max(core, apron);

                    float facet = WorleyFacet(wx * p.cragScale * 1.2f, wz * p.cragScale * 1.2f, ctx.SeedX, ctx.SeedZ);
                    float ridged = RidgedFbm3(wx * p.cragScale, wz * p.cragScale, ctx.SeedX + 7f, ctx.SeedZ - 4f);
                    float crag = (facet * 0.55f + ridged * 0.45f - 0.35f) * 1.4f;

                    float coreWeight = 1f - SmoothStep01(0.30f, 0.72f, normR);
                    float screeNoise = (Fbm2(wx * 0.075f, wz * 0.075f, ctx.SeedZ) - 0.5f) * 1.4f * (1f - coreWeight) * (1f - normR);
                    hM += crag * p.cragStrength * coreWeight + screeNoise;

                    return Mathf.Max(0f, hM);
                }

                // ============================================================
                // VALLEYS & PITS
                // ============================================================
                case StampPresetId.SunkenPitCrater:
                {
                    float wx = worldX + (Fbm2(worldX * 0.028f, worldZ * 0.028f, ctx.SeedX) - 0.5f) * p.horizontalWarpM * 1.6f;
                    float wz = worldZ + (Fbm2(worldX * 0.028f + 19f, worldZ * 0.028f - 14f, ctx.SeedZ) - 0.5f) * p.horizontalWarpM * 1.6f;
                    float wDist = Mathf.Sqrt((wx - p.centerWS.x) * (wx - p.centerWS.x) + (wz - p.centerWS.z) * (wz - p.centerWS.z));
                    float normR = Mathf.Clamp01(wDist / ctx.RadiusM);

                    float floorR = Mathf.Clamp(p.flatTopRatio, 0.14f, 0.55f);
                    float rimPeakR = Mathf.Lerp(floorR + 0.25f, 0.80f, 0.65f);

                    float pitDepth;
                    if (normR <= floorR)
                    {
                        float floorRough = (Fbm2(wx * 0.06f, wz * 0.06f, ctx.SeedX) - 0.5f) * 0.8f;
                        pitDepth = -ctx.HeightM + floorRough;
                        bedFactor = 1f;
                    }
                    else if (normR < rimPeakR)
                    {
                        float t = (normR - floorR) / Mathf.Max(0.05f, rimPeakR - floorR);
                        float wall = SmoothStep01(0f, 1f, t);
                        pitDepth = Mathf.Lerp(-ctx.HeightM, ctx.HeightM * 0.18f, wall);
                        float wallCrag = EvaluateCragNoise(wx, wz, p.cragScale, ctx.SeedX, ctx.SeedZ) * p.cragStrength * 0.55f * Mathf.Sin(t * Mathf.PI);
                        float strata = EvaluateStrataWave(wx, wz, ctx.RefBaseM + pitDepth, p.strataSpacingM, ctx.SeedX, ctx.SeedZ) * p.strataStrength * 0.35f * Mathf.Sin(t * Mathf.PI);
                        pitDepth += wallCrag + strata;
                        bedFactor = 1f - SmoothStep01(0f, 0.45f, t);
                    }
                    else
                    {
                        float t = (normR - rimPeakR) / Mathf.Max(0.05f, 1f - rimPeakR);
                        pitDepth = ctx.HeightM * 0.18f * (1f - SmoothStep01(0f, 1f, t));
                        bedFactor = 0f;
                    }

                    return pitDepth;
                }

                case StampPresetId.JaggedRavineGorge:
                {
                    float offset = EvaluateRiverOffsetM(p, alongM) * 0.65f;
                    float lat = Mathf.Abs(acrossM - offset);
                    float gorgeHalfW = Mathf.Max(2f, p.riverWidthM * 0.5f);
                    float outerW = gorgeHalfW + Mathf.Max(3f, p.riverBankWidthM);

                    if (lat >= outerW)
                        return 0f;

                    // V-shaped canyon cross-section
                    float u = lat / outerW;
                    float vProfile = Mathf.Pow(1f - SmoothStep01(0f, 1f, u), 1.35f);
                    float delta = -ctx.HeightM * vProfile;

                    float wallMask = Mathf.Sin(u * Mathf.PI);
                    if (p.cragStrength > 0.001f)
                        delta += EvaluateCragNoise(worldX, worldZ, p.cragScale, ctx.SeedX, ctx.SeedZ) * p.cragStrength * 0.65f * wallMask;
                    if (p.strataStrength > 0.001f)
                        delta += EvaluateStrataWave(worldX, worldZ, origM + delta, p.strataSpacingM, ctx.SeedX, ctx.SeedZ) * p.strataStrength * 0.35f * wallMask;

                    bedFactor = 1f - SmoothStep01(0f, 0.55f, u);
                    return delta;
                }

                case StampPresetId.MountainPassSaddle:
                {
                    float wx = worldX + (Fbm2(worldX * 0.025f, worldZ * 0.025f, ctx.SeedX) - 0.5f) * p.horizontalWarpM * 1.4f;
                    float wz = worldZ + (Fbm2(worldX * 0.025f + 13f, worldZ * 0.025f - 17f, ctx.SeedZ) - 0.5f) * p.horizontalWarpM * 1.4f;
                    float wdx = wx - p.centerWS.x;
                    float wdz = wz - p.centerWS.z;
                    float wAlong = wdx * ctx.CosR + wdz * ctx.SinR;
                    float wAcross = -wdx * ctx.SinR + wdz * ctx.CosR;

                    float alongNorm = Mathf.Abs(wAlong) / ctx.RadiusM;
                    float acrossNorm = Mathf.Abs(wAcross) / ctx.RadiusM;

                    // Two raised mountain flanks at acrossNorm ~ 0.52, with a traversable saddle road along acrossNorm ~ 0
                    float flankBump = Mathf.Exp(-Mathf.Pow((acrossNorm - 0.52f) / 0.28f, 2f));
                    float alongEnv = 1f - SmoothStep01(0.45f, 1.0f, alongNorm);
                    float flanksM = ctx.HeightM * flankBump * alongEnv;

                    // Gentle pass saddle arch along the center corridor
                    float passWidthNorm = Mathf.Clamp(p.flatTopRatio, 0.14f, 0.40f);
                    float passCorridor = 1f - SmoothStep01(passWidthNorm * 0.45f, passWidthNorm * 1.25f, acrossNorm);
                    float saddleArch = ctx.HeightM * 0.14f * (1f - SmoothStep01(0f, 0.85f, alongNorm));

                    float hM = Mathf.Lerp(flanksM, saddleArch, passCorridor);

                    // Add crags on the flanks only, keeping the pass corridor smooth and traversable
                    float cragMask = (1f - passCorridor) * flankBump * alongEnv;
                    if (p.cragStrength > 0.001f)
                        hM += EvaluateCragNoise(wx, wz, p.cragScale, ctx.SeedX, ctx.SeedZ) * p.cragStrength * 0.8f * cragMask;

                    return hM;
                }

                // ============================================================
                // WATER & RIVERS
                // ============================================================
                case StampPresetId.MeanderingHighlandRiver:
                case StampPresetId.RockyMountainStream:
                {
                    bool isStream = p.preset == StampPresetId.RockyMountainStream;
                    float halfW = Mathf.Max(1.0f, p.riverWidthM * 0.5f);
                    float bankW = Mathf.Max(1.0f, p.riverBankWidthM);
                    float outerW = halfW + bankW;
                    float edgeDepthFrac = isStream ? 0.70f : 0.80f;

                    float centerOffset = EvaluateRiverOffsetM(p, alongM);
                    float latDist = Mathf.Abs(acrossM - centerOffset);

                    if (latDist >= outerW)
                        return 0f;

                    if (latDist <= halfW)
                    {
                        // Continuous parabolic riverbed matching edgeDepthFrac at u = 1
                        float u = latDist / halfW;
                        float bedProfile = isStream ? (1f - 0.30f * u * u) : (1f - 0.20f * u * u);
                        float bedNoise = (Fbm2(worldX * 0.12f, worldZ * 0.12f, ctx.SeedX) - 0.5f) * (isStream ? 0.65f : 0.28f);
                        bedFactor = 1f;
                        return -ctx.HeightM * bedProfile + bedNoise;
                    }
                    else
                    {
                        // Monotonic bank rise from -HeightM * edgeDepthFrac up to 0 (zero step discontinuity)
                        float t = (latDist - halfW) / bankW;
                        float bankRise = 1f - SmoothStep01(0f, 1f, t);
                        float bankNoise = 0f;
                        if (isStream && p.cragStrength > 0.01f)
                        {
                            bankNoise = (WorleyFacet(worldX * 0.065f, worldZ * 0.065f, ctx.SeedX, ctx.SeedZ) - 0.35f) *
                                        p.cragStrength * 0.50f * Mathf.Sin(t * Mathf.PI);
                        }
                        bedFactor = 1f - SmoothStep01(0f, 0.72f, t);
                        return -ctx.HeightM * edgeDepthFrac * bankRise + bankNoise;
                    }
                }

                case StampPresetId.HighlandTarnPond:
                {
                    float wx = worldX + (Fbm2(worldX * 0.026f, worldZ * 0.026f, ctx.SeedX) - 0.5f) * p.horizontalWarpM * 1.5f;
                    float wz = worldZ + (Fbm2(worldX * 0.026f + 17.3f, worldZ * 0.026f - 11.1f, ctx.SeedZ) - 0.5f) * p.horizontalWarpM * 1.5f;
                    float wDist = Mathf.Sqrt((wx - p.centerWS.x) * (wx - p.centerWS.x) + (wz - p.centerWS.z) * (wz - p.centerWS.z));
                    float normR = Mathf.Clamp01(wDist / ctx.RadiusM);

                    float floorR = Mathf.Clamp(p.flatTopRatio, 0.15f, 0.65f);
                    float shelfR = Mathf.Min(0.86f, floorR + 0.28f);

                    float depth;
                    if (normR <= floorR)
                    {
                        float bedMicro = (Fbm2(wx * 0.08f, wz * 0.08f, ctx.SeedX) - 0.5f) * 0.35f;
                        depth = -ctx.HeightM + bedMicro;
                        bedFactor = 1f;
                    }
                    else if (normR <= shelfR)
                    {
                        float t = (normR - floorR) / Mathf.Max(0.05f, shelfR - floorR);
                        // Gentle submerged shoreline shelf
                        depth = Mathf.Lerp(-ctx.HeightM, -ctx.HeightM * 0.28f, SmoothStep01(0f, 1f, t));
                        bedFactor = Mathf.Lerp(1f, 0.65f, t);
                    }
                    else
                    {
                        float t = (normR - shelfR) / Mathf.Max(0.05f, 1f - shelfR);
                        depth = -ctx.HeightM * 0.28f * (1f - SmoothStep01(0f, 1f, t));
                        bedFactor = (1f - SmoothStep01(0f, 0.75f, t)) * 0.65f;
                    }

                    return depth;
                }

                case StampPresetId.WaterfallCliffAndPool:
                {
                    float wx = worldX + (Fbm2(worldX * 0.030f, worldZ * 0.030f, ctx.SeedX) - 0.5f) * p.horizontalWarpM * 1.1f;
                    float wz = worldZ + (Fbm2(worldX * 0.030f + 9.2f, worldZ * 0.030f - 14.5f, ctx.SeedZ) - 0.5f) * p.horizontalWarpM * 1.1f;
                    float wdx = wx - p.centerWS.x;
                    float wdz = wz - p.centerWS.z;
                    float wAlong = wdx * ctx.CosR + wdz * ctx.SinR;
                    float wAcross = -wdx * ctx.SinR + wdz * ctx.CosR;

                    float alongNorm = wAlong / ctx.RadiusM; // -1 upstream .. +1 downstream
                    float acrossNorm = Mathf.Abs(wAcross) / ctx.RadiusM;

                    // Upper plateau shelf (alongNorm < 0) dropping sharply at alongNorm ~ 0 into lower basin
                    float cliffDrop = 1f - SmoothStep01(-0.10f, 0.14f, alongNorm);
                    float upperShelfM = ctx.HeightM * 0.65f * cliffDrop * (1f - SmoothStep01(0.55f, 1.0f, acrossNorm));

                    // Feeder stream notch on the upper shelf
                    float streamHalfW = Mathf.Max(2f, p.riverWidthM * 0.45f);
                    float feederMask = (1f - SmoothStep01(streamHalfW * 0.6f, streamHalfW * 1.8f, Mathf.Abs(wAcross))) *
                                       (1f - SmoothStep01(-0.02f, 0.12f, alongNorm));
                    float feederCutM = -ctx.HeightM * 0.22f * feederMask;

                    // Plunge pool carved just below the cliff drop (centered at alongNorm ~ +0.34)
                    float poolDx = (alongNorm - 0.34f) / 0.36f;
                    float poolDz = acrossNorm / 0.42f;
                    float poolR = Mathf.Sqrt(poolDx * poolDx + poolDz * poolDz);
                    float poolMask = 1f - SmoothStep01(0.28f, 1.0f, poolR);
                    float poolCutM = -ctx.HeightM * 0.45f * poolMask;

                    // Outflow channel exiting downstream
                    float outflowMask = (1f - SmoothStep01(streamHalfW * 0.5f, streamHalfW * 1.7f, Mathf.Abs(wAcross))) *
                                        SmoothStep01(0.25f, 0.55f, alongNorm) * (1f - SmoothStep01(0.75f, 1.0f, alongNorm));
                    float outflowCutM = -ctx.HeightM * 0.20f * outflowMask;

                    float hM = upperShelfM + feederCutM + Mathf.Min(poolCutM, outflowCutM);

                    // Rocky cliff face facets & strata on the drop zone
                    float cliffFaceMask = Mathf.Exp(-Mathf.Pow((alongNorm - 0.02f) / 0.16f, 2f)) * (1f - SmoothStep01(0.65f, 1.0f, acrossNorm));
                    if (p.cragStrength > 0.001f)
                        hM += EvaluateCragNoise(wx, wz, p.cragScale, ctx.SeedX, ctx.SeedZ) * p.cragStrength * 0.75f * cliffFaceMask;
                    if (p.strataStrength > 0.001f)
                        hM += EvaluateStrataWave(wx, wz, ctx.RefBaseM + hM, p.strataSpacingM, ctx.SeedX, ctx.SeedZ) * p.strataStrength * 0.55f * cliffFaceMask;

                    bedFactor = Mathf.Clamp01(Mathf.Max(feederMask, Mathf.Max(poolMask, outflowMask)));
                    return hM;
                }

                // ============================================================
                // PLAINS & HILLS
                // ============================================================
                case StampPresetId.RollingHighlandMeadow:
                {
                    float freq = Mathf.Max(0.004f, p.landFrequency);
                    float wx = worldX + (Fbm2(worldX * freq * 0.6f, worldZ * freq * 0.6f, ctx.SeedX + 9.4f) - 0.5f) * 18f;
                    float wz = worldZ + (Fbm2(worldX * freq * 0.6f + 13f, worldZ * freq * 0.6f - 7f, ctx.SeedZ - 4.2f) - 0.5f) * 18f;
                    float hill = Fbm2(wx * freq, wz * freq, ctx.SeedX) * 2f - 1f;
                    float micro = (Mathf.PerlinNoise(worldX * 0.085f + ctx.SeedZ, worldZ * 0.085f - ctx.SeedX) - 0.5f) * p.landRoughness * 0.9f;
                    return hill * ctx.HeightM + micro;
                }

                case StampPresetId.ForestGladeAndHollows:
                {
                    float freq = Mathf.Max(0.004f, p.landFrequency);
                    float mound = (Fbm2(worldX * freq, worldZ * freq, ctx.SeedX) - 0.5f) * 2f;
                    float hollowCell = 1f - WorleyFacet(worldX * freq * 1.15f, worldZ * freq * 1.15f, ctx.SeedX + 3.1f, ctx.SeedZ - 5.4f);
                    float hollowDip = Mathf.Pow(Mathf.Clamp01(hollowCell), 2.2f) * 0.85f;
                    float micro = (Fbm2(worldX * 0.11f, worldZ * 0.11f, ctx.SeedZ + 19f) - 0.5f) * p.landRoughness * 1.35f;
                    return (mound * 0.85f - hollowDip * 0.55f) * ctx.HeightM + micro;
                }

                case StampPresetId.MoorlandRidgesAndSwales:
                {
                    float freq = Mathf.Max(0.004f, p.landFrequency);
                    float warp = (Fbm2(worldX * 0.018f, worldZ * 0.018f, ctx.SeedX + 5.5f) - 0.5f) * 14f;
                    float ridge = RidgedFbm3((alongM * 0.35f) * freq, (acrossM + warp) * freq * 1.65f, ctx.SeedX, ctx.SeedZ);
                    float swale = Mathf.Sin((acrossM + warp * 0.7f) * freq * 4.2f) * 0.35f;
                    float micro = (Mathf.PerlinNoise(worldX * 0.09f - ctx.SeedX, worldZ * 0.09f + ctx.SeedZ) - 0.5f) * p.landRoughness * 1.1f;
                    return ((ridge - 0.42f) * 1.35f + swale) * ctx.HeightM + micro;
                }

                case StampPresetId.TerracedHillside:
                {
                    float freq = Mathf.Max(0.004f, p.landFrequency);
                    float step = Mathf.Max(0.8f, p.terraceStepM);
                    float noiseBreak = (Fbm2(worldX * freq, worldZ * freq, ctx.SeedX) - 0.5f) * step * 0.65f;
                    float coord = (origM + noiseBreak) / step;
                    float fl = Mathf.Floor(coord);
                    float fr = coord - fl;
                    float smoothFr = SmoothStep01(0.18f, 0.82f, fr);
                    float terracedM = (fl + smoothFr) * step;
                    float micro = (Mathf.PerlinNoise(worldX * 0.08f + ctx.SeedX, worldZ * 0.08f + ctx.SeedZ) - 0.5f) * p.landRoughness * 0.7f;
                    float gentleWave = (Fbm2(worldX * 0.022f, worldZ * 0.022f, ctx.SeedZ) - 0.5f) * ctx.HeightM * 0.35f;
                    return (terracedM - origM) + micro + gentleWave;
                }

                default:
                    return 0f;
            }
        }

        // ====================================================================
        // Naturalize Existing Presets (Cliff Naturalizer & Smooth/Erode Blend)
        // ====================================================================

        private static void EvaluateNaturalizeCliffField(
            float[,] origH,
            float[,] workH,
            float[,] workMask,
            int w,
            int h,
            float originWorldX,
            float originWorldZ,
            float cellSizeX,
            float cellSizeZ,
            float terrainBaseY,
            float heightScale,
            float invHeightScale,
            EvalContext ctx,
            out float[,] topProtectMask)
        {
            StampParams p = ctx.P;
            float[,] slopeDeg = ComputeSlopeMap(origH, w, h, cellSizeX, cellSizeZ, heightScale);

            float[,] regionMask = new float[h, w];
            topProtectMask = new float[h, w];
            bool[,] isProtectedTop = new bool[h, w];

            float statsRadius = ctx.RadiusM * 0.85f;
            float minH = float.MaxValue;
            float maxH = float.MinValue;

            for (int y = 0; y < h; y++)
            {
                float dz = (originWorldZ + y * cellSizeZ) - p.centerWS.z;
                for (int x = 0; x < w; x++)
                {
                    float dx = (originWorldX + x * cellSizeX) - p.centerWS.x;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);

                    regionMask[y, x] = 1f - SmoothStep01(ctx.InnerFalloffR, ctx.RadiusM, dist);
                    if (dist <= statsRadius)
                    {
                        float hv = origH[y, x];
                        if (hv < minH) minH = hv;
                        if (hv > maxH) maxH = hv;
                    }
                }
            }

            float reliefH = maxH >= minH ? (maxH - minH) : 0f;
            bool hasRelief = reliefH * heightScale > 2.5f;
            float plateauElevationCutoff = minH + reliefH * 0.55f;

            bool anyProtectedTop = false;
            for (int y = 0; y < h; y++)
            {
                float dz = (originWorldZ + y * cellSizeZ) - p.centerWS.z;
                for (int x = 0; x < w; x++)
                {
                    float dx = (originWorldX + x * cellSizeX) - p.centerWS.x;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);

                    bool autoTop = p.autoDetectFlatTops && hasRelief &&
                                   slopeDeg[y, x] <= p.flatSlopeThresholdDeg &&
                                   origH[y, x] >= plateauElevationCutoff;

                    bool manualPad = p.useManualSafePlatform && p.safePlatformRadius > 0.01f && dist <= p.safePlatformRadius;

                    if (autoTop || manualPad)
                    {
                        isProtectedTop[y, x] = true;
                        anyProtectedTop = true;
                    }
                }
            }

            // 2-pass Chamfer Euclidean distance transform (in world meters) + nearest rim height
            float[,] distFromPlateauM = new float[h, w];
            float[,] nearestPlateauH = new float[h, w];
            const float infDist = 1e9f;

            if (anyProtectedTop)
            {
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        distFromPlateauM[y, x] = isProtectedTop[y, x] ? 0f : infDist;
                        nearestPlateauH[y, x] = origH[y, x];
                    }
                }

                float diagDist = Mathf.Sqrt(cellSizeX * cellSizeX + cellSizeZ * cellSizeZ);

                // Forward pass
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float bestD = distFromPlateauM[y, x];
                        float bestH = nearestPlateauH[y, x];

                        if (x > 0)
                        {
                            float cand = distFromPlateauM[y, x - 1] + cellSizeX;
                            if (cand < bestD) { bestD = cand; bestH = nearestPlateauH[y, x - 1]; }
                        }
                        if (y > 0)
                        {
                            float cand = distFromPlateauM[y - 1, x] + cellSizeZ;
                            if (cand < bestD) { bestD = cand; bestH = nearestPlateauH[y - 1, x]; }

                            if (x > 0)
                            {
                                float candDL = distFromPlateauM[y - 1, x - 1] + diagDist;
                                if (candDL < bestD) { bestD = candDL; bestH = nearestPlateauH[y - 1, x - 1]; }
                            }
                            if (x < w - 1)
                            {
                                float candDR = distFromPlateauM[y - 1, x + 1] + diagDist;
                                if (candDR < bestD) { bestD = candDR; bestH = nearestPlateauH[y - 1, x + 1]; }
                            }
                        }

                        distFromPlateauM[y, x] = bestD;
                        nearestPlateauH[y, x] = bestH;
                    }
                }

                // Backward pass
                for (int y = h - 1; y >= 0; y--)
                {
                    for (int x = w - 1; x >= 0; x--)
                    {
                        float bestD = distFromPlateauM[y, x];
                        float bestH = nearestPlateauH[y, x];

                        if (x < w - 1)
                        {
                            float cand = distFromPlateauM[y, x + 1] + cellSizeX;
                            if (cand < bestD) { bestD = cand; bestH = nearestPlateauH[y, x + 1]; }
                        }
                        if (y < h - 1)
                        {
                            float cand = distFromPlateauM[y + 1, x] + cellSizeZ;
                            if (cand < bestD) { bestD = cand; bestH = nearestPlateauH[y + 1, x]; }

                            if (x < w - 1)
                            {
                                float candUR = distFromPlateauM[y + 1, x + 1] + diagDist;
                                if (candUR < bestD) { bestD = candUR; bestH = nearestPlateauH[y + 1, x + 1]; }
                            }
                            if (x > 0)
                            {
                                float candUL = distFromPlateauM[y + 1, x - 1] + diagDist;
                                if (candUL < bestD) { bestD = candUL; bestH = nearestPlateauH[y + 1, x - 1]; }
                            }
                        }

                        distFromPlateauM[y, x] = bestD;
                        nearestPlateauH[y, x] = bestH;
                    }
                }

                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float d = distFromPlateauM[y, x];
                        topProtectMask[y, x] = (isProtectedTop[y, x] || d <= 0.01f)
                            ? 0f
                            : SmoothStep01(0.5f, 4.5f, d);
                        workMask[y, x] = regionMask[y, x] * topProtectMask[y, x];
                    }
                }
            }
            else
            {
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        distFromPlateauM[y, x] = infDist;
                        nearestPlateauH[y, x] = origH[y, x];
                        topProtectMask[y, x] = 1f;
                        workMask[y, x] = regionMask[y, x];
                    }
                }
            }

            float overallStrength = Mathf.Max(0f, p.strength);

            // 1. Buttress / Spur Extrusion
            if (p.buttressExpansion > 0.001f && hasRelief && anyProtectedTop)
            {
                float blendBase = Mathf.Clamp01(p.buttressExpansion * 0.72f * overallStrength);
                float steepAngle = Mathf.Clamp(p.buttressSlopeDeg * 1.45f, 12f, 75f);
                float gentleAngle = Mathf.Clamp(p.buttressSlopeDeg * 0.72f, 12f, 75f);

                for (int y = 0; y < h; y++)
                {
                    float worldZ = originWorldZ + y * cellSizeZ;
                    float dz = worldZ - p.centerWS.z;

                    for (int x = 0; x < w; x++)
                    {
                        float eff = workMask[y, x];
                        float distEdge = distFromPlateauM[y, x];
                        if (eff <= 0.001f || distEdge <= 0.01f || distEdge >= infDist * 0.5f)
                            continue;

                        float worldX = originWorldX + x * cellSizeX;
                        float dx = worldX - p.centerWS.x;
                        float radialDist = Mathf.Sqrt(dx * dx + dz * dz);
                        float dirX = radialDist > 0.001f ? dx / radialDist : 1f;
                        float dirZ = radialDist > 0.001f ? dz / radialDist : 0f;

                        float ang1 = Mathf.PerlinNoise(dirX * 2.6f + ctx.SeedX, dirZ * 2.6f + ctx.SeedZ);
                        float ang2 = Mathf.PerlinNoise(dirX * 5.4f - ctx.SeedZ * 0.7f, dirZ * 5.4f + ctx.SeedX * 0.6f);
                        float worldRidged = RidgedFbm3(worldX * 0.022f, worldZ * 0.022f, ctx.SeedX + 3.7f, ctx.SeedZ - 5.1f);
                        float spur01 = Mathf.Clamp01(ang1 * 0.48f + ang2 * 0.27f + worldRidged * 0.25f);

                        float localAngleDeg = Mathf.Lerp(steepAngle, gentleAngle, spur01);
                        float dropM = distEdge * Mathf.Tan(localAngleDeg * Mathf.Deg2Rad);
                        float undulationM = (Fbm2(worldX * 0.055f, worldZ * 0.055f, ctx.SeedX + 19.2f) - 0.5f) *
                                            3.6f * SmoothStep01(2f, 12f, distEdge);

                        float targetH = nearestPlateauH[y, x] - (dropM - undulationM) * invHeightScale;
                        if (targetH > workH[y, x])
                            workH[y, x] = Mathf.Lerp(workH[y, x], targetH, blendBase * eff);
                    }
                }
            }

            // 2. True 2D Horizontal Domain Warping
            if (p.horizontalWarpM > 0.01f)
            {
                float[,] preWarpH = (float[,])workH.Clone();
                float invCellX = 1f / Mathf.Max(0.0001f, cellSizeX);
                float invCellZ = 1f / Mathf.Max(0.0001f, cellSizeZ);
                const float warpFreq = 0.028f;

                for (int y = 0; y < h; y++)
                {
                    float worldZ = originWorldZ + y * cellSizeZ;
                    float dz = worldZ - p.centerWS.z;

                    for (int x = 0; x < w; x++)
                    {
                        float eff = workMask[y, x];
                        if (eff <= 0.0001f)
                            continue;

                        float worldX = originWorldX + x * cellSizeX;
                        float dx = worldX - p.centerWS.x;
                        float radialDist = Mathf.Sqrt(dx * dx + dz * dz);
                        float dirX = radialDist > 0.001f ? dx / radialDist : 0f;
                        float dirZ = radialDist > 0.001f ? dz / radialDist : 0f;

                        float fbmWX = Fbm2(worldX * warpFreq + 7.1f, worldZ * warpFreq - 13.4f, ctx.SeedX) * 2f - 1f;
                        float fbmWZ = Fbm2(worldX * warpFreq - 19.7f, worldZ * warpFreq + 23.2f, ctx.SeedZ) * 2f - 1f;
                        float angBreak = Mathf.PerlinNoise(dirX * 3.1f + ctx.SeedX * 0.5f, dirZ * 3.1f - ctx.SeedZ * 0.5f) * 2f - 1f;

                        float ampM = p.horizontalWarpM * overallStrength * eff;
                        float wxM = (fbmWX * 0.78f + dirX * angBreak * 0.22f) * ampM;
                        float wzM = (fbmWZ * 0.78f + dirZ * angBreak * 0.22f) * ampM;

                        float sampleX = Mathf.Clamp(x - wxM * invCellX, 0f, w - 1.001f);
                        float sampleY = Mathf.Clamp(y - wzM * invCellZ, 0f, h - 1.001f);
                        workH[y, x] = SampleBilinear(preWarpH, w, h, sampleX, sampleY);
                    }
                }
            }

            // 3. Worley Rock Facets + Ridged Crags + Tilted Geological Strata
            float[,] warpedSlope = ComputeSlopeMap(workH, w, h, cellSizeX, cellSizeZ, heightScale);
            float warpScale = p.cragScale * 0.44f;

            for (int y = 0; y < h; y++)
            {
                float worldZ = originWorldZ + y * cellSizeZ;

                for (int x = 0; x < w; x++)
                {
                    float eff = workMask[y, x];
                    if (eff <= 0.0001f)
                        continue;

                    float worldX = originWorldX + x * cellSizeX;
                    float localSlope = warpedSlope[y, x];
                    float deltaM = 0f;

                    if (p.cragStrength > 0.001f)
                    {
                        float warpX = (Fbm2(worldX * warpScale, worldZ * warpScale, ctx.SeedX) - 0.5f) * 24f;
                        float warpZ = (Fbm2(worldX * warpScale + 29.3f, worldZ * warpScale - 17.8f, ctx.SeedZ) - 0.5f) * 24f;
                        float wx = worldX + warpX;
                        float wz = worldZ + warpZ;

                        float crag = EvaluateCragNoise(wx, wz, p.cragScale, ctx.SeedX, ctx.SeedZ);
                        float flankWeight = SmoothStep01(14f, 38f, localSlope);
                        deltaM += crag * p.cragStrength * flankWeight * overallStrength;
                    }

                    if (p.strataStrength > 0.001f)
                    {
                        float worldY = terrainBaseY + (workH[y, x] + deltaM * invHeightScale) * heightScale;
                        float shelf = EvaluateStrataWave(worldX, worldZ, worldY, p.strataSpacingM, ctx.SeedX, ctx.SeedZ);
                        float cliffWeight = SmoothStep01(18f, 40f, localSlope);
                        deltaM += shelf * p.strataStrength * 0.42f * cliffWeight * overallStrength;
                    }

                    if (p.invert)
                        deltaM = -deltaM;

                    workH[y, x] = Mathf.Clamp01(workH[y, x] + (deltaM * eff) * invHeightScale);
                }
            }
        }

        private static void EvaluateSmoothAndErodeField(
            float[,] origH,
            float[,] workH,
            float[,] workMask,
            int w,
            int h,
            float originWorldX,
            float originWorldZ,
            float cellSizeX,
            float cellSizeZ,
            float heightScale,
            float invHeightScale,
            EvalContext ctx)
        {
            StampParams p = ctx.P;
            bool useSafe = p.useManualSafePlatform && p.safePlatformRadius > 0.01f;

            for (int y = 0; y < h; y++)
            {
                float dz = (originWorldZ + y * cellSizeZ) - p.centerWS.z;
                for (int x = 0; x < w; x++)
                {
                    float dx = (originWorldX + x * cellSizeX) - p.centerWS.x;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    float radialMask = 1f - SmoothStep01(ctx.InnerFalloffR, ctx.RadiusM, dist);
                    float safeMask = useSafe ? SmoothStep01(p.safePlatformRadius, p.safePlatformRadius + 6f, dist) : 1f;
                    workMask[y, x] = radialMask * safeMask;
                }
            }

            // Separable 3-tap Gaussian smoothing passes
            int passes = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(2f, 8f, Mathf.Clamp01(p.strength))), 1, 10);
            float[,] tmp = new float[h, w];

            for (int pass = 0; pass < passes; pass++)
            {
                // Horizontal pass
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        int xL = Mathf.Max(0, x - 1);
                        int xR = Mathf.Min(w - 1, x + 1);
                        tmp[y, x] = workH[y, xL] * 0.25f + workH[y, x] * 0.50f + workH[y, xR] * 0.25f;
                    }
                }

                // Vertical pass (blended by workMask)
                for (int y = 0; y < h; y++)
                {
                    int yD = Mathf.Max(0, y - 1);
                    int yU = Mathf.Min(h - 1, y + 1);
                    for (int x = 0; x < w; x++)
                    {
                        float eff = workMask[y, x];
                        if (eff <= 0.0001f)
                            continue;

                        float smoothed = tmp[yD, x] * 0.25f + tmp[y, x] * 0.50f + tmp[yU, x] * 0.25f;
                        workH[y, x] = Mathf.Lerp(workH[y, x], smoothed, eff);
                    }
                }
            }

            // Subtle micro-weathering breakup so smoothed areas never look plastic
            if (p.landRoughness > 0.001f)
            {
                float microAmpM = p.landRoughness * 0.75f * Mathf.Clamp(p.strength, 0f, 2f);
                for (int y = 0; y < h; y++)
                {
                    float worldZ = originWorldZ + y * cellSizeZ;
                    for (int x = 0; x < w; x++)
                    {
                        float eff = workMask[y, x];
                        if (eff <= 0.0001f)
                            continue;

                        float worldX = originWorldX + x * cellSizeX;
                        float n = (Fbm2(worldX * 0.085f, worldZ * 0.085f, ctx.SeedX) - 0.5f) * microAmpM;
                        workH[y, x] = Mathf.Clamp01(workH[y, x] + (n * eff) * invHeightScale);
                    }
                }
            }
        }

        // ====================================================================
        // Localized Thermal Scree & Mini Hydraulic Erosion
        // ====================================================================

        private static void RunLocalThermalScree(
            float[,] h,
            float[,] effectMask,
            int w,
            int hSize,
            float cellSizeX,
            float cellSizeZ,
            float heightScale,
            int iterations,
            float angleDeg)
        {
            float avgCell = (cellSizeX + cellSizeZ) * 0.5f;
            float talusH = Mathf.Tan(Mathf.Clamp(angleDeg, 10f, 75f) * Mathf.Deg2Rad) * avgCell / heightScale;
            float diagTalusH = talusH * 1.4142135f;
            const float thermalRate = 0.34f;

            float[,] delta = new float[hSize, w];
            int[] ox = { -1, 1, 0, 0, -1, 1, -1, 1 };
            int[] oy = { 0, 0, -1, 1, -1, -1, 1, 1 };

            for (int iter = 0; iter < iterations; iter++)
            {
                System.Array.Clear(delta, 0, delta.Length);

                for (int y = 1; y < hSize - 1; y++)
                {
                    for (int x = 1; x < w - 1; x++)
                    {
                        float maskC = effectMask[y, x];
                        if (maskC <= 0.001f)
                            continue;

                        float hc = h[y, x];
                        float maxDiff = 0f;
                        float totalExcess = 0f;

                        for (int n = 0; n < 8; n++)
                        {
                            int nx = x + ox[n];
                            int ny = y + oy[n];
                            if (effectMask[ny, nx] <= 0.001f)
                                continue;

                            float thresh = n < 4 ? talusH : diagTalusH;
                            float diff = hc - h[ny, nx];
                            if (diff > thresh)
                            {
                                totalExcess += diff - thresh;
                                if (diff > maxDiff)
                                    maxDiff = diff;
                            }
                        }

                        if (totalExcess <= 0.000001f)
                            continue;

                        float moveTotal = (maxDiff - talusH) * 0.5f * thermalRate * maskC;
                        if (moveTotal <= 0f)
                            continue;

                        for (int n = 0; n < 8; n++)
                        {
                            int nx = x + ox[n];
                            int ny = y + oy[n];
                            float maskN = effectMask[ny, nx];
                            if (maskN <= 0.001f)
                                continue;

                            float thresh = n < 4 ? talusH : diagTalusH;
                            float diff = hc - h[ny, nx];
                            if (diff > thresh)
                            {
                                float share = ((diff - thresh) / totalExcess) * moveTotal * maskN;
                                delta[y, x] -= share;
                                delta[ny, nx] += share;
                            }
                        }
                    }
                }

                for (int y = 1; y < hSize - 1; y++)
                    for (int x = 1; x < w - 1; x++)
                        h[y, x] = Mathf.Clamp01(h[y, x] + delta[y, x]);
            }
        }

        private static void RunLocalMiniHydraulic(
            float[,] h,
            float[,] effectMask,
            int w,
            int hSize,
            Vector3 tPos,
            int xMin,
            int yMin,
            float cellSizeX,
            float cellSizeZ,
            float heightScale,
            Vector3 centerWS,
            float radiusM,
            float strength,
            int droplets,
            int rngSeed)
        {
            var rng = new System.Random(rngSeed ^ 0x51A7F3);
            const int maxSteps = 28;
            const float inertia = 0.08f;
            const float capacityFactor = 4.2f;
            const float minCapacity = 0.00015f;
            const float erodeSpeed = 0.22f;
            const float depositSpeed = 0.18f;
            const float evaporateSpeed = 0.035f;
            const float gravity = 4.0f;

            float strengthScale = 0.35f * Mathf.Clamp(strength, 0.1f, 2f);
            float spawnR = radiusM * 0.85f;
            float invCellX = 1f / Mathf.Max(0.0001f, cellSizeX);
            float invCellZ = 1f / Mathf.Max(0.0001f, cellSizeZ);

            for (int d = 0; d < droplets; d++)
            {
                float angle = (float)(rng.NextDouble() * System.Math.PI * 2.0);
                float rad = Mathf.Sqrt((float)rng.NextDouble()) * spawnR;
                float worldX = centerWS.x + Mathf.Cos(angle) * rad;
                float worldZ = centerWS.z + Mathf.Sin(angle) * rad;

                float px = (worldX - tPos.x) * invCellX - xMin;
                float py = (worldZ - tPos.z) * invCellZ - yMin;

                if (px < 1.5f || px >= w - 2.5f || py < 1.5f || py >= hSize - 2.5f)
                    continue;

                float dirX = 0f;
                float dirY = 0f;
                float speed = 1f;
                float water = 1f;
                float sediment = 0f;

                for (int step = 0; step < maxSteps; step++)
                {
                    int cx = (int)px;
                    int cy = (int)py;
                    if (cx < 1 || cx >= w - 2 || cy < 1 || cy >= hSize - 2)
                        break;

                    float mask = effectMask[cy, cx];
                    if (mask <= 0.01f)
                        break;

                    float fx = px - cx;
                    float fy = py - cy;

                    float h00 = h[cy, cx];
                    float h10 = h[cy, cx + 1];
                    float h01 = h[cy + 1, cx];
                    float h11 = h[cy + 1, cx + 1];

                    float gradX = (h10 - h00) * (1f - fy) + (h11 - h01) * fy;
                    float gradY = (h01 - h00) * (1f - fx) + (h11 - h10) * fx;
                    float heightOld = h00 * (1f - fx) * (1f - fy) + h10 * fx * (1f - fy) + h01 * (1f - fx) * fy + h11 * fx * fy;

                    dirX = dirX * inertia - gradX * (1f - inertia);
                    dirY = dirY * inertia - gradY * (1f - inertia);
                    float len = Mathf.Sqrt(dirX * dirX + dirY * dirY);
                    if (len < 0.00001f)
                    {
                        float randA = (float)(rng.NextDouble() * System.Math.PI * 2.0);
                        dirX = Mathf.Cos(randA);
                        dirY = Mathf.Sin(randA);
                    }
                    else
                    {
                        dirX /= len;
                        dirY /= len;
                    }

                    float npx = px + dirX;
                    float npy = py + dirY;
                    if (npx < 1.5f || npx >= w - 2.5f || npy < 1.5f || npy >= hSize - 2.5f)
                        break;

                    float heightNew = SampleBilinear(h, w, hSize, npx, npy);
                    float deltaH = heightNew - heightOld;
                    float capacity = Mathf.Max(-deltaH * speed * water * capacityFactor, minCapacity);

                    if (sediment > capacity || deltaH > 0f)
                    {
                        float amountToDeposit = deltaH > 0f
                            ? Mathf.Min(deltaH, sediment)
                            : (sediment - capacity) * depositSpeed;
                        amountToDeposit *= mask * strengthScale;
                        sediment -= amountToDeposit;

                        h[cy, cx] += amountToDeposit * (1f - fx) * (1f - fy);
                        h[cy, cx + 1] += amountToDeposit * fx * (1f - fy);
                        h[cy + 1, cx] += amountToDeposit * (1f - fx) * fy;
                        h[cy + 1, cx + 1] += amountToDeposit * fx * fy;
                    }
                    else
                    {
                        float amountToErode = Mathf.Min((capacity - sediment) * erodeSpeed, -deltaH) * mask * strengthScale;
                        sediment += amountToErode;

                        h[cy, cx] -= amountToErode * 0.44f;
                        h[cy, cx - 1] -= amountToErode * 0.14f;
                        h[cy, cx + 1] -= amountToErode * 0.14f;
                        h[cy - 1, cx] -= amountToErode * 0.14f;
                        h[cy + 1, cx] -= amountToErode * 0.14f;
                    }

                    speed = Mathf.Sqrt(Mathf.Max(0.01f, speed * speed + deltaH * gravity * heightScale * 0.01f));
                    water *= (1f - evaporateSpeed);
                    px = npx;
                    py = npy;
                }
            }
        }

        // ====================================================================
        // Local Splatmap Auto-Repaint (Rock on Cliffs, Mud/Pebbles in Beds, Grass on Flats)
        // ====================================================================

        private static bool RepaintLocalAlphamap(
            Terrain terrain,
            TerrainData data,
            float[,] subHMap,
            float[,] blendMask,
            float[,] bedMask,
            Vector3 centerWS,
            float radiusM,
            int seed,
            int hmXMin,
            int hmYMin,
            int subW,
            int subH,
            float cellSizeX,
            float cellSizeZ,
            float heightScale)
        {
            int layerCount = data.alphamapLayers;
            if (layerCount < 2)
                return false;

            DetectLayerRoles(data.terrainLayers, out int grassIdx, out int rockIdx, out int mudIdx, out int patchIdx);

            int alphaW = data.alphamapWidth;
            int alphaH = data.alphamapHeight;
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = data.size;

            float localCenterX = centerWS.x - tPos.x;
            float localCenterZ = centerWS.z - tPos.z;

            float normXMin = Mathf.Clamp01((localCenterX - radiusM) / Mathf.Max(0.0001f, tSize.x));
            float normXMax = Mathf.Clamp01((localCenterX + radiusM) / Mathf.Max(0.0001f, tSize.x));
            float normZMin = Mathf.Clamp01((localCenterZ - radiusM) / Mathf.Max(0.0001f, tSize.z));
            float normZMax = Mathf.Clamp01((localCenterZ + radiusM) / Mathf.Max(0.0001f, tSize.z));

            int axMin = Mathf.Clamp(Mathf.FloorToInt(normXMin * (alphaW - 1)), 0, alphaW - 1);
            int axMax = Mathf.Clamp(Mathf.CeilToInt(normXMax * (alphaW - 1)), 0, alphaW - 1);
            int ayMin = Mathf.Clamp(Mathf.FloorToInt(normZMin * (alphaH - 1)), 0, alphaH - 1);
            int ayMax = Mathf.Clamp(Mathf.CeilToInt(normZMax * (alphaH - 1)), 0, alphaH - 1);

            int aSubW = axMax - axMin + 1;
            int aSubH = ayMax - ayMin + 1;
            if (aSubW <= 0 || aSubH <= 0)
                return false;

            float[,,] alpha = data.GetAlphamaps(axMin, ayMin, aSubW, aSubH);
            float[] targetW = new float[layerCount];

            int hmLast = data.heightmapResolution - 1;
            float curScale = heightScale / Mathf.Max(0.01f, (cellSizeX + cellSizeZ) * 0.5f);
            float seedF = seed * 0.173f;

            for (int ay = 0; ay < aSubH; ay++)
            {
                float normY = alphaH > 1 ? (ayMin + ay) / (float)(alphaH - 1) : 0f;
                float worldZ = tPos.z + normY * tSize.z;
                int hy = Mathf.Clamp(Mathf.RoundToInt(normY * hmLast - hmYMin), 0, subH - 1);
                int hyD = Mathf.Max(0, hy - 1);
                int hyU = Mathf.Min(subH - 1, hy + 1);

                for (int ax = 0; ax < aSubW; ax++)
                {
                    float normX = alphaW > 1 ? (axMin + ax) / (float)(alphaW - 1) : 0f;
                    float worldX = tPos.x + normX * tSize.x;
                    int hx = Mathf.Clamp(Mathf.RoundToInt(normX * hmLast - hmXMin), 0, subW - 1);
                    int hxL = Mathf.Max(0, hx - 1);
                    int hxR = Mathf.Min(subW - 1, hx + 1);

                    float blend = blendMask[hy, hx];
                    if (blend <= 0.001f)
                        continue;

                    float hC = subHMap[hy, hx];
                    float hL = subHMap[hy, hxL];
                    float hR = subHMap[hy, hxR];
                    float hD = subHMap[hyD, hx];
                    float hU = subHMap[hyU, hx];

                    float dX = (hR - hL) * heightScale / Mathf.Max(0.0001f, (hxR - hxL) * cellSizeX);
                    float dZ = (hU - hD) * heightScale / Mathf.Max(0.0001f, (hyU - hyD) * cellSizeZ);
                    Vector3 normal = new Vector3(-dX, 1f, -dZ).normalized;
                    float slope = Mathf.Acos(Mathf.Clamp(normal.y, 0f, 1f)) * Mathf.Rad2Deg;

                    float avgN = (hL + hR + hD + hU) * 0.25f;
                    float curvature = Mathf.Clamp((avgN - hC) * curScale * 18f, -1f, 1f);
                    float concavity = Mathf.Max(0f, curvature);
                    float convexity = Mathf.Max(0f, -curvature);

                    float noise = Fbm2(worldX * 0.045f, worldZ * 0.045f, seedF);
                    float perturbedSlope = slope + (noise - 0.5f) * 10f;

                    float wRock = SmoothStep01(20f, 36f, perturbedSlope);
                    wRock = Mathf.Clamp01(wRock + convexity * 0.65f * Mathf.Lerp(0.4f, 1f, noise));

                    float flatRemain = 1f - wRock;
                    float wMud = mudIdx >= 0
                        ? Mathf.Clamp01(concavity * 0.85f * Mathf.Lerp(0.65f, 1.25f, noise)) * Mathf.Lerp(0.35f, 1f, flatRemain)
                        : 0f;

                    float wPatch = patchIdx >= 0
                        ? SmoothStep01(0.42f, 0.72f, noise) * Mathf.Max(0f, flatRemain - wMud * 0.7f)
                        : 0f;

                    float wGrass = Mathf.Max(0f, flatRemain - wMud * 0.8f - wPatch * 0.85f);

                    if (bedMask != null)
                    {
                        float rMask = bedMask[hy, hx];
                        if (rMask > 0.05f)
                        {
                            float steepBank = SmoothStep01(22f, 40f, slope);
                            float rMud = rMask * (1f - steepBank * 0.7f);
                            float rRock = rMask * steepBank;
                            if (mudIdx >= 0)
                                wMud = Mathf.Clamp01(Mathf.Lerp(wMud, 1f, rMud * 0.92f));
                            else
                                wRock = Mathf.Clamp01(Mathf.Lerp(wRock, 0.90f, rMask * 0.85f));
                            wRock = Mathf.Clamp01(Mathf.Lerp(wRock, 0.88f, rRock * 0.85f));
                            wGrass *= (1f - rMask * 0.90f);
                            wPatch *= (1f - rMask * 0.85f);
                        }
                    }

                    for (int l = 0; l < layerCount; l++)
                        targetW[l] = 0f;

                    targetW[grassIdx] += wGrass;
                    targetW[rockIdx] += wRock;
                    if (mudIdx >= 0) targetW[mudIdx] += wMud;
                    if (patchIdx >= 0) targetW[patchIdx] += wPatch;

                    float sum = 0f;
                    for (int l = 0; l < layerCount; l++)
                    {
                        float mixed = Mathf.Lerp(alpha[ay, ax, l], targetW[l], blend);
                        targetW[l] = Mathf.Max(0f, mixed);
                        sum += targetW[l];
                    }

                    if (sum > 0.0001f)
                    {
                        float invSum = 1f / sum;
                        for (int l = 0; l < layerCount; l++)
                            alpha[ay, ax, l] = targetW[l] * invSum;
                    }
                }
            }

            data.SetAlphamaps(axMin, ayMin, alpha);
            return true;
        }

        private static void DetectLayerRoles(
            TerrainLayer[] layers,
            out int grassIdx,
            out int rockIdx,
            out int mudIdx,
            out int patchIdx)
        {
            grassIdx = 0;
            rockIdx = layers != null && layers.Length > 2 ? 2 : (layers != null && layers.Length > 1 ? 1 : 0);
            mudIdx = layers != null && layers.Length > 3 ? 3 : -1;
            patchIdx = layers != null && layers.Length > 1 ? 1 : -1;

            if (layers == null || layers.Length == 0)
                return;

            int foundGrass = -1;
            int foundRock = -1;
            int foundMud = -1;
            int foundPatch = -1;

            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i] == null)
                    continue;
                string n = layers[i].name.ToLowerInvariant();

                if (foundRock < 0 && (n.Contains("rock") || n.Contains("cliff") || n.Contains("stone") || n.Contains("crag")))
                    foundRock = i;
                else if (foundMud < 0 && (n.Contains("mud") || n.Contains("pebble") || n.Contains("dirt") || n.Contains("gully") || n.Contains("sand") || n.Contains("gravel")))
                    foundMud = i;
                else if (foundGrass < 0 && (n.Contains("grass") || n.Contains("meadow") || n.Contains("turf")))
                    foundGrass = i;
                else if (foundPatch < 0 && (n.Contains("heather") || n.Contains("soil") || n.Contains("dry") || n.Contains("moss")))
                    foundPatch = i;
            }

            if (foundGrass >= 0) grassIdx = foundGrass;
            if (foundRock >= 0) rockIdx = foundRock;
            if (foundMud >= 0) mudIdx = foundMud;
            if (foundPatch >= 0 && foundPatch != grassIdx && foundPatch != rockIdx && foundPatch != mudIdx)
                patchIdx = foundPatch;
            else if (patchIdx == rockIdx || patchIdx == grassIdx || patchIdx == mudIdx)
                patchIdx = -1;
        }

        // ====================================================================
        // Procedural Noise & Math Helpers
        // ====================================================================

        private static float EvaluateCragNoise(float wx, float wz, float cragScale, float seedX, float seedZ)
        {
            float scale = Mathf.Max(0.005f, cragScale);
            float ridged = RidgedFbm3(wx * scale, wz * scale, seedX + 11.1f, seedZ - 7.4f);
            float facet = WorleyFacet(wx * scale * 1.15f, wz * scale * 1.15f, seedX - 3.9f, seedZ + 15.2f);
            float combined = facet * 0.45f + ridged * 0.55f;
            return (combined - 0.42f) * 1.55f;
        }

        private static float EvaluateStrataWave(float worldX, float worldZ, float worldY, float strataSpacingM, float seedX, float seedZ)
        {
            float spacing = Mathf.Max(0.5f, strataSpacingM);
            float strataWarp = (Mathf.PerlinNoise(worldX * 0.017f + seedX, worldZ * 0.017f - seedZ) - 0.5f) * spacing * 1.35f;
            float phase = (worldY + worldX * 0.045f - worldZ * 0.030f + strataWarp) / spacing * Mathf.PI * 2f;
            return Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase * 2f - 0.55f);
        }

        private static float[,] ComputeSlopeMap(float[,] h, int w, int hSize, float cellSizeX, float cellSizeZ, float heightScale)
        {
            float[,] slope = new float[hSize, w];
            for (int y = 0; y < hSize; y++)
            {
                int yD = Mathf.Max(0, y - 1);
                int yU = Mathf.Min(hSize - 1, y + 1);
                float spanZ = Mathf.Max(0.0001f, (yU - yD) * cellSizeZ);

                for (int x = 0; x < w; x++)
                {
                    int xL = Mathf.Max(0, x - 1);
                    int xR = Mathf.Min(w - 1, x + 1);
                    float spanX = Mathf.Max(0.0001f, (xR - xL) * cellSizeX);

                    float dX = (h[y, xR] - h[y, xL]) * heightScale / spanX;
                    float dZ = (h[yU, x] - h[yD, x]) * heightScale / spanZ;
                    slope[y, x] = Mathf.Atan(Mathf.Sqrt(dX * dX + dZ * dZ)) * Mathf.Rad2Deg;
                }
            }
            return slope;
        }

        private static float WorleyFacet(float x, float z, float sx, float sz)
        {
            float px = x + sx;
            float pz = z + sz;
            int ix = Mathf.FloorToInt(px);
            int iz = Mathf.FloorToInt(pz);

            float f1 = 1e9f;
            float f2 = 1e9f;

            for (int oz = -1; oz <= 1; oz++)
            {
                int cz = iz + oz;
                for (int ox = -1; ox <= 1; ox++)
                {
                    int cx = ix + ox;
                    float h1 = Hash21(cx, cz, 127.1f, 311.7f);
                    float h2 = Hash21(cx, cz, 269.5f, 183.3f);

                    float dx = (cx + h1) - px;
                    float dz = (cz + h2) - pz;
                    float d = dx * dx + dz * dz;

                    if (d < f1)
                    {
                        f2 = f1;
                        f1 = d;
                    }
                    else if (d < f2)
                    {
                        f2 = d;
                    }
                }
            }

            return Mathf.Clamp01(Mathf.Sqrt(f2) - Mathf.Sqrt(f1));
        }

        private static float Hash21(int x, int z, float k1, float k2)
        {
            float s = Mathf.Sin(x * k1 + z * k2) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        private static float SampleBilinear(float[,] grid, int w, int hSize, float x, float y)
        {
            int x0 = Mathf.Clamp((int)x, 0, w - 1);
            int y0 = Mathf.Clamp((int)y, 0, hSize - 1);
            int x1 = Mathf.Min(x0 + 1, w - 1);
            int y1 = Mathf.Min(y0 + 1, hSize - 1);

            float fx = Mathf.Clamp01(x - x0);
            float fy = Mathf.Clamp01(y - y0);

            float a = Mathf.Lerp(grid[y0, x0], grid[y0, x1], fx);
            float b = Mathf.Lerp(grid[y1, x0], grid[y1, x1], fx);
            return Mathf.Lerp(a, b, fy);
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float Fbm2(float x, float z, float seedOffset)
        {
            float n0 = Mathf.PerlinNoise(x + seedOffset, z - seedOffset);
            float n1 = Mathf.PerlinNoise(x * 2.07f - seedOffset * 1.3f, z * 2.07f + seedOffset * 0.7f);
            return n0 * 0.67f + n1 * 0.33f;
        }

        private static float RidgedFbm3(float x, float z, float sx, float sz)
        {
            float r0 = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x + sx, z + sz) - 1f);
            float r1 = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x * 2.09f - sz, z * 2.09f + sx) - 1f);
            float r2 = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x * 4.23f + sx * 0.5f, z * 4.23f - sz * 0.5f) - 1f);

            r0 *= r0;
            r1 *= r1;
            r2 *= r2;

            return r0 * 0.56f + r1 * 0.30f + r2 * 0.14f;
        }
    }
}
