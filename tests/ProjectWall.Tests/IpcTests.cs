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
}
