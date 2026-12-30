namespace ReedSolomon.NET.Sample.Commands;

internal static class Format
{
    public static string Bytes(long bytes)
    {
        const long BytesPerKilobyte = 1024;
        const long BytesPerMegabyte = BytesPerKilobyte * 1024;
        const long BytesPerGigabyte = BytesPerMegabyte * 1024;

        return bytes switch
        {
            < BytesPerKilobyte => $"{bytes} B",
            < BytesPerMegabyte => $"{bytes / (double)BytesPerKilobyte:F1} KB",
            < BytesPerGigabyte => $"{bytes / (double)BytesPerMegabyte:F1} MB",
            _ => $"{bytes / (double)BytesPerGigabyte:F2} GB",
        };
    }

    public static string Duration(TimeSpan elapsed)
        => elapsed.TotalSeconds switch
        {
            < 1 => $"{elapsed.TotalMilliseconds:F0} ms",
            < 60 => $"{elapsed.TotalSeconds:F1} s",
            _ => $"{(int)elapsed.TotalMinutes}m {elapsed.Seconds:D2}s",
        };
}
