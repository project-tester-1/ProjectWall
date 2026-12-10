using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;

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
    GetDiagnostics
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
    public static string GetPipeName()
    {
        var sid = WindowsIdentity.GetCurrent().User?.Value ?? "default";
        return $"{AppDefaults.TemporaryName}.IPC.{sid}";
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
            4096,
            4096,
            security);
    }

    public static async Task<IpcResponse> SendAsync(IpcRequest request, CancellationToken ct = default)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", GetPipeName(), PipeDirection.InOut, PipeOptions.Asynchronous);
            await client.ConnectAsync(1500, ct);

            using var writer = new StreamWriter(client, leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(client, leaveOpen: true);

            await writer.WriteLineAsync(JsonSerializer.Serialize(request));
            var line = await reader.ReadLineAsync(ct);
            if (string.IsNullOrWhiteSpace(line))
                return new IpcResponse(false, "Empty response from renderer.");

            return JsonSerializer.Deserialize<IpcResponse>(line) ?? new IpcResponse(false, "Invalid response.");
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
