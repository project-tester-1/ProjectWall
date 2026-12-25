using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ProjectWall.Core.Media;

namespace ProjectWall.Core.Storage;

public sealed class DynamicSceneStore : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;
    private readonly TimeSpan _lockTimeout;
    private readonly Mutex _crossProcessMutex;
    private readonly Lock _inProcessLock = new();
    private List<DynamicSceneRecipe> _recipes = [];
    private bool _disposed;

    public IReadOnlyList<DynamicSceneRecipe> Recipes
    {
        get
        {
            lock (_inProcessLock)
            {
                return _recipes.ToList();
            }
        }
    }

    public DynamicSceneStore(AppPaths paths, TimeSpan? lockTimeout = null)
    {
        paths.EnsureDirectoriesExist();
        _filePath = Path.Combine(paths.ConfigDir, "dynamic_scenes.json");
        _lockTimeout = lockTimeout ?? TimeSpan.FromSeconds(5);
        var keyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_filePath.ToLowerInvariant())))[..16];
        _crossProcessMutex = new Mutex(false, $@"Local\ProjectWall.DynamicScenes.{keyHash}");
        Load();
    }

    public void Load()
    {
        WithCrossProcessLock(() =>
        {
            _recipes = ReadFromDisk();
        });
    }

    public DynamicSceneRecipe? FindById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;

        lock (_inProcessLock)
        {
            return _recipes.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));
        }
    }

    public void AddOrUpdate(DynamicSceneRecipe recipe)
    {
        WithCrossProcessLock(() =>
        {
            var latest = ReadFromDisk();
            latest.RemoveAll(r => string.Equals(r.Id, recipe.Id, StringComparison.OrdinalIgnoreCase));
            latest.Insert(0, recipe);
            WriteToDisk(latest);
            _recipes = latest;
        });
    }

    public void Remove(string id)
    {
        WithCrossProcessLock(() =>
        {
            var latest = ReadFromDisk();
            latest.RemoveAll(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));
            WriteToDisk(latest);
            _recipes = latest;
        });
    }

    private void WithCrossProcessLock(Action action)
    {
        lock (_inProcessLock)
        {
            var acquired = false;
            try
            {
                acquired = _crossProcessMutex.WaitOne(_lockTimeout);
            }
            catch (AbandonedMutexException)
            {
                acquired = true;
            }

            if (!acquired)
                throw new TimeoutException("Timed out waiting for DynamicSceneStore cross-process mutex.");

            try
            {
                action();
            }
            finally
            {
                try { _crossProcessMutex.ReleaseMutex(); } catch { }
            }
        }
    }

    private List<DynamicSceneRecipe> ReadFromDisk()
    {
        try
        {
            if (!File.Exists(_filePath))
                return [];

            using var fs = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs);
            var json = sr.ReadToEnd();
            var list = JsonSerializer.Deserialize<List<DynamicSceneRecipe>>(json) ?? [];
            return list.Select(Normalize).ToList();
        }
        catch
        {
            return [];
        }
    }

    public static DynamicSceneRecipe Normalize(DynamicSceneRecipe r)
    {
        if (r.Camera is not null && r.Motion is not null && r.Atmosphere is not null &&
            r.Lighting is not null && r.Surface is not null && r.Nature is not null &&
            r.Finishing is not null && r.Masks is not null)
        {
            return r;
        }

        var mappedStyle = r.PresetStyle switch
        {
            "Still Depth" => "Minimal Depth",
            "Dark Atmosphere" or "Sunlit Rays" => "Cinematic Landscape",
            "Cyber Pulse" => "Cyberpunk",
            "Rain & Mist" => "Rainy Window",
            _ => r.PresetStyle
        };
        var preset = DynamicScenePresets.FindByName(mappedStyle) ?? DynamicScenePresets.All[0];

        return r with
        {
            PresetStyle = string.IsNullOrWhiteSpace(mappedStyle) ? preset.Name : mappedStyle,
            Camera = r.Camera ?? preset.Camera,
            Motion = r.Motion ?? preset.Motion,
            Atmosphere = r.Atmosphere ?? preset.Atmosphere,
            Lighting = r.Lighting ?? preset.Lighting,
            Surface = r.Surface ?? preset.Surface,
            Nature = r.Nature ?? preset.Nature,
            Finishing = r.Finishing ?? preset.Finishing,
            Masks = r.Masks ?? new SceneMaskPaths()
        };
    }

    private void WriteToDisk(List<DynamicSceneRecipe> recipes)
    {
        var tmp = $"{_filePath}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(recipes, JsonOptions));
        File.Move(tmp, _filePath, overwrite: true);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _crossProcessMutex.Dispose();
    }
}
