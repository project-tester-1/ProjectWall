using ProjectWall.Core.Ipc;
using Xunit;

namespace ProjectWall.Tests;

public class IpcTests
{
    [Fact]
    public async Task UserScopedPipeAcceptsConnectionAndReplies()
    {
        await using var server = IpcProtocol.CreateUserScopedServer();
        var acceptTask = server.WaitForConnectionAsync();

        var clientTask = IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetStatus));
        await acceptTask;

        using var reader = new StreamReader(server, leaveOpen: true);
        using var writer = new StreamWriter(server, leaveOpen: true) { AutoFlush = true };
        var line = await reader.ReadLineAsync();
        Assert.NotNull(line);
        await writer.WriteLineAsync("""{"Ok":true,"Message":"Active"}""");

        var resp = await clientTask;
        Assert.True(resp.Ok);
        Assert.Equal("Active", resp.Message);
    }

    [Fact]
    public async Task RejectsOversizedRequestBeforeConnecting()
    {
        var hugePayload = new string('a', IpcProtocol.MaxRequestBytes + 100);
        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ApplyWallpaper, hugePayload));

        Assert.False(resp.Ok);
        Assert.Contains("exceeds maximum", resp.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RejectsInvalidCommandEnumAndMalformedPayloads()
    {
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest((IpcCommandType)999), out _));
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ReloadSettings, "bad\0payload"), out _));
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.SetPhysicsEnabled, "maybe"), out _));
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ApplyWallpaper, "99|C:\\test.png"), out _));
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ApplyWallpaper, @"0|\\server\share\a.png"), out _));
        Assert.True(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.SetPhysicsEnabled, "true"), out _));
        Assert.True(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.SetDesktopIconsVisible, "false"), out _));
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.SetDesktopIconsVisible, "invalid"), out _));
        Assert.True(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.GetDiagnostics), out _));
    }

    [Fact]
    public async Task SendAsyncRespectsCallerCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetStatus), cts.Token);
        Assert.False(resp.Ok);
    }
}
