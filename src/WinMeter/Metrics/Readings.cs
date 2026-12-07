namespace WinMeter.Metrics;

// Pid is 0 when the row stands for a name rather than one process, as in the minute history.
public readonly record struct ProcessLoad(int Pid, string Name, double CpuPercent, long MemoryBytes)
{
    // When the process started, as a FILETIME, read in the same sample as the pid. End task
    // compares it with the process it opens, so a pid Windows has reused is never ended. 0 if unknown.
    public long Created { get; init; }
}

public readonly record struct DiskVolume(string Name, double UsedPercent, long FreeBytes, long TotalBytes);

public readonly record struct GpuAdapter(string Name, double Percent, long DedicatedUsedBytes, long DedicatedBytes, long SharedUsedBytes);

public readonly record struct ThermalZone(string Name, double Celsius);

// Engine is the busiest engine type of the process, such as 3D or VideoDecode; Pid is 0 when
// the row stands for a name rather than one process, as in the minute history.
public readonly record struct GpuProcessLoad(int Pid, string Name, double Percent, string Engine)
{
    // As ProcessLoad.Created.
    public long Created { get; init; }
}
