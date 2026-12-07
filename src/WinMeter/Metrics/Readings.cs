namespace WinMeter.Metrics;

// Pid is 0 when the row stands for a name rather than one process, as in the minute history.
public readonly record struct ProcessLoad(int Pid, string Name, double CpuPercent, long MemoryBytes);

public readonly record struct DiskVolume(string Name, double UsedPercent, long FreeBytes, long TotalBytes);

public readonly record struct GpuAdapter(string Name, double Percent, long DedicatedUsedBytes, long DedicatedBytes, long SharedUsedBytes);

public readonly record struct ThermalZone(string Name, double Celsius);

// Engine is the busiest engine type of the process, such as 3D or VideoDecode; Pid is 0 when
// the row stands for a name rather than one process, as in the minute history.
public readonly record struct GpuProcessLoad(int Pid, string Name, double Percent, string Engine);
