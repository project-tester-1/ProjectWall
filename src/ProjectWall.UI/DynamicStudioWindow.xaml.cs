using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using ProjectWall.Core.Ipc;
using ProjectWall.Core.Media;

namespace ProjectWall.UI;

public partial class DynamicStudioWindow : Window
{
    private readonly string _sourceImagePath;
    private readonly string? _sourceEntryId;
    private readonly string _recipeId;
    private readonly DispatcherTimer _previewDebounceTimer;
    private string _activePresetStyle = "Living Portrait";
    private SceneMaskPaths _masks = new();
    private bool _suppressPreview;

    public DynamicSceneRecipe? SavedRecipe { get; private set; }

    public DynamicStudioWindow(
        string displayName,
        string sourceImagePath,
        string? sourceEntryId,
        DynamicSceneRecipe? existingRecipe = null)
    {
        InitializeComponent();
        _sourceImagePath = sourceImagePath;
        _sourceEntryId = existingRecipe?.SourceEntryId ?? sourceEntryId;
        _recipeId = existingRecipe?.Id ?? Guid.NewGuid().ToString("N")[..16];

        QualityProfileCombo.ItemsSource = Enum.GetValues<RenderQualityProfile>();
        WaterModeCombo.ItemsSource = Enum.GetValues<DynamicWaterRippleMode>();

        _previewDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        _previewDebounceTimer.Tick += async (_, _) =>
        {
            _previewDebounceTimer.Stop();
            await SendLivePreviewAsync();
        };

        LoadThumbnail(sourceImagePath);

        if (existingRecipe is not null)
        {
            SceneNameBox.Text = existingRecipe.Name;
            ApplyRecipeToControls(existingRecipe);
        }
        else
        {
            var baseName = Path.GetFileNameWithoutExtension(displayName);
            SceneNameBox.Text = $"{baseName} (Dynamic)";
            ApplyPreset(DynamicScenePresets.All[0]);
        }

        Loaded += async (_, _) => await SendLivePreviewAsync();
    }

    private void LoadThumbnail(string path)
    {
        try
        {
            if (!File.Exists(path))
                return;

            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 360;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            SourcePreviewImage.Source = bmp;
        }
        catch
        {
        }
    }

    private void ApplyPreset(DynamicPresetTemplate preset)
    {
        _activePresetStyle = preset.Name;
        ApplyModularConfigs(
            preset.Camera,
            preset.Motion,
            preset.Atmosphere,
            preset.Lighting,
            preset.Surface,
            preset.Nature,
            preset.Finishing,
            _masks,
            QualityProfileCombo.SelectedItem is RenderQualityProfile qp ? qp : RenderQualityProfile.Balanced);
    }

    private void ApplyRecipeToControls(DynamicSceneRecipe r)
    {
        _activePresetStyle = r.PresetStyle;
        ApplyModularConfigs(
            r.Camera,
            r.Motion,
            r.Atmosphere,
            r.Lighting,
            r.Surface,
            r.Nature,
            r.Finishing,
            r.Masks,
            r.QualityProfile);
    }

    private void ApplyModularConfigs(
        CameraParallaxConfig camera,
        OrganicMotionConfig motion,
        AtmosphereConfig atmosphere,
        LightingEnergyConfig lighting,
        SurfaceGlassConfig surface,
        NatureAliveConfig nature,
        FinishingConfig finishing,
        SceneMaskPaths masks,
        RenderQualityProfile quality)
    {
        _suppressPreview = true;
        try
        {
            QualityProfileCombo.SelectedItem = quality;

            CameraEnabledBox.IsChecked = camera.Enabled;
            ParallaxSlider.Value = camera.ParallaxStrength;
            SpeedSlider.Value = camera.MotionSpeed;
            OverscanSlider.Value = camera.Overscan;
            CursorReactiveBox.IsChecked = camera.CursorReactive;

            MotionEnabledBox.IsChecked = motion.Enabled;
            BreathingSlider.Value = motion.BreathingStrength;
            WindSlider.Value = motion.WindStrength;
            DeformScaleSlider.Value = motion.DeformationScale;

            AtmosphereEnabledBox.IsChecked = atmosphere.Enabled;
            MistSlider.Value = atmosphere.MistStrength;
            HazeSlider.Value = atmosphere.HazeStrength;
            LightRaysSlider.Value = atmosphere.LightRaysStrength;
            ScatteringSlider.Value = atmosphere.ScatteringStrength;

            LightingEnabledBox.IsChecked = lighting.Enabled;
            BloomSlider.Value = lighting.BloomStrength;
            ThresholdSlider.Value = lighting.BloomThreshold;
            CursorLightSlider.Value = lighting.CursorLightStrength;
            ChromaticSlider.Value = lighting.ChromaticStrength;

            SurfaceEnabledBox.IsChecked = surface.Enabled;
            RainSlider.Value = surface.RainAmount;
            TrailSlider.Value = surface.TrailStrength;
            ReflectionSlider.Value = surface.ReflectionStrength;

            NatureEnabledBox.IsChecked = nature.Enabled;
            WaterModeCombo.SelectedItem = nature.WaterMode;
            CausticsSlider.Value = nature.CausticsStrength;
            FoliageSwaySlider.Value = nature.FoliageSway;

            ExposureSlider.Value = finishing.Exposure;
            ContrastSlider.Value = finishing.Contrast;
            SaturationSlider.Value = finishing.Saturation;
            FilmGrainSlider.Value = finishing.FilmGrain;
            VignetteSlider.Value = finishing.Vignette;

            _masks = masks;
            UpdateMaskTextBoxes();
            UpdateValueLabels();
        }
        finally
        {
            _suppressPreview = false;
        }
    }

    private void UpdateMaskTextBoxes()
    {
        DepthMaskBox.Text = FormatMaskDisplay(_masks.DepthMapPath);
        MotionMaskBox.Text = FormatMaskDisplay(_masks.MotionMaskPath);
        ForegroundMaskBox.Text = FormatMaskDisplay(_masks.ForegroundMaskPath);
        WaterMaskBox.Text = FormatMaskDisplay(_masks.WaterMaskPath);
        LightingMaskBox.Text = FormatMaskDisplay(_masks.LightingMaskPath);
        OcclusionMaskBox.Text = FormatMaskDisplay(_masks.OcclusionMaskPath);
    }

    private static string FormatMaskDisplay(string? path) =>
        string.IsNullOrWhiteSpace(path) ? "(Auto / None)" : Path.GetFileName(path);

    private void UpdateValueLabels()
    {
        ParallaxValText.Text = $"{ParallaxSlider.Value:0.00}";
        SpeedValText.Text = $"{SpeedSlider.Value:0.00}x";
        OverscanValText.Text = $"{OverscanSlider.Value:0.00}";

        BreathingValText.Text = $"{BreathingSlider.Value:0.00}";
        WindValText.Text = $"{WindSlider.Value:0.00}";
        DeformScaleValText.Text = $"{DeformScaleSlider.Value:0.00}";

        MistValText.Text = $"{MistSlider.Value:0.00}";
        HazeValText.Text = $"{HazeSlider.Value:0.00}";
        LightRaysValText.Text = $"{LightRaysSlider.Value:0.00}";
        ScatteringValText.Text = $"{ScatteringSlider.Value:0.00}";

        BloomValText.Text = $"{BloomSlider.Value:0.00}";
        ThresholdValText.Text = $"{ThresholdSlider.Value:0.00}";
        CursorLightValText.Text = $"{CursorLightSlider.Value:0.00}";
        ChromaticValText.Text = $"{ChromaticSlider.Value:0.00}";

        RainValText.Text = $"{RainSlider.Value:0.00}";
        TrailValText.Text = $"{TrailSlider.Value:0.00}";
        ReflectionValText.Text = $"{ReflectionSlider.Value:0.00}";

        CausticsValText.Text = $"{CausticsSlider.Value:0.00}";
        FoliageSwayValText.Text = $"{FoliageSwaySlider.Value:0.00}";

        ExposureValText.Text = $"{ExposureSlider.Value:0.00}";
        ContrastValText.Text = $"{ContrastSlider.Value:0.00}";
        SaturationValText.Text = $"{SaturationSlider.Value:0.00}";
        FilmGrainValText.Text = $"{FilmGrainSlider.Value:0.000}";
        VignetteValText.Text = $"{VignetteSlider.Value:0.00}";
    }

    private DynamicSceneRecipe BuildRecipe()
    {
        var name = string.IsNullOrWhiteSpace(SceneNameBox.Text) ? "Dynamic Scene" : SceneNameBox.Text.Trim();
        var water = WaterModeCombo.SelectedItem is DynamicWaterRippleMode w ? w : DynamicWaterRippleMode.None;
        var quality = QualityProfileCombo.SelectedItem is RenderQualityProfile qp ? qp : RenderQualityProfile.Balanced;

        return new DynamicSceneRecipe(
            Id: _recipeId,
            Name: name,
            SourceImagePath: _sourceImagePath,
            PresetStyle: _activePresetStyle,
            Camera: new CameraParallaxConfig(
                Enabled: CameraEnabledBox.IsChecked == true,
                ParallaxStrength: (float)Math.Round(ParallaxSlider.Value, 2),
                MotionSpeed: (float)Math.Round(SpeedSlider.Value, 2),
                CursorReactive: CursorReactiveBox.IsChecked == true,
                Overscan: (float)Math.Round(OverscanSlider.Value, 3)),
            Motion: new OrganicMotionConfig(
                Enabled: MotionEnabledBox.IsChecked == true,
                BreathingStrength: (float)Math.Round(BreathingSlider.Value, 2),
                WindStrength: (float)Math.Round(WindSlider.Value, 2),
                DeformationScale: (float)Math.Round(DeformScaleSlider.Value, 2)),
            Atmosphere: new AtmosphereConfig(
                Enabled: AtmosphereEnabledBox.IsChecked == true,
                MistStrength: (float)Math.Round(MistSlider.Value, 2),
                HazeStrength: (float)Math.Round(HazeSlider.Value, 2),
                LightRaysStrength: (float)Math.Round(LightRaysSlider.Value, 2),
                ScatteringStrength: (float)Math.Round(ScatteringSlider.Value, 2)),
            Lighting: new LightingEnergyConfig(
                Enabled: LightingEnabledBox.IsChecked == true,
                BloomStrength: (float)Math.Round(BloomSlider.Value, 2),
                BloomThreshold: (float)Math.Round(ThresholdSlider.Value, 2),
                CursorLightStrength: (float)Math.Round(CursorLightSlider.Value, 2),
                ChromaticStrength: (float)Math.Round(ChromaticSlider.Value, 2)),
            Surface: new SurfaceGlassConfig(
                Enabled: SurfaceEnabledBox.IsChecked == true,
                RainAmount: (float)Math.Round(RainSlider.Value, 2),
                TrailStrength: (float)Math.Round(TrailSlider.Value, 2),
                ReflectionStrength: (float)Math.Round(ReflectionSlider.Value, 2)),
            Nature: new NatureAliveConfig(
                Enabled: NatureEnabledBox.IsChecked == true,
                WaterMode: water,
                CausticsStrength: (float)Math.Round(CausticsSlider.Value, 2),
                FoliageSway: (float)Math.Round(FoliageSwaySlider.Value, 2)),
            Finishing: new FinishingConfig(
                Exposure: (float)Math.Round(ExposureSlider.Value, 2),
                Contrast: (float)Math.Round(ContrastSlider.Value, 2),
                Saturation: (float)Math.Round(SaturationSlider.Value, 2),
                FilmGrain: (float)Math.Round(FilmGrainSlider.Value, 3),
                Vignette: (float)Math.Round(VignetteSlider.Value, 2)),
            Masks: _masks,
            QualityProfile: quality,
            CreatedAtUtc: DateTimeOffset.UtcNow,
            SourceEntryId: _sourceEntryId);
    }

    private async Task SendLivePreviewAsync()
    {
        var payload = JsonSerializer.Serialize(BuildRecipe());
        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.PreviewDynamicSceneParams, payload));
        LiveStatusText.Text = resp.Ok ? "Live desktop preview active." : resp.Message;
    }

    private void OnBrowseMaskClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not string maskKind)
            return;

        var dlg = new OpenFileDialog
        {
            Title = $"Select {maskKind} Mask",
            Filter = "Image Masks|*.png;*.jpg;*.jpeg;*.bmp;*.webp",
            CheckFileExists = true
        };

        if (dlg.ShowDialog(this) != true)
            return;

        _masks = maskKind switch
        {
            "Depth" => _masks with { DepthMapPath = dlg.FileName },
            "Motion" => _masks with { MotionMaskPath = dlg.FileName },
            "Foreground" => _masks with { ForegroundMaskPath = dlg.FileName },
            "Water" => _masks with { WaterMaskPath = dlg.FileName },
            "Lighting" => _masks with { LightingMaskPath = dlg.FileName },
            "Occlusion" => _masks with { OcclusionMaskPath = dlg.FileName },
            _ => _masks
        };
        UpdateMaskTextBoxes();
        TriggerPreviewDebounce();
    }

    private void OnClearMaskClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not string maskKind)
            return;

        _masks = maskKind switch
        {
            "Depth" => _masks with { DepthMapPath = null },
            "Motion" => _masks with { MotionMaskPath = null },
            "Foreground" => _masks with { ForegroundMaskPath = null },
            "Water" => _masks with { WaterMaskPath = null },
            "Lighting" => _masks with { LightingMaskPath = null },
            "Occlusion" => _masks with { OcclusionMaskPath = null },
            _ => _masks
        };
        UpdateMaskTextBoxes();
        TriggerPreviewDebounce();
    }

    private void OnPresetButtonClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is string presetName && DynamicScenePresets.FindByName(presetName) is { } preset)
        {
            ApplyPreset(preset);
            TriggerPreviewDebounce();
        }
    }

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        var preset = DynamicScenePresets.FindByName(_activePresetStyle) ?? DynamicScenePresets.All[0];
        ApplyPreset(preset);
        TriggerPreviewDebounce();
    }

    private void OnControlChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressPreview || !IsLoaded)
            return;

        UpdateValueLabels();
        TriggerPreviewDebounce();
    }

    private void TriggerPreviewDebounce()
    {
        _previewDebounceTimer.Stop();
        _previewDebounceTimer.Start();
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        _previewDebounceTimer.Stop();
        SavedRecipe = BuildRecipe();
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        _previewDebounceTimer.Stop();
        DialogResult = false;
        Close();
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            OnCancelClick(sender, e);
    }
}
