using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using ProjectWall.Core.Media;
using ProjectWall.Core.Security;

namespace ProjectWall.Core.Ipc;

public enum IpcCommandType
{
    ApplyWallpaper,
    TogglePause,
    SetPhysicsEnabled,
    ReloadSettings,
    GetStatus,
    GetMonitorCount,
    Shutdown,
    GetDiagnostics,
    SetDesktopIconsVisible,
    ApplyInteractivePreset,
    UpdateEffectParams,
    ApplyDynamicScene,
    PreviewDynamicSceneParams,
    ApplyWebWallpaper
}

public sealed record RendererDiagnostics(
    string State,
    double WorkingSetMb,
    string ActiveWallpaper,
    string LastError,
    int FpsCap,
    bool PhysicsEnabled,
    double CurrentFps = 0,
    long UptimeSeconds = 0,
    string Engine = "None",
    string PauseReason = "None",
    DateTimeOffset? LastRestartUtc = null,
    IReadOnlyList<string>? ErrorHistory = null);

public sealed record IpcRequest(IpcCommandType Command, string? Payload = null);
public sealed record IpcResponse(bool Ok, string Message);

public static class IpcProtocol
{
    public const int MaxRequestBytes = 8192;
    public const int MaxPayloadLength = 4096;

    public static string GetPipeName()
    {
        var sid = WindowsIdentity.GetCurrent().User?.Value ?? "default";
        return $"{AppDefaults.TemporaryName}.IPC.{sid}";
    }

    public static string GetUiShutdownEventName()
    {
        var sid = WindowsIdentity.GetCurrent().User?.Value ?? "default";
        return $@"Local\{AppDefaults.TemporaryName}.UiShutdown.{sid}";
    }

    public static bool TryValidateRequest(IpcRequest? request, out string error)
    {
        if (request is null)
        {
            error = "Request is null.";
            return false;
        }

        if (!Enum.IsDefined(request.Command))
        {
            error = "Unknown IPC command.";
            return false;
        }

        if (request.Payload is not null)
        {
            if (request.Payload.Length > MaxPayloadLength || request.Payload.IndexOf('\0') >= 0)
            {
                error = "IPC payload is invalid or exceeds size limit.";
                return false;
            }
        }

        switch (request.Command)
        {
            case IpcCommandType.ApplyWallpaper:
                if (string.IsNullOrWhiteSpace(request.Payload))
                {
                    error = "Wallpaper path is required.";
                    return false;
                }

                var sep = request.Payload.IndexOf('|');
                var pathPart = request.Payload;
                if (sep >= 0)
                {
                    if (!int.TryParse(request.Payload[..sep], out var monitorIdx) || monitorIdx < -1 || monitorIdx > 16)
                    {
                        error = "Invalid monitor index.";
                        return false;
                    }
                    pathPart = request.Payload[(sep + 1)..];
                }

                var pathValidation = WallpaperValidator.ValidateSourcePath(pathPart);
                if (!pathValidation.IsValid)
                {
                    error = pathValidation.Reason;
                    return false;
                }
                break;

            case IpcCommandType.SetPhysicsEnabled:
            case IpcCommandType.SetDesktopIconsVisible:
                if (!string.Equals(request.Payload, "true", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(request.Payload, "false", StringComparison.OrdinalIgnoreCase))
                {
                    error = "Boolean payload must be 'true' or 'false'.";
                    return false;
                }
                break;

            case IpcCommandType.ApplyInteractivePreset:
                if (string.IsNullOrWhiteSpace(request.Payload))
                {
                    error = "Interactive preset payload is required.";
                    return false;
                }

                var presetSep = request.Payload.IndexOf('|');
                var presetId = request.Payload;
                if (presetSep >= 0)
                {
                    if (!int.TryParse(request.Payload[..presetSep], out var presetMonIdx) || presetMonIdx < -1 || presetMonIdx > 16)
                    {
                        error = "Invalid monitor index.";
                        return false;
                    }
                    presetId = request.Payload[(presetSep + 1)..];
                }

                if (InteractivePresets.FindById(presetId) is null)
                {
                    error = "Unknown interactive preset.";
                    return false;
                }
                break;

            case IpcCommandType.UpdateEffectParams:
                if (string.IsNullOrWhiteSpace(request.Payload))
                {
                    error = "Effect parameters payload is required.";
                    return false;
                }

                EffectParamsUpdate? effectUpdate;
                try
                {
                    effectUpdate = JsonSerializer.Deserialize<EffectParamsUpdate>(request.Payload);
                }
                catch
                {
                    error = "Malformed effect parameters JSON.";
                    return false;
                }

                if (effectUpdate is null)
                {
                    error = "Effect parameters payload is empty.";
                    return false;
                }

                if (effectUpdate.Speed is < 0.2 or > 2.5)
                {
                    error = "Interactive speed must be between 0.2 and 2.5.";
                    return false;
                }

                if (effectUpdate.Intensity is < 0.1 or > 2.0)
                {
                    error = "Interactive intensity must be between 0.1 and 2.0.";
                    return false;
                }

                if (!string.IsNullOrWhiteSpace(effectUpdate.AccentHex) && !IsValidHexColor(effectUpdate.AccentHex))
                {
                    error = "Accent color must be a #RRGGBB hex value.";
                    return false;
                }

                if (effectUpdate.Difficulty.HasValue && !Enum.IsDefined(effectUpdate.Difficulty.Value))
                {
                    error = "Interactive difficulty is invalid.";
                    return false;
                }

                if (effectUpdate.StyleIndex is < 0 or > 5)
                {
                    error = "Interactive style index must be between 0 and 5.";
                    return false;
                }
                break;

            case IpcCommandType.ApplyDynamicScene:
                if (string.IsNullOrWhiteSpace(request.Payload))
                {
                    error = "Dynamic scene payload is required.";
                    return false;
                }

                var dynSep = request.Payload.IndexOf('|');
                var dynId = request.Payload;
                if (dynSep >= 0)
                {
                    if (!int.TryParse(request.Payload[..dynSep], out var dynMonIdx) || dynMonIdx < -1 || dynMonIdx > 16)
                    {
                        error = "Invalid monitor index.";
                        return false;
                    }
                    dynId = request.Payload[(dynSep + 1)..];
                }

                if (string.IsNullOrWhiteSpace(dynId) || dynId.Length > 64)
                {
                    error = "Invalid dynamic scene identifier.";
                    return false;
                }
                break;

            case IpcCommandType.ApplyWebWallpaper:
                if (string.IsNullOrWhiteSpace(request.Payload))
                {
                    error = "Web wallpaper payload is required.";
                    return false;
                }

                var webSep = request.Payload.IndexOf('|');
                var webId = request.Payload;
                if (webSep >= 0)
                {
                    if (!int.TryParse(request.Payload[..webSep], out var webMonIdx) || webMonIdx < -1 || webMonIdx > 16)
                    {
                        error = "Invalid monitor index.";
                        return false;
                    }
                    webId = request.Payload[(webSep + 1)..];
                }

                if (string.IsNullOrWhiteSpace(webId) || webId.Length > 64)
                {
                    error = "Invalid web wallpaper identifier.";
                    return false;
                }
                break;

            case IpcCommandType.PreviewDynamicSceneParams:
                if (string.IsNullOrWhiteSpace(request.Payload))
                {
                    error = "Dynamic scene recipe payload is required.";
                    return false;
                }

                DynamicSceneRecipe? recipe;
                try
                {
                    recipe = JsonSerializer.Deserialize<DynamicSceneRecipe>(request.Payload);
                }
                catch
                {
                    error = "Malformed dynamic scene recipe JSON.";
                    return false;
                }

                if (recipe is null || string.IsNullOrWhiteSpace(recipe.SourceImagePath))
                {
                    error = "Dynamic scene source image is required.";
                    return false;
                }

                var srcCheck = WallpaperValidator.ValidateSourcePath(recipe.SourceImagePath);
                if (!srcCheck.IsValid || srcCheck.IsVideo)
                {
                    error = srcCheck.IsVideo ? "Dynamic scenes require a static image source." : srcCheck.Reason;
                    return false;
                }
                break;
        }

        error = string.Empty;
        return true;
    }

    public static NamedPipeServerStream CreateUserScopedServer()
    {
        var security = new PipeSecurity();
        var user = WindowsIdentity.GetCurrent().User;
        if (user is not null)
        {
            security.AddAccessRule(new PipeAccessRule(
                user,
                PipeAccessRights.FullControl,
                AccessControlType.Allow));
        }

        return NamedPipeServerStreamAcl.Create(
            GetPipeName(),
            PipeDirection.InOut,
            4,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            MaxRequestBytes,
            MaxRequestBytes,
            security);
    }

    public static async Task<IpcResponse> SendAsync(IpcRequest request, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(request);
        if (Encoding.UTF8.GetByteCount(json) > MaxRequestBytes)
            return new IpcResponse(false, "IPC request exceeds maximum allowed size.");

        var timeoutMs = request.Command switch
        {
            IpcCommandType.ApplyWallpaper
            or IpcCommandType.ApplyWebWallpaper
            or IpcCommandType.ApplyInteractivePreset
            or IpcCommandType.ApplyDynamicScene
            or IpcCommandType.ReloadSettings => 12000,
            _ => 3000
        };

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(timeoutMs));

        try
        {
            using var client = new NamedPipeClientStream(".", GetPipeName(), PipeDirection.InOut, PipeOptions.Asynchronous);
            await client.ConnectAsync(timeoutCts.Token);

            using var writer = new StreamWriter(client, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(client, Encoding.UTF8, leaveOpen: true);

            await writer.WriteLineAsync(json.AsMemory(), timeoutCts.Token);
            var line = await reader.ReadLineAsync(timeoutCts.Token);
            if (string.IsNullOrWhiteSpace(line))
                return new IpcResponse(false, "Empty response from renderer.");

            return JsonSerializer.Deserialize<IpcResponse>(line) ?? new IpcResponse(false, "Invalid response.");
        }
        catch (OperationCanceledException)
        {
            return new IpcResponse(false, ct.IsCancellationRequested ? "Request canceled." : "Renderer timed out.");
        }
        catch (TimeoutException)
        {
            return new IpcResponse(false, "Renderer is not running.");
        }
        catch (Exception ex)
        {
            return new IpcResponse(false, ex.Message);
        }
    }

    private static bool IsValidHexColor(string hex)
    {
        if (hex.Length != 7 || hex[0] != '#')
            return false;

        for (var i = 1; i < 7; i++)
        {
            var c = hex[i];
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                return false;
        }

        return true;
    }
}
