using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using ProjectWall.Core.Ipc;

namespace ProjectWall.Renderer.Ipc;

internal sealed class IpcServer : IDisposable
{
    private readonly CancellationTokenSource _cts = new();
    private readonly Func<IpcRequest, IpcResponse> _handler;
    private readonly Func<NamedPipeServerStream> _serverFactory;
    private readonly TimeSpan _readTimeout;
    private readonly Task _listenTask;
    private bool _disposed;

    public IpcServer(
        Func<IpcRequest, IpcResponse> handler,
        Func<NamedPipeServerStream>? serverFactory = null,
        TimeSpan? readTimeout = null)
    {
        _handler = handler;
        _serverFactory = serverFactory ?? (() => IpcProtocol.CreateUserScopedServer());
        _readTimeout = readTimeout ?? TimeSpan.FromSeconds(3);
        _listenTask = Task.Run(ListenLoopAsync);
    }

    private async Task ListenLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                await using var server = _serverFactory();
                await server.WaitForConnectionAsync(_cts.Token);

                var (tooLarge, line) = await ReadBoundedLineAsync(server, IpcProtocol.MaxRequestBytes, _readTimeout, _cts.Token);
                using var writer = new StreamWriter(server, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };

                if (tooLarge)
                {
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new IpcResponse(false, "IPC request exceeds maximum size.")));
                    continue;
                }

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                IpcRequest? request;
                try
                {
                    request = JsonSerializer.Deserialize<IpcRequest>(line);
                }
                catch
                {
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new IpcResponse(false, "Malformed IPC JSON.")));
                    continue;
                }

                if (!IpcProtocol.TryValidateRequest(request, out var validationError))
                {
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new IpcResponse(false, validationError)));
                    continue;
                }

                var response = _handler(request!);
                await writer.WriteLineAsync(JsonSerializer.Serialize(response));
            }
            catch (OperationCanceledException) when (_cts.IsCancellationRequested)
            {
                break;
            }
            catch (OperationCanceledException)
            {
                // Per-client read timeout elapsed; close this connection and continue listening.
            }
            catch
            {
                try { await Task.Delay(200, _cts.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    private static async Task<(bool TooLarge, string? Line)> ReadBoundedLineAsync(
        NamedPipeServerStream server,
        int maxBytes,
        TimeSpan readTimeout,
        CancellationToken ct)
    {
        using var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        readCts.CancelAfter(readTimeout);

        var buffer = new byte[maxBytes + 1];
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await server.ReadAsync(buffer.AsMemory(total, buffer.Length - total), readCts.Token);
            if (read == 0)
                break;

            for (var i = total; i < total + read; i++)
            {
                if (buffer[i] == (byte)'\n')
                    return (false, Encoding.UTF8.GetString(buffer, 0, i).TrimEnd('\r'));
            }

            total += read;
            if (total > maxBytes)
                return (true, null);
        }

        return total == 0 ? (false, null) : (false, Encoding.UTF8.GetString(buffer, 0, total).TrimEnd('\r'));
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _cts.Cancel();
        try { _listenTask.Wait(500); } catch { }
        _cts.Dispose();
    }
}
