using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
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
    SetDesktopIconsVisible
}

public sealed record RendererDiagnostics(
    string State,
    double WorkingSetMb,
    string ActiveWallpaper,
    string LastError,
    int FpsCap,
    bool PhysicsEnabled);

public sealed record IpcRequest(IpcCommandType Command, string? Payload = null);
public sealed record IpcResponse(bool Ok, string Message);

public static class IpcProtocol
{
    public const int MaxRequestBytes = 4096;
    public const int MaxPayloadLength = 2048;

    public static string GetPipeName()
    {
        var sid = WindowsIdentity.GetCurrent().User?.Value ?? "default";
        return $"{AppDefaults.TemporaryName}.IPC.{sid}";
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

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(2000));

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
}
