namespace CopilotPulse;

public static class DisplayModes
{
    public static string Normalize(string? value, bool legacyCompact) => value is "full" or "compact" or "mini" or "island" ? value : legacyCompact ? "compact" : "full";
    public static string Label(string value) => value == "island" ? "灵动岛" : value == "mini" ? "迷你数字" : value == "compact" ? "紧凑" : "完整";
}
