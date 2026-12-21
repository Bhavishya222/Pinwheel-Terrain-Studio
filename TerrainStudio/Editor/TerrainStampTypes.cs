// ============================================================================
// TerrainStampTypes.cs — Stamp Data Model, Presets & Defaults
// Pinwheel Studios | Editor-Only Tool (Never Ships in Builds)
// ============================================================================
using UnityEngine;

namespace Pinwheel.EditorTools
{
    public enum StampCategory
    {
        MountainsAndCastles,
        ValleysAndPits,
        WaterAndRivers,
        PlainsAndHills,
        NaturalizeExisting
    }

    public enum StampBlendMode
    {
        MaxRaise,
        MinCarve,
        Add,
        Subtract,
        BlendLerp,
        MixHeight,
        Naturalize
    }

    public enum StampPresetId
    {
        // Mountains & Castles
        CastleCragPlateau,
        HighlandGranitePeak,
        SerratedRidgeWall,
        SteppedLimestoneCliff,
        RockyOutcropAndScree,

        // Valleys & Pits
        SunkenPitCrater,
        JaggedRavineGorge,
        MountainPassSaddle,

        // Water & Rivers
        MeanderingHighlandRiver,
        RockyMountainStream,
        HighlandTarnPond,
        WaterfallCliffAndPool,

        // Plains & Hills
        RollingHighlandMeadow,
        ForestGladeAndHollows,
        MoorlandRidgesAndSwales,
        TerracedHillside,

        // Naturalize Existing
        NaturalizeSteepCliff,
        SmoothAndErodeBlend
    }

    [System.Serializable]
    public sealed class StampParams
    {
        public StampPresetId preset = StampPresetId.CastleCragPlateau;
        public StampBlendMode blendMode = StampBlendMode.MaxRaise;

        public Vector3 centerWS;
        public float radiusM = 55f;
        public float heightM = 24f;
        public float rotationDeg = 0f;
        public float strength = 1.0f;
        public float falloffInner = 0.62f;
        public float flatTopRatio = 0.36f;

        public float buttressExpansion = 1.25f;
        public float buttressSlopeDeg = 40f;
        public float horizontalWarpM = 10f;
        public float cragStrength = 3.8f;
        public float cragScale = 0.048f;
        public float strataStrength = 0.9f;
        public float strataSpacingM = 3.2f;

        public float landFrequency = 0.024f;
        public float landRoughness = 0.45f;
        public float terraceStepM = 2.6f;

        public float riverWidthM = 11f;
        public float riverBankWidthM = 13f;
        public float riverMeanderM = 14f;
        public float riverMeanderFreq = 1.4f;

        public bool autoDetectFlatTops = true;
        public float flatSlopeThresholdDeg = 14f;
        public bool useManualSafePlatform = false;
        public float safePlatformRadius = 18f;

        public bool invert = false;
        public float tiltX = 0f;
        public float tiltZ = 0f;

        public int screePasses = 12;
        public float talusAngleDeg = 36f;
        public int miniDroplets = 1200;

        public bool autoRepaintSplatmap = true;
        public int seed = 407;
    }

    public struct StampPresetMeta
    {
        public StampPresetId Id;
        public StampCategory Category;
        public string DisplayName;
        public string ShortDesc;
        public Color AccentColor;
        public bool UsesDirection;
        public StampBlendMode DefaultBlend;

        public StampPresetMeta(
            StampPresetId id,
            StampCategory category,
            string displayName,
            string shortDesc,
            Color accentColor,
            bool usesDirection,
            StampBlendMode defaultBlend)
        {
            Id = id;
            Category = category;
            DisplayName = displayName;
            ShortDesc = shortDesc;
            AccentColor = accentColor;
            UsesDirection = usesDirection;
            DefaultBlend = defaultBlend;
        }
    }

    public static class TerrainStampLibrary
    {
        public static readonly StampPresetMeta[] AllPresets =
        {
            // Mountains & Castles
            new StampPresetMeta(
                StampPresetId.CastleCragPlateau,
                StampCategory.MountainsAndCastles,
                "Castle Crag Plateau",
                "Flat buildable summit crown with radiating granite buttress spurs & cliff strata.",
                new Color(0.95f, 0.72f, 0.28f, 1f),
                false,
                StampBlendMode.MaxRaise),
            new StampPresetMeta(
                StampPresetId.HighlandGranitePeak,
                StampCategory.MountainsAndCastles,
                "Highland Granite Peak",
                "Asymmetric ridged alpine peak with craggy granite ribs and weathered flanks.",
                new Color(0.86f, 0.64f, 0.34f, 1f),
                false,
                StampBlendMode.MaxRaise),
            new StampPresetMeta(
                StampPresetId.SerratedRidgeWall,
                StampCategory.MountainsAndCastles,
                "Serrated Ridge Wall",
                "Elongated jagged mountain spine aligned to rotation with steep buttressed flanks.",
                new Color(0.92f, 0.56f, 0.30f, 1f),
                true,
                StampBlendMode.MaxRaise),
            new StampPresetMeta(
                StampPresetId.SteppedLimestoneCliff,
                StampCategory.MountainsAndCastles,
                "Stepped Limestone Cliff",
                "Stratified escarpment with stepped geological benches and flat upper shelf.",
                new Color(0.94f, 0.84f, 0.56f, 1f),
                false,
                StampBlendMode.MaxRaise),
            new StampPresetMeta(
                StampPresetId.RockyOutcropAndScree,
                StampCategory.MountainsAndCastles,
                "Rocky Outcrop & Scree",
                "Jagged fractured granite tor rising from a broad concave talus skirt.",
                new Color(0.90f, 0.58f, 0.26f, 1f),
                false,
                StampBlendMode.MaxRaise),

            // Valleys & Pits
            new StampPresetMeta(
                StampPresetId.SunkenPitCrater,
                StampCategory.ValleysAndPits,
                "Sunken Pit Crater",
                "Deep organic pit-valley crater with raised rocky rim and recessed floor.",
                new Color(0.84f, 0.36f, 0.48f, 1f),
                false,
                StampBlendMode.Add),
            new StampPresetMeta(
                StampPresetId.JaggedRavineGorge,
                StampCategory.ValleysAndPits,
                "Jagged Ravine Gorge",
                "Fractured V-shaped canyon cut along rotation with steep craggy walls.",
                new Color(0.90f, 0.30f, 0.56f, 1f),
                true,
                StampBlendMode.MinCarve),
            new StampPresetMeta(
                StampPresetId.MountainPassSaddle,
                StampCategory.ValleysAndPits,
                "Mountain Pass Saddle",
                "Traversable saddle corridor framed by two raised craggy mountain flanks.",
                new Color(0.76f, 0.46f, 0.72f, 1f),
                true,
                StampBlendMode.BlendLerp),

            // Water & Rivers
            new StampPresetMeta(
                StampPresetId.MeanderingHighlandRiver,
                StampCategory.WaterAndRivers,
                "Meandering Highland River",
                "Continuous S-curve U-channel with smooth monotonic banks along flow direction.",
                new Color(0.22f, 0.72f, 0.98f, 1f),
                true,
                StampBlendMode.MinCarve),
            new StampPresetMeta(
                StampPresetId.RockyMountainStream,
                StampCategory.WaterAndRivers,
                "Rocky Mountain Stream",
                "Narrower, twistier rocky gorge stream with rugged boulder-lined banks.",
                new Color(0.18f, 0.56f, 0.96f, 1f),
                true,
                StampBlendMode.MinCarve),
            new StampPresetMeta(
                StampPresetId.HighlandTarnPond,
                StampCategory.WaterAndRivers,
                "Highland Tarn Pond",
                "Organic glacial tarn lake basin with flat floor and gentle shoreline shelf.",
                new Color(0.20f, 0.84f, 0.86f, 1f),
                false,
                StampBlendMode.MinCarve),
            new StampPresetMeta(
                StampPresetId.WaterfallCliffAndPool,
                StampCategory.WaterAndRivers,
                "Waterfall Cliff & Pool",
                "Upper feeder plateau dropping sharply over a stratified cliff into a plunge pool.",
                new Color(0.32f, 0.78f, 1.00f, 1f),
                true,
                StampBlendMode.BlendLerp),

            // Plains & Hills
            new StampPresetMeta(
                StampPresetId.RollingHighlandMeadow,
                StampCategory.PlainsAndHills,
                "Rolling Highland Meadow",
                "Domain-warped rolling hills and soft pastoral undulations.",
                new Color(0.42f, 0.86f, 0.44f, 1f),
                false,
                StampBlendMode.Add),
            new StampPresetMeta(
                StampPresetId.ForestGladeAndHollows,
                StampCategory.PlainsAndHills,
                "Forest Glade & Hollows",
                "Organic woodland mounds interspersed with natural sunken hollows.",
                new Color(0.30f, 0.82f, 0.58f, 1f),
                false,
                StampBlendMode.Add),
            new StampPresetMeta(
                StampPresetId.MoorlandRidgesAndSwales,
                StampCategory.PlainsAndHills,
                "Moorland Ridges & Swales",
                "Anisotropic wind-scoured ridges and grassy swales aligned to rotation.",
                new Color(0.62f, 0.84f, 0.36f, 1f),
                true,
                StampBlendMode.Add),
            new StampPresetMeta(
                StampPresetId.TerracedHillside,
                StampCategory.PlainsAndHills,
                "Terraced Hillside",
                "Smooth quantized hillside benches with natural organic breakup.",
                new Color(0.76f, 0.82f, 0.40f, 1f),
                false,
                StampBlendMode.Add),

            // Naturalize Existing
            new StampPresetMeta(
                StampPresetId.NaturalizeSteepCliff,
                StampCategory.NaturalizeExisting,
                "Naturalize Steep Cliff",
                "Protects elevated flat tops while adding buttresses, warp, crags & cliff strata.",
                new Color(0.32f, 0.88f, 0.96f, 1f),
                false,
                StampBlendMode.Naturalize),
            new StampPresetMeta(
                StampPresetId.SmoothAndErodeBlend,
                StampCategory.NaturalizeExisting,
                "Smooth & Erode Blend",
                "Softens harsh seams with Gaussian smoothing, micro-weathering & scree slump.",
                new Color(0.56f, 0.86f, 0.76f, 1f),
                false,
                StampBlendMode.Naturalize)
        };

        public static StampPresetMeta GetMeta(StampPresetId id)
        {
            for (int i = 0; i < AllPresets.Length; i++)
            {
                if (AllPresets[i].Id == id)
                    return AllPresets[i];
            }

            return AllPresets[0];
        }

        public static StampCategory GetCategory(StampPresetId id)
        {
            return GetMeta(id).Category;
        }

        public static void ApplyPresetDefaults(StampParams p, StampPresetId id)
        {
            if (p == null)
                return;

            StampPresetMeta meta = GetMeta(id);
            p.preset = id;
            p.blendMode = meta.DefaultBlend;

            // Leave p.radiusM untouched so the artist keeps their chosen brush footprint.
            // Ensure non-Naturalize presets never accidentally lock the center with safe platform.
            bool isNaturalize = meta.Category == StampCategory.NaturalizeExisting;
            if (!isNaturalize)
                p.useManualSafePlatform = false;

            switch (id)
            {
                case StampPresetId.CastleCragPlateau:
                    p.heightM = 24f;
                    p.falloffInner = 0.64f;
                    p.flatTopRatio = 0.38f;
                    p.buttressExpansion = 1.30f;
                    p.buttressSlopeDeg = 40f;
                    p.horizontalWarpM = 10f;
                    p.cragStrength = 3.8f;
                    p.cragScale = 0.048f;
                    p.strataStrength = 0.95f;
                    p.strataSpacingM = 3.2f;
                    p.screePasses = 12;
                    p.talusAngleDeg = 37f;
                    p.miniDroplets = 1200;
                    break;

                case StampPresetId.HighlandGranitePeak:
                    p.heightM = 30f;
                    p.falloffInner = 0.58f;
                    p.flatTopRatio = 0.08f;
                    p.buttressExpansion = 1.35f;
                    p.buttressSlopeDeg = 42f;
                    p.horizontalWarpM = 11f;
                    p.cragStrength = 4.4f;
                    p.cragScale = 0.045f;
                    p.strataStrength = 0.75f;
                    p.strataSpacingM = 3.6f;
                    p.screePasses = 14;
                    p.talusAngleDeg = 37f;
                    p.miniDroplets = 1500;
                    break;

                case StampPresetId.SerratedRidgeWall:
                    p.heightM = 22f;
                    p.falloffInner = 0.65f;
                    p.flatTopRatio = 0.10f;
                    p.buttressExpansion = 1.15f;
                    p.buttressSlopeDeg = 44f;
                    p.horizontalWarpM = 9f;
                    p.cragStrength = 4.6f;
                    p.cragScale = 0.052f;
                    p.strataStrength = 0.85f;
                    p.strataSpacingM = 3.0f;
                    p.screePasses = 12;
                    p.talusAngleDeg = 38f;
                    p.miniDroplets = 1200;
                    break;

                case StampPresetId.SteppedLimestoneCliff:
                    p.heightM = 20f;
                    p.falloffInner = 0.64f;
                    p.flatTopRatio = 0.34f;
                    p.buttressExpansion = 0.95f;
                    p.buttressSlopeDeg = 44f;
                    p.horizontalWarpM = 7.5f;
                    p.cragStrength = 2.6f;
                    p.cragScale = 0.044f;
                    p.strataStrength = 1.65f;
                    p.strataSpacingM = 2.8f;
                    p.terraceStepM = 3.2f;
                    p.screePasses = 8;
                    p.talusAngleDeg = 39f;
                    p.miniDroplets = 800;
                    break;

                case StampPresetId.RockyOutcropAndScree:
                    p.heightM = 18f;
                    p.falloffInner = 0.56f;
                    p.flatTopRatio = 0.14f;
                    p.buttressExpansion = 1.10f;
                    p.buttressSlopeDeg = 35f;
                    p.horizontalWarpM = 8.5f;
                    p.cragStrength = 5.0f;
                    p.cragScale = 0.056f;
                    p.strataStrength = 0.60f;
                    p.strataSpacingM = 3.4f;
                    p.screePasses = 20;
                    p.talusAngleDeg = 33f;
                    p.miniDroplets = 1000;
                    break;

                case StampPresetId.SunkenPitCrater:
                    p.heightM = 14f;
                    p.falloffInner = 0.66f;
                    p.flatTopRatio = 0.34f;
                    p.buttressExpansion = 0.80f;
                    p.horizontalWarpM = 8.0f;
                    p.cragStrength = 3.0f;
                    p.cragScale = 0.050f;
                    p.strataStrength = 0.85f;
                    p.strataSpacingM = 2.8f;
                    p.screePasses = 12;
                    p.talusAngleDeg = 36f;
                    p.miniDroplets = 900;
                    break;

                case StampPresetId.JaggedRavineGorge:
                    p.heightM = 12f;
                    p.falloffInner = 0.72f;
                    p.flatTopRatio = 0.15f;
                    p.horizontalWarpM = 7.5f;
                    p.cragStrength = 3.6f;
                    p.cragScale = 0.055f;
                    p.strataStrength = 0.90f;
                    p.riverWidthM = 9f;
                    p.riverBankWidthM = 14f;
                    p.riverMeanderM = 10f;
                    p.riverMeanderFreq = 1.2f;
                    p.screePasses = 10;
                    p.talusAngleDeg = 38f;
                    p.miniDroplets = 1000;
                    break;

                case StampPresetId.MountainPassSaddle:
                    p.heightM = 20f;
                    p.falloffInner = 0.64f;
                    p.flatTopRatio = 0.24f;
                    p.buttressExpansion = 1.10f;
                    p.horizontalWarpM = 8.5f;
                    p.cragStrength = 3.2f;
                    p.cragScale = 0.048f;
                    p.strataStrength = 0.70f;
                    p.riverWidthM = 12f;
                    p.screePasses = 12;
                    p.talusAngleDeg = 36f;
                    p.miniDroplets = 1000;
                    break;

                case StampPresetId.MeanderingHighlandRiver:
                    p.heightM = 5.5f;
                    p.falloffInner = 0.74f;
                    p.riverWidthM = 12f;
                    p.riverBankWidthM = 14f;
                    p.riverMeanderM = 15f;
                    p.riverMeanderFreq = 1.4f;
                    p.cragStrength = 0.8f;
                    p.strataStrength = 0.0f;
                    p.screePasses = 6;
                    p.talusAngleDeg = 32f;
                    p.miniDroplets = 400;
                    break;

                case StampPresetId.RockyMountainStream:
                    p.heightM = 4.2f;
                    p.falloffInner = 0.72f;
                    p.riverWidthM = 6.5f;
                    p.riverBankWidthM = 9.5f;
                    p.riverMeanderM = 12f;
                    p.riverMeanderFreq = 2.1f;
                    p.cragStrength = 2.8f;
                    p.cragScale = 0.062f;
                    p.strataStrength = 0.45f;
                    p.screePasses = 8;
                    p.talusAngleDeg = 35f;
                    p.miniDroplets = 600;
                    break;

                case StampPresetId.HighlandTarnPond:
                    p.heightM = 6.5f;
                    p.falloffInner = 0.70f;
                    p.flatTopRatio = 0.42f;
                    p.horizontalWarpM = 7.0f;
                    p.cragStrength = 1.0f;
                    p.strataStrength = 0.25f;
                    p.screePasses = 6;
                    p.talusAngleDeg = 30f;
                    p.miniDroplets = 300;
                    break;

                case StampPresetId.WaterfallCliffAndPool:
                    p.heightM = 16f;
                    p.falloffInner = 0.68f;
                    p.flatTopRatio = 0.35f;
                    p.horizontalWarpM = 6.0f;
                    p.cragStrength = 3.2f;
                    p.cragScale = 0.052f;
                    p.strataStrength = 1.25f;
                    p.strataSpacingM = 2.6f;
                    p.riverWidthM = 9f;
                    p.riverBankWidthM = 10f;
                    p.screePasses = 8;
                    p.talusAngleDeg = 38f;
                    p.miniDroplets = 800;
                    break;

                case StampPresetId.RollingHighlandMeadow:
                    p.heightM = 4.8f;
                    p.falloffInner = 0.64f;
                    p.landFrequency = 0.020f;
                    p.landRoughness = 0.35f;
                    p.horizontalWarpM = 6.0f;
                    p.cragStrength = 0.0f;
                    p.strataStrength = 0.0f;
                    p.screePasses = 4;
                    p.talusAngleDeg = 32f;
                    p.miniDroplets = 250;
                    break;

                case StampPresetId.ForestGladeAndHollows:
                    p.heightM = 4.2f;
                    p.falloffInner = 0.64f;
                    p.landFrequency = 0.028f;
                    p.landRoughness = 0.55f;
                    p.horizontalWarpM = 5.0f;
                    p.cragStrength = 0.0f;
                    p.strataStrength = 0.0f;
                    p.screePasses = 4;
                    p.talusAngleDeg = 32f;
                    p.miniDroplets = 250;
                    break;

                case StampPresetId.MoorlandRidgesAndSwales:
                    p.heightM = 5.6f;
                    p.falloffInner = 0.64f;
                    p.landFrequency = 0.026f;
                    p.landRoughness = 0.50f;
                    p.horizontalWarpM = 7.0f;
                    p.cragStrength = 0.6f;
                    p.strataStrength = 0.0f;
                    p.screePasses = 6;
                    p.talusAngleDeg = 34f;
                    p.miniDroplets = 400;
                    break;

                case StampPresetId.TerracedHillside:
                    p.heightM = 4.0f;
                    p.falloffInner = 0.66f;
                    p.landFrequency = 0.022f;
                    p.landRoughness = 0.35f;
                    p.terraceStepM = 2.6f;
                    p.cragStrength = 0.5f;
                    p.strataStrength = 0.4f;
                    p.screePasses = 4;
                    p.talusAngleDeg = 35f;
                    p.miniDroplets = 200;
                    break;

                case StampPresetId.NaturalizeSteepCliff:
                    p.heightM = 16f;
                    p.falloffInner = 0.68f;
                    p.buttressExpansion = 1.25f;
                    p.buttressSlopeDeg = 41f;
                    p.horizontalWarpM = 11.5f;
                    p.cragStrength = 4.2f;
                    p.cragScale = 0.048f;
                    p.strataStrength = 0.90f;
                    p.strataSpacingM = 3.4f;
                    p.autoDetectFlatTops = true;
                    p.flatSlopeThresholdDeg = 14f;
                    p.useManualSafePlatform = false;
                    p.screePasses = 18;
                    p.talusAngleDeg = 37f;
                    p.miniDroplets = 1800;
                    break;

                case StampPresetId.SmoothAndErodeBlend:
                    p.heightM = 6f;
                    p.falloffInner = 0.64f;
                    p.landFrequency = 0.032f;
                    p.landRoughness = 0.35f;
                    p.horizontalWarpM = 0f;
                    p.cragStrength = 0f;
                    p.strataStrength = 0f;
                    p.autoDetectFlatTops = false;
                    p.useManualSafePlatform = false;
                    p.screePasses = 10;
                    p.talusAngleDeg = 32f;
                    p.miniDroplets = 600;
                    break;
            }
        }
    }
}
