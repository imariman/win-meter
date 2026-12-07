namespace WinMeter.Metrics;

internal static class LoadLevel
{
    public const string Normal = "";
    public const string High = "High";
    public const string Critical = "Critical";

    // Percent for most readings, degrees Celsius for temperature.
    public const double HighMark = 75;
    public const double CriticalMark = 90;

    public static string For(double percent)
    {
        if (percent >= CriticalMark)
        {
            return Critical;
        }

        if (percent >= HighMark)
        {
            return High;
        }

        return Normal;
    }

    // Low charge is the warning. A charger clears it.
    public static string ForBattery(double percent, bool charging)
    {
        if (charging || percent >= 30)
        {
            return Normal;
        }

        if (percent <= 15)
        {
            return Critical;
        }

        return High;
    }
}
