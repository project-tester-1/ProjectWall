using System.Drawing;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using ProjectWall.Core.Ipc;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;
using ProjectWall.Renderer.Ipc;
using ProjectWall.Renderer.Optimization;
using ProjectWall.Renderer.Rendering;
using Xunit;

namespace ProjectWall.Tests;

public class RendererAndScannerTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"pw_rnd_{Guid.NewGuid():N}");

    public RendererAndScannerTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task IpcServerSurvivesStalledClientTimeout()
    {
        var pipeName = $"ProjectWall.TestPipe.{Guid.NewGuid():N}";
        using var server = new IpcServer(
            req => new IpcResponse(true, $"Handled:{req.Command}"),
            () => new NamedPipeServerStream(
                pipeName,
                PipeDirection.InOut,
                1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous),
            readTimeout: TimeSpan.FromMilliseconds(250));

        // 1. Connect a stalled client that sends partial data with no newline.
        using (var stalledClient = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous))
        {
            await stalledClient.ConnectAsync(2000);
            var partial = Encoding.UTF8.GetBytes("{\"Command\":0");
            await stalledClient.WriteAsync(partial);
            await stalledClient.FlushAsync();
            await Task.Delay(450);
        }

        // 2. Subsequent valid client must still be served cleanly.
        using var healthyClient = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await healthyClient.ConnectAsync(2000);

        using var writer = new StreamWriter(healthyClient, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
        using var reader = new StreamReader(healthyClient, Encoding.UTF8, leaveOpen: true);

        await writer.WriteLineAsync(JsonSerializer.Serialize(new IpcRequest(IpcCommandType.GetStatus)));
        var responseLine = await reader.ReadLineAsync();

        Assert.NotNull(responseLine);
        var response = JsonSerializer.Deserialize<IpcResponse>(responseLine!);
        Assert.NotNull(response);
        Assert.True(response!.Ok);
        Assert.Equal("Handled:GetStatus", response.Message);
    }

    [Fact]
    public async Task ResourceWatchdogConcurrentInitializeAndDisposeDoesNotRace()
    {
        for (var iteration = 0; iteration < 3; iteration++)
        {
            var watchdog = new ResourceWatchdog();
            var tasks = new List<Task>
            {
                Task.Run(() => watchdog.InitializeGpuCounters()),
                Task.Run(() => watchdog.SampleGpuPercent()),
                Task.Run(() => watchdog.Dispose())
            };

            await Task.WhenAll(tasks);
            Assert.Equal(0.0, watchdog.SampleGpuPercent());
        }

        Assert.True(ResourceWatchdog.SampleProcessTreeMemoryMb() > 0.0);
    }

    [Fact]
    public void D3D11PresenterComputeFitRectsHandlesAllModes()
    {
        var (stretchSrc, stretchDst) = D3D11Presenter.ComputeFitRects(1920, 1080, 2560, 1080, WallpaperFitMode.Stretch);
        Assert.Equal(new Rectangle(0, 0, 1920, 1080), stretchSrc);
        Assert.Equal(new Rectangle(0, 0, 2560, 1080), stretchDst);

        var (centerSrc, centerDst) = D3D11Presenter.ComputeFitRects(800, 600, 1920, 1080, WallpaperFitMode.Center);
        Assert.Equal(new Rectangle(0, 0, 800, 600), centerSrc);
        Assert.Equal(new Rectangle(560, 240, 800, 600), centerDst);

        var (fitSrc, fitDst) = D3D11Presenter.ComputeFitRects(1920, 1080, 1000, 1000, WallpaperFitMode.Fit);
        Assert.Equal(new Rectangle(0, 0, 1920, 1080), fitSrc);
        Assert.Equal(new Rectangle(0, 219, 1000, 562), fitDst);

        var (fillSrc, fillDst) = D3D11Presenter.ComputeFitRects(1920, 1080, 1000, 1000, WallpaperFitMode.Fill);
        Assert.Equal(new Rectangle(420, 0, 1080, 1080), fillSrc);
        Assert.Equal(new Rectangle(0, 0, 1000, 1000), fillDst);

        var (panLeftSrc, _) = D3D11Presenter.ComputeFitRects(1920, 1080, 1000, 1000, WallpaperFitMode.Fill, offsetX: -1.0, offsetY: 0.0);
        Assert.Equal(new Rectangle(0, 0, 1080, 1080), panLeftSrc);

        var (panRightSrc, _) = D3D11Presenter.ComputeFitRects(1920, 1080, 1000, 1000, WallpaperFitMode.Fill, offsetX: 1.0, offsetY: 0.0);
        Assert.Equal(new Rectangle(840, 0, 1080, 1080), panRightSrc);
    }

    [Fact]
    public void LocalMalwareScannerExitsWithoutBlockingOnMissingTargetOrMissingCli()
    {
        var missingFile = Path.Combine(_tempDir, "does_not_exist.png");
        var missingTargetResult = LocalMalwareScanner.ScanFile(missingFile);
        Assert.Equal(AvScanOutcome.ScannerUnavailable, missingTargetResult.Outcome);

        var realFile = Path.Combine(_tempDir, "sample.png");
        File.WriteAllBytes(realFile, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        var missingCliResult = LocalMalwareScanner.ScanFileWithCli(
            realFile,
            Path.Combine(_tempDir, "MissingScanner.exe"),
            timeoutMs: 500);
        Assert.Equal(AvScanOutcome.ScannerUnavailable, missingCliResult.Outcome);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch
        {
        }
    }
}
