namespace ProjectWall.Core.Media;

public enum DynamicWaterRippleMode
{
    None = 0,
    CursorRipple = 1,
    HorizonWater = 2
}

public enum DynamicParticleType
{
    None = 0,
    Embers = 1,
    Sakura = 2,
    Snow = 3,
    Bokeh = 4
}

public enum RenderQualityProfile
{
    Low = 0,
    Balanced = 1,
    High = 2,
    Turbo = 3
}

public sealed record CameraParallaxConfig(
    bool Enabled = true,
    float ParallaxStrength = 0.55f,
    float MotionSpeed = 1.0f,
    bool CursorReactive = true,
    float Overscan = 0.06f);

public sealed record OrganicMotionConfig(
    bool Enabled = false,
    float BreathingStrength = 0.35f,
    float WindStrength = 0.15f,
    float DeformationScale = 0.40f);

public sealed record AtmosphereConfig(
    bool Enabled = false,
    float MistStrength = 0.0f,
    float HazeStrength = 0.0f,
    float LightRaysStrength = 0.0f,
    float ScatteringStrength = 0.0f);

public sealed record LightingEnergyConfig(
    bool Enabled = false,
    float BloomStrength = 0.0f,
    float BloomThreshold = 0.72f,
    float CursorLightStrength = 0.35f,
    float ChromaticStrength = 0.0f);

public sealed record SurfaceGlassConfig(
    bool Enabled = false,
    float RainAmount = 0.0f,
    float TrailStrength = 0.0f,
    float ReflectionStrength = 0.0f);

public sealed record NatureAliveConfig(
    bool Enabled = false,
    DynamicWaterRippleMode WaterMode = DynamicWaterRippleMode.None,
    float CausticsStrength = 0.0f,
    float FoliageSway = 0.0f);

public sealed record FinishingConfig(
    float Exposure = 1.0f,
    float Contrast = 1.02f,
    float Saturation = 1.0f,
    float FilmGrain = 0.012f,
    float Vignette = 0.08f);

public sealed record SceneMaskPaths(
    string? DepthMapPath = null,
    string? MotionMaskPath = null,
    string? ForegroundMaskPath = null,
    string? WaterMaskPath = null,
    string? LightingMaskPath = null,
    string? OcclusionMaskPath = null);

public sealed record DynamicSceneRecipe(
    string Id,
    string Name,
    string SourceImagePath,
    string PresetStyle,
    CameraParallaxConfig Camera,
    OrganicMotionConfig Motion,
    AtmosphereConfig Atmosphere,
    LightingEnergyConfig Lighting,
    SurfaceGlassConfig Surface,
    NatureAliveConfig Nature,
    FinishingConfig Finishing,
    SceneMaskPaths Masks,
    RenderQualityProfile QualityProfile,
    DateTimeOffset CreatedAtUtc,
    string? SourceEntryId = null);

public sealed record DynamicPresetTemplate(
    string Name,
    string Description,
    CameraParallaxConfig Camera,
    OrganicMotionConfig Motion,
    AtmosphereConfig Atmosphere,
    LightingEnergyConfig Lighting,
    SurfaceGlassConfig Surface,
    NatureAliveConfig Nature,
    FinishingConfig Finishing)
{
    public DynamicSceneRecipe ToRecipe(
        string id,
        string displayName,
        string sourceImagePath,
        string? sourceEntryId = null,
        SceneMaskPaths? masks = null,
        RenderQualityProfile qualityProfile = RenderQualityProfile.Balanced) =>
        new(
            Id: id,
            Name: displayName,
            SourceImagePath: sourceImagePath,
            PresetStyle: Name,
            Camera: Camera,
            Motion: Motion,
            Atmosphere: Atmosphere,
            Lighting: Lighting,
            Surface: Surface,
            Nature: Nature,
            Finishing: Finishing,
            Masks: masks ?? new SceneMaskPaths(),
            QualityProfile: qualityProfile,
            CreatedAtUtc: DateTimeOffset.UtcNow,
            SourceEntryId: sourceEntryId);
}

public static class DynamicScenePresets
{
    public static IReadOnlyList<DynamicPresetTemplate> All { get; } =
    [
        new DynamicPresetTemplate(
            Name: "Living Portrait",
            Description: "Depth-guided breathing and hair/cloak micro-motion, stable 2.5D parallax, and cursor rim light.",
            Camera: new CameraParallaxConfig(Enabled: true, ParallaxStrength: 0.55f, MotionSpeed: 1.0f, CursorReactive: true, Overscan: 0.06f),
            Motion: new OrganicMotionConfig(Enabled: true, BreathingStrength: 0.40f, WindStrength: 0.18f, DeformationScale: 0.45f),
            Atmosphere: new AtmosphereConfig(Enabled: false),
            Lighting: new LightingEnergyConfig(Enabled: true, BloomStrength: 0.25f, BloomThreshold: 0.74f, CursorLightStrength: 0.55f, ChromaticStrength: 0.0f),
            Surface: new SurfaceGlassConfig(Enabled: false),
            Nature: new NatureAliveConfig(Enabled: false),
            Finishing: new FinishingConfig(Exposure: 1.02f, Contrast: 1.04f, Saturation: 1.02f, FilmGrain: 0.012f, Vignette: 0.10f)),

        new DynamicPresetTemplate(
            Name: "Cinematic Landscape",
            Description: "Depth-aware drifting mist, environmental haze, volumetric light shafts, and atmospheric scattering.",
            Camera: new CameraParallaxConfig(Enabled: true, ParallaxStrength: 0.60f, MotionSpeed: 0.90f, CursorReactive: true, Overscan: 0.06f),
            Motion: new OrganicMotionConfig(Enabled: false),
            Atmosphere: new AtmosphereConfig(Enabled: true, MistStrength: 0.50f, HazeStrength: 0.35f, LightRaysStrength: 0.65f, ScatteringStrength: 0.40f),
            Lighting: new LightingEnergyConfig(Enabled: true, BloomStrength: 0.30f, BloomThreshold: 0.72f, CursorLightStrength: 0.25f, ChromaticStrength: 0.0f),
            Surface: new SurfaceGlassConfig(Enabled: false),
            Nature: new NatureAliveConfig(Enabled: false),
            Finishing: new FinishingConfig(Exposure: 1.02f, Contrast: 1.05f, Saturation: 1.04f, FilmGrain: 0.010f, Vignette: 0.12f)),

        new DynamicPresetTemplate(
            Name: "Rainy Window",
            Description: "Procedural refractive glass droplets, sliding water trails, cool mist, and subtle reflections.",
            Camera: new CameraParallaxConfig(Enabled: true, ParallaxStrength: 0.45f, MotionSpeed: 1.0f, CursorReactive: true, Overscan: 0.05f),
            Motion: new OrganicMotionConfig(Enabled: true, BreathingStrength: 0.18f, WindStrength: -0.15f, DeformationScale: 0.25f),
            Atmosphere: new AtmosphereConfig(Enabled: true, MistStrength: 0.40f, HazeStrength: 0.25f, LightRaysStrength: 0.0f, ScatteringStrength: 0.15f),
            Lighting: new LightingEnergyConfig(Enabled: true, BloomStrength: 0.20f, BloomThreshold: 0.70f, CursorLightStrength: 0.30f, ChromaticStrength: 0.0f),
            Surface: new SurfaceGlassConfig(Enabled: true, RainAmount: 0.75f, TrailStrength: 0.65f, ReflectionStrength: 0.30f),
            Nature: new NatureAliveConfig(Enabled: false),
            Finishing: new FinishingConfig(Exposure: 0.98f, Contrast: 1.06f, Saturation: 0.96f, FilmGrain: 0.014f, Vignette: 0.14f)),

        new DynamicPresetTemplate(
            Name: "Cyberpunk",
            Description: "Selective linear-space neon bloom, reactive cursor rim lighting, and controlled edge chromatic shift.",
            Camera: new CameraParallaxConfig(Enabled: true, ParallaxStrength: 0.60f, MotionSpeed: 1.10f, CursorReactive: true, Overscan: 0.06f),
            Motion: new OrganicMotionConfig(Enabled: true, BreathingStrength: 0.20f, WindStrength: 0.15f, DeformationScale: 0.25f),
            Atmosphere: new AtmosphereConfig(Enabled: false),
            Lighting: new LightingEnergyConfig(Enabled: true, BloomStrength: 0.75f, BloomThreshold: 0.64f, CursorLightStrength: 0.80f, ChromaticStrength: 0.45f),
            Surface: new SurfaceGlassConfig(Enabled: false),
            Nature: new NatureAliveConfig(Enabled: false),
            Finishing: new FinishingConfig(Exposure: 1.04f, Contrast: 1.08f, Saturation: 1.10f, FilmGrain: 0.022f, Vignette: 0.15f)),

        new DynamicPresetTemplate(
            Name: "Nature Alive",
            Description: "Wind-field foliage sway, animated water caustics, horizon shimmer, and sunlit atmosphere.",
            Camera: new CameraParallaxConfig(Enabled: true, ParallaxStrength: 0.50f, MotionSpeed: 0.95f, CursorReactive: true, Overscan: 0.05f),
            Motion: new OrganicMotionConfig(Enabled: true, BreathingStrength: 0.25f, WindStrength: 0.45f, DeformationScale: 0.55f),
            Atmosphere: new AtmosphereConfig(Enabled: true, MistStrength: 0.20f, HazeStrength: 0.15f, LightRaysStrength: 0.45f, ScatteringStrength: 0.30f),
            Lighting: new LightingEnergyConfig(Enabled: false),
            Surface: new SurfaceGlassConfig(Enabled: false),
            Nature: new NatureAliveConfig(Enabled: true, WaterMode: DynamicWaterRippleMode.HorizonWater, CausticsStrength: 0.55f, FoliageSway: 0.65f),
            Finishing: new FinishingConfig(Exposure: 1.02f, Contrast: 1.03f, Saturation: 1.06f, FilmGrain: 0.008f, Vignette: 0.08f)),

        new DynamicPresetTemplate(
            Name: "Minimal Depth",
            Description: "Pure, artifact-free 2.5D depth parallax with minimal cursor interaction and crisp grading.",
            Camera: new CameraParallaxConfig(Enabled: true, ParallaxStrength: 0.70f, MotionSpeed: 0.85f, CursorReactive: true, Overscan: 0.06f),
            Motion: new OrganicMotionConfig(Enabled: false),
            Atmosphere: new AtmosphereConfig(Enabled: false),
            Lighting: new LightingEnergyConfig(Enabled: false),
            Surface: new SurfaceGlassConfig(Enabled: false),
            Nature: new NatureAliveConfig(Enabled: false),
            Finishing: new FinishingConfig(Exposure: 1.0f, Contrast: 1.02f, Saturation: 1.0f, FilmGrain: 0.010f, Vignette: 0.06f))
    ];

    public static DynamicPresetTemplate? FindByName(string? name) =>
        string.IsNullOrWhiteSpace(name)
            ? null
            : All.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
}
