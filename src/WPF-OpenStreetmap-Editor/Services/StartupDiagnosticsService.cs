using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace WPF_OpenStreetmap_Editor.Services;

public enum StartupCheckState {
    Pending,
    Running,
    Passed,
    Warning,
    Failed,
    Skipped
}

public sealed record StartupProgressUpdate(
    string StepId,
    string Title,
    string Detail,
    StartupCheckState State,
    double Progress);

public sealed record StartupCheckResult(
    string StepId,
    string Title,
    string Detail,
    StartupCheckState State);

public sealed class StartupDiagnosticsService : IDisposable {
    private const int TileProbeZoom = 1;
    private const int MaxConcurrentTileProbes = 4;
    private const long MinimumAvailableMemoryBytes = 512L * 1024 * 1024;
    private const double MinimumAvailableMemoryRatio = 0.08;
    private const long MinimumDiskFreeBytes = 512L * 1024 * 1024;
    private const double MinimumDiskFreeRatio = 0.05;
    private static readonly TimeSpan TileProbeTimeout = TimeSpan.FromSeconds(4);
    private readonly AppSettings _settings;
    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;
    private bool _disposed;

    public AppUpdateCheckResult? LastUpdateCheckResult { get; private set; }

    public StartupDiagnosticsService(AppSettings? settings = null, HttpClient? http = null) {
        _settings = settings ?? AppSettingsService.Load();
        AppSettingsService.EnsureDefaults(_settings);

        _ownsHttpClient = http is null;
        _http = http ?? new HttpClient {
            Timeout = Timeout.InfiniteTimeSpan
        };
        if (!_http.DefaultRequestHeaders.UserAgent.Any()) {
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("WPF-OpenStreetmap-Editor/0.1");
        }
    }

    public async Task<IReadOnlyList<StartupCheckResult>> RunAsync(
        IProgress<StartupProgressUpdate>? progress = null,
        CancellationToken ct = default) {
        Logger.Startup("启动诊断开始");
        List<StartupCheckResult> results = [];

        results.Add(RunLocalStep(
            progress,
            "paths",
            Localize("Startup.Step.Paths.Title"),
            Localize("Startup.Step.Paths.Running"),
            0.04,
            0.14,
            EnsureAppDirectories));

        results.Add(RunLocalStep(
            progress,
            "hardware",
            Localize("Startup.Step.Hardware.Title"),
            Localize("Startup.Step.Hardware.Running"),
            0.16,
            0.28,
            CheckHardware));

        results.Add(RunLocalStep(
            progress,
            "memory",
            Localize("Startup.Step.Memory.Title"),
            Localize("Startup.Step.Memory.Running"),
            0.30,
            0.43,
            CheckMemory));

        results.Add(RunLocalStep(
            progress,
            "disk",
            Localize("Startup.Step.Disk.Title"),
            Localize("Startup.Step.Disk.Running"),
            0.45,
            0.56,
            CheckDisk));

        results.AddRange(await ProbeTileSourcesAsync(progress, ct).ConfigureAwait(false));
        results.Add(await CheckForUpdatesAsync(progress, ct).ConfigureAwait(false));

        Report(
            progress,
            "ready",
            Localize("Startup.Step.Ready.Title"),
            Localize("Startup.Step.Ready.Detail"),
            StartupCheckState.Passed,
            1.0);
        Logger.Startup("启动诊断完成");
        return results;
    }

    public async Task<StartupCheckResult> ProbeTileSourceAsync(TileSourcePreset source, CancellationToken ct = default) {
        if (string.IsNullOrWhiteSpace(source.Source)) {
            return new StartupCheckResult(GetTileStepId(source), source.Name, Localize("Startup.Step.Tiles.EmptyUrl"), StartupCheckState.Skipped);
        }

        if (RequiresAccessToken(source.Source) && string.IsNullOrWhiteSpace(source.AccessToken)) {
            return new StartupCheckResult(GetTileStepId(source), source.Name, Localize("Startup.Step.Tiles.TokenSkipped"), StartupCheckState.Skipped);
        }

        try {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TileProbeTimeout);
            using var tileService = new TileService(_http);
            tileService.ParseUrlTemplate(source.Source, null);
            tileService.ApplySourceOptions(source.MapMaxZoom, source.ImageMaxZoom, source.NoTileEtags, source.NoTileMd5s);
            await tileService.InitializeSourceAsync(source.AccessToken, timeoutCts.Token).ConfigureAwait(false);

            var zoom = Math.Clamp(TileProbeZoom, GeoConverter.MinZoom, Math.Max(GeoConverter.MinZoom, tileService.ImageMaxZoom));
            var tileCount = GeoConverter.GetTileCount(zoom);
            var tileX = tileCount / 2;
            var tileY = tileCount / 2;
            var url = tileService.BuildTileUrl(zoom, tileX, tileY, source.AccessToken);
            if (string.IsNullOrWhiteSpace(url)) {
                return new StartupCheckResult(GetTileStepId(source), source.Name, Localize("Startup.Step.Tiles.ProbeUrlFailed"), StartupCheckState.Warning);
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, url);

            using var response = await _http
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
                .ConfigureAwait(false);

            var host = GetHost(url);
            if ((int)response.StatusCode >= 200 && (int)response.StatusCode < 400) {
                var mediaType = response.Content.Headers.ContentType?.MediaType;
                if (!string.IsNullOrEmpty(mediaType) &&
                    !mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) {
                    return new StartupCheckResult(
                        GetTileStepId(source),
                        source.Name,
                        FormatLocalized("Startup.Step.Tiles.NonImageResponse", host, mediaType),
                        StartupCheckState.Warning);
                }

                return new StartupCheckResult(
                    GetTileStepId(source),
                    source.Name,
                    $"{host} HTTP {(int)response.StatusCode}",
                    StartupCheckState.Passed);
            }

            return new StartupCheckResult(
                GetTileStepId(source),
                source.Name,
                $"{host} HTTP {(int)response.StatusCode} {response.ReasonPhrase}",
                StartupCheckState.Warning);
        } catch (OperationCanceledException) when (!ct.IsCancellationRequested) {
            return new StartupCheckResult(GetTileStepId(source), source.Name, Localize("Startup.Step.Tiles.Timeout"), StartupCheckState.Warning);
        } catch (Exception unsafeException) {
            var ex = new InvalidOperationException(Logger.RedactSensitiveData(unsafeException.Message));
            return new StartupCheckResult(
                GetTileStepId(source),
                source.Name,
                FormatLocalized("Startup.Step.Tiles.ConnectFailed", ex.Message),
                StartupCheckState.Warning);
        }
    }

    public static bool IsMemoryLow(ulong totalBytes, ulong availableBytes) {
        if (totalBytes == 0) return false;

        return availableBytes < (ulong)MinimumAvailableMemoryBytes ||
            (double)availableBytes / totalBytes < MinimumAvailableMemoryRatio;
    }

    public static bool IsDiskLow(long totalBytes, long availableBytes) {
        if (totalBytes <= 0) return false;

        return availableBytes < MinimumDiskFreeBytes ||
            (double)availableBytes / totalBytes < MinimumDiskFreeRatio;
    }

    public void Dispose() {
        if (_disposed) return;

        _disposed = true;
        if (_ownsHttpClient) {
            _http.Dispose();
        }
    }

    private async Task<IReadOnlyList<StartupCheckResult>> ProbeTileSourcesAsync(
        IProgress<StartupProgressUpdate>? progress,
        CancellationToken ct) {
        var sources = _settings.TileSources.ToList();
        var tilesTitle = Localize("Startup.Step.Tiles.Title");
        if (sources.Count == 0) {
            var skipped = new StartupCheckResult("tiles", tilesTitle, Localize("Startup.Step.Tiles.NoSources"), StartupCheckState.Skipped);
            Report(progress, skipped.StepId, skipped.Title, skipped.Detail, skipped.State, 0.94);
            return [skipped];
        }

        Report(
            progress,
            "tiles",
            tilesTitle,
            FormatLocalized("Startup.Step.Tiles.Preparing", sources.Count),
            StartupCheckState.Running,
            0.58);

        var results = new StartupCheckResult?[sources.Count];
        var completed = 0;
        using var semaphore = new SemaphoreSlim(MaxConcurrentTileProbes, MaxConcurrentTileProbes);
        var tasks = sources.Select(async (source, index) => {
            await semaphore.WaitAsync(ct).ConfigureAwait(false);
            try {
                Report(progress, GetTileStepId(source), source.Name, Localize("Startup.Step.Tiles.Probing"), StartupCheckState.Running, 0.60);
                var result = await ProbeTileSourceAsync(source, ct).ConfigureAwait(false);
                results[index] = result;
                var done = Interlocked.Increment(ref completed);
                var stepProgress = 0.60 + done / (double)sources.Count * 0.32;
                Report(progress, result.StepId, result.Title, result.Detail, result.State, stepProgress);
            } finally {
                semaphore.Release();
            }
        });

        await Task.WhenAll(tasks).ConfigureAwait(false);

        var completedResults = results.OfType<StartupCheckResult>().ToList();
        var warningCount = completedResults.Count(result => result.State is StartupCheckState.Warning or StartupCheckState.Failed);
        var skippedCount = completedResults.Count(result => result.State == StartupCheckState.Skipped);
        var aggregateState = warningCount == 0 ? StartupCheckState.Passed : StartupCheckState.Warning;
        var detail = warningCount == 0
            ? FormatLocalized("Startup.Step.Tiles.Completed", completedResults.Count)
            : FormatLocalized("Startup.Step.Tiles.CompletedWithIssues", completedResults.Count, warningCount, skippedCount);
        var aggregate = new StartupCheckResult("tiles", tilesTitle, detail, aggregateState);
        Report(progress, aggregate.StepId, aggregate.Title, aggregate.Detail, aggregate.State, 0.94);

        return [aggregate, .. completedResults];
    }

    private async Task<StartupCheckResult> CheckForUpdatesAsync(
        IProgress<StartupProgressUpdate>? progress,
        CancellationToken ct) {
        const string stepId = "updates";
        var title = Localize("Startup.Step.Updates.Title");

        Report(progress, stepId, title, Localize("Startup.Step.Updates.Running"), StartupCheckState.Running, 0.95);
        using var updates = new AppUpdateService(_http);
        LastUpdateCheckResult = await updates.CheckCurrentAssemblyAsync(ct).ConfigureAwait(false);

        var state = LastUpdateCheckResult.State switch {
            AppUpdateCheckState.UpToDate => StartupCheckState.Passed,
            AppUpdateCheckState.UpdateAvailable => StartupCheckState.Warning,
            _ => StartupCheckState.Warning
        };
        var result = new StartupCheckResult(stepId, title, LastUpdateCheckResult.Detail, state);
        Report(progress, result.StepId, result.Title, result.Detail, result.State, 0.98);
        return result;
    }

    private StartupCheckResult RunLocalStep(
        IProgress<StartupProgressUpdate>? progress,
        string stepId,
        string title,
        string runningDetail,
        double startProgress,
        double endProgress,
        Func<StartupCheckResult> run) {
        Report(progress, stepId, title, runningDetail, StartupCheckState.Running, startProgress);
        try {
            var result = run();
            Report(progress, stepId, title, result.Detail, result.State, endProgress);
            return result;
        } catch (Exception ex) {
            var failed = new StartupCheckResult(stepId, title, ex.Message, StartupCheckState.Failed);
            Report(progress, stepId, title, failed.Detail, failed.State, endProgress);
            return failed;
        }
    }

    private StartupCheckResult EnsureAppDirectories() {
        Directory.CreateDirectory(AppPaths.TileCacheDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(AppPaths.SettingsFile)!);
        Directory.CreateDirectory(Path.GetDirectoryName(AppPaths.StartupLogFile)!);

        var probePath = Path.Combine(AppPaths.DataDirectory, $".startup_write_probe_{Guid.NewGuid():N}.tmp");
        File.WriteAllText(probePath, "ok");
        File.Delete(probePath);

        return new StartupCheckResult(
            "paths",
            Localize("Startup.Step.Paths.Title"),
            FormatLocalized("Startup.Step.Paths.Detail", AppPaths.StartupLogFile),
            StartupCheckState.Passed);
    }

    private static StartupCheckResult CheckHardware() {
        var os = RuntimeInformation.OSDescription.Trim();
        var detail = FormatLocalized(
            "Startup.Step.Hardware.Detail",
            Environment.ProcessorCount,
            RuntimeInformation.ProcessArchitecture,
            os);
        return new StartupCheckResult("hardware", Localize("Startup.Step.Hardware.Title"), detail, StartupCheckState.Passed);
    }

    private static StartupCheckResult CheckMemory() {
        var title = Localize("Startup.Step.Memory.Title");
        var memory = GetMemorySnapshot();
        if (memory.TotalBytes == 0) {
            return new StartupCheckResult("memory", title, Localize("Startup.Step.Memory.Unavailable"), StartupCheckState.Warning);
        }

        var isLow = IsMemoryLow(memory.TotalBytes, memory.AvailableBytes);
        var available = FormatBytes(memory.AvailableBytes);
        var total = FormatBytes(memory.TotalBytes);
        var detail = memory.MemoryLoad is null
            ? FormatLocalized("Startup.Step.Memory.Detail", available, total)
            : FormatLocalized("Startup.Step.Memory.DetailWithLoad", available, total, memory.MemoryLoad.Value);
        return new StartupCheckResult(
            "memory",
            title,
            detail,
            isLow ? StartupCheckState.Warning : StartupCheckState.Passed);
    }

    private static StartupCheckResult CheckDisk() {
        var title = Localize("Startup.Step.Disk.Title");
        var root = Path.GetPathRoot(AppPaths.DataDirectory);
        if (string.IsNullOrWhiteSpace(root)) {
            return new StartupCheckResult("disk", title, Localize("Startup.Step.Disk.UnknownDrive"), StartupCheckState.Warning);
        }

        var drive = new DriveInfo(root);
        if (!drive.IsReady) {
            return new StartupCheckResult("disk", title, FormatLocalized("Startup.Step.Disk.NotReady", root), StartupCheckState.Failed);
        }

        var isLow = IsDiskLow(drive.TotalSize, drive.AvailableFreeSpace);
        var detail = FormatLocalized(
            "Startup.Step.Disk.Detail",
            root,
            FormatBytes((ulong)drive.AvailableFreeSpace),
            FormatBytes((ulong)drive.TotalSize));
        return new StartupCheckResult(
            "disk",
            title,
            detail,
            isLow ? StartupCheckState.Warning : StartupCheckState.Passed);
    }

    private static MemorySnapshot GetMemorySnapshot() {
        if (OperatingSystem.IsWindows() && TryGetWindowsMemoryStatus(out var windowsMemory)) {
            return windowsMemory;
        }

        var gcInfo = GC.GetGCMemoryInfo();
        if (gcInfo.TotalAvailableMemoryBytes <= 0) {
            return new MemorySnapshot(0, 0, null);
        }

        var total = (ulong)gcInfo.TotalAvailableMemoryBytes;
        var used = (ulong)Math.Max(0, GC.GetTotalMemory(forceFullCollection: false));
        return new MemorySnapshot(total, total > used ? total - used : 0, null);
    }

    private static bool TryGetWindowsMemoryStatus(out MemorySnapshot snapshot) {
        var status = new MemoryStatusEx {
            Length = (uint)Marshal.SizeOf<MemoryStatusEx>()
        };
        if (!GlobalMemoryStatusEx(ref status)) {
            snapshot = new MemorySnapshot(0, 0, null);
            return false;
        }

        snapshot = new MemorySnapshot(status.TotalPhys, status.AvailPhys, status.MemoryLoad);
        return true;
    }

    private static void Report(
        IProgress<StartupProgressUpdate>? progress,
        string stepId,
        string title,
        string detail,
        StartupCheckState state,
        double progressValue) {
        var normalizedProgress = Math.Clamp(progressValue, 0, 1);
        progress?.Report(new StartupProgressUpdate(stepId, title, detail, state, normalizedProgress));
        Logger.Startup($"{title}: {state} - {detail}");
    }

    private static string GetTileStepId(TileSourcePreset source) {
        return $"tile:{source.Name}";
    }

    private static bool RequiresAccessToken(string source) {
        if (source.IndexOf("{access_token}", StringComparison.OrdinalIgnoreCase) >= 0 ||
            source.IndexOf("{token}", StringComparison.OrdinalIgnoreCase) >= 0) {
            return true;
        }

        try {
            return TileSourceDefinition.Parse(source).IsBing;
        } catch (NotSupportedException) {
            return false;
        }
    }

    private static string Localize(string key) {
        return LocalizationService.Instance.GetString(key);
    }

    private static string FormatLocalized(string key, params object?[] args) {
        return LocalizationService.Instance.Format(key, args);
    }

    private static string GetHost(string url) {
        return Uri.TryCreate(RedactSensitiveQueryValues(url), UriKind.Absolute, out var uri)
            ? uri.Host
            : Localize("Startup.Step.Tiles.UnknownHost");
    }

    private static string RedactSensitiveQueryValues(string url) {
        return Regex.Replace(
            url,
            @"(?i)([?&](?:access_token|token|key|api_key)=)[^&]+",
            "$1***");
    }

    private static string FormatBytes(ulong bytes) {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var value = (double)bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1) {
            value /= 1024;
            unit++;
        }

        return $"{value:0.#} {units[unit]}";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    private sealed record MemorySnapshot(ulong TotalBytes, ulong AvailableBytes, uint? MemoryLoad);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

}
