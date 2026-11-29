namespace DisplaySwitcher.Core.Models;

/// <summary>Result of one hardware detection pass.</summary>
public sealed record DisplayInventory
{
    public required IReadOnlyList<GpuInfo> Gpus { get; init; }

    /// <summary>All connected displays, active first (ordered left to right), then inactive ones.</summary>
    public required IReadOnlyList<DisplayInfo> Displays { get; init; }

    public DateTimeOffset DetectedAt { get; init; } = DateTimeOffset.Now;

    /// <summary>Non-fatal problems encountered while detecting (shown in diagnostics).</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    public static DisplayInventory Empty { get; } = new() { Gpus = [], Displays = [] };

    public int ActiveCount => Displays.Count(d => d.IsActive);

    public DisplayInfo? Primary => Displays.FirstOrDefault(d => d.IsPrimary);

    public DisplayInfo? Find(string key) => Displays.FirstOrDefault(d => d.Key == key);

    /// <summary>GPUs that actually have display outputs.</summary>
    public IEnumerable<GpuInfo> DisplayGpus => Gpus.Where(g => !g.IsRenderOnly);
}
