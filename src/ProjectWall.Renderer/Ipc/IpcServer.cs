using System.Text.Json;
using ProjectWall.Core.Ipc;

namespace ProjectWall.Renderer.Ipc;

internal sealed class IpcServer : IDisposable
{
    private readonly CancellationTokenSource _cts = new();
    private readonly Func<IpcRequest, IpcResponse> _handler;
    private readonly Task _listenTask;

    public IpcServer(Func<IpcRequest, IpcResponse> handler)
    {
        _handler = handler;
        _listenTask = Task.Run(ListenLoopAsync);
    }

    private async Task ListenLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                await using var server = IpcProtocol.CreateUserScopedServer();
                await server.WaitForConnectionAsync(_cts.Token);

                using var reader = new StreamReader(server, leaveOpen: true);
                using var writer = new StreamWriter(server, leaveOpen: true) { AutoFlush = true };

                using var readCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
                readCts.CancelAfter(TimeSpan.FromSeconds(3));
                var line = await reader.ReadLineAsync(readCts.Token);
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var request = JsonSerializer.Deserialize<IpcRequest>(line);
                var response = request is not null
                    ? _handler(request)
                    : new IpcResponse(false, "Malformed IPC request.");

                await writer.WriteLineAsync(JsonSerializer.Serialize(response));
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(250, _cts.Token).ConfigureAwait(false);
            }
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _listenTask.Wait(500); } catch { }
        _cts.Dispose();
    }
}
