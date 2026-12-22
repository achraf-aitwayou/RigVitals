namespace RigVitals.Models;

/// <summary>
/// Serializable theme definition: named color slots (stored as "#RRGGBB" strings so the
/// JSON file stays human-editable) plus a corner radius shared by every themed surface.
/// </summary>
public sealed class AppThemeSettings
{
    public string Name { get; set; } = "RigVitals Cyan";

    /// <summary>Corner radius applied to cards, inputs, dropdowns, and the overlay chrome.</summary>
    public double CornerRadius { get; set; } = 6;

    // ---- Surfaces ----
    public string WindowBackground { get; set; } = "#0F1117";
    public string PanelBackground { get; set; } = "#171A23";
    public string CardBackground { get; set; } = "#26262E";
    public string CardBorder { get; set; } = "#3A3A44";
    public string RowAlternate { get; set; } = "#20242F";

    // ---- Inputs ----
    public string InputBackground { get; set; } = "#1E222D";
    public string InputBorder { get; set; } = "#3A4152";
    public string InputHover { get; set; } = "#4B5563";

    // ---- Text ----
    public string Text { get; set; } = "#F3F4F6";
    public string SubtleText { get; set; } = "#9CA3AF";

    // ---- Accents & status ----
    public string Accent { get; set; } = "#22D3EE";
    public string AccentHover { get; set; } = "#0E7490";
    public string Normal { get; set; } = "#4ADE80";
    public string Warm { get; set; } = "#FBBF24";
    public string Hot { get; set; } = "#F97316";
    public string Critical { get; set; } = "#EF4444";
    public string BannerBackground { get; set; } = "#3B1D1D";

    // ---- Graph series (strip-chart line colors, applied to ScottPlot) ----
    public string Series1 { get; set; } = "#EF4444";
    public string Series2 { get; set; } = "#F97316";
    public string Series3 { get; set; } = "#3B82F6";
    public string Series4 { get; set; } = "#22C55E";

    /// <summary>Shallow copy — every field is a string or value type, so this is safe.</summary>
    public AppThemeSettings Clone() => (AppThemeSettings)MemberwiseClone();

    /// <summary>The six shipped skins. Order matters: index 0 is the default.</summary>
    public static IReadOnlyList<AppThemeSettings> BuiltInPresets { get; } = new AppThemeSettings[]
    {
        new()
        {
            Name = "RigVitals Cyan", CornerRadius = 6,
            WindowBackground = "#0F1117", PanelBackground = "#171A23", CardBackground = "#26262E",
            CardBorder = "#3A3A44", RowAlternate = "#20242F",
            InputBackground = "#1E222D", InputBorder = "#3A4152", InputHover = "#4B5563",
            Text = "#F3F4F6", SubtleText = "#9CA3AF",
            Accent = "#22D3EE", AccentHover = "#0E7490",
            Normal = "#4ADE80", Warm = "#FBBF24", Hot = "#F97316", Critical = "#EF4444",
            BannerBackground = "#3B1D1D",
            Series1 = "#22D3EE", Series2 = "#F97316", Series3 = "#818CF8", Series4 = "#4ADE80",
        },
        new()
        {
            Name = "Afterburner Red", CornerRadius = 4,
            WindowBackground = "#0B0B0D", PanelBackground = "#151519", CardBackground = "#202026",
            CardBorder = "#4A2020", RowAlternate = "#1C1C22",
            InputBackground = "#1A1A1F", InputBorder = "#3F2A2A", InputHover = "#5A3A3A",
            Text = "#F5F5F5", SubtleText = "#A0A0A8",
            Accent = "#FF2A2A", AccentHover = "#A61B1B",
            Normal = "#4ADE80", Warm = "#FBBF24", Hot = "#F97316", Critical = "#FF3B3B",
            BannerBackground = "#3B1414",
            Series1 = "#FF2A2A", Series2 = "#FBBF24", Series3 = "#F97316", Series4 = "#4ADE80",
        },
        new()
        {
            Name = "Stealth Green", CornerRadius = 2,
            WindowBackground = "#050B06", PanelBackground = "#0B140D", CardBackground = "#122014",
            CardBorder = "#1E3A24", RowAlternate = "#0E1810",
            InputBackground = "#0E1A11", InputBorder = "#24402B", InputHover = "#35603E",
            Text = "#C9F5D0", SubtleText = "#6E9A77",
            Accent = "#22C55E", AccentHover = "#166534",
            Normal = "#4ADE80", Warm = "#FBBF24", Hot = "#F97316", Critical = "#EF4444",
            BannerBackground = "#2A1414",
            Series1 = "#22C55E", Series2 = "#A3E635", Series3 = "#38BDF8", Series4 = "#4ADE80",
        },
        new()
        {
            Name = "Amber Forge", CornerRadius = 10,
            WindowBackground = "#100D08", PanelBackground = "#1A1610", CardBackground = "#241E15",
            CardBorder = "#3D3324", RowAlternate = "#201A12",
            InputBackground = "#1E1912", InputBorder = "#3F3626", InputHover = "#5C4F38",
            Text = "#F5EAD5", SubtleText = "#A89878",
            Accent = "#F59E0B", AccentHover = "#B45309",
            Normal = "#A3E635", Warm = "#FBBF24", Hot = "#F97316", Critical = "#EF4444",
            BannerBackground = "#3B2A14",
            Series1 = "#F59E0B", Series2 = "#FB923C", Series3 = "#FBBF24", Series4 = "#A3E635",
        },
        new()
        {
            Name = "Synth Purple", CornerRadius = 8,
            WindowBackground = "#0D0A14", PanelBackground = "#151021", CardBackground = "#1F1730",
            CardBorder = "#382A52", RowAlternate = "#1A1428",
            InputBackground = "#191329", InputBorder = "#3A2B52", InputHover = "#524070",
            Text = "#F1E8FF", SubtleText = "#9C8FB8",
            Accent = "#A855F7", AccentHover = "#7E22CE",
            Normal = "#34D399", Warm = "#FBBF24", Hot = "#FB7185", Critical = "#F43F5E",
            BannerBackground = "#3B1430",
            Series1 = "#A855F7", Series2 = "#FB7185", Series3 = "#818CF8", Series4 = "#34D399",
        },
        new()
        {
            Name = "Arctic Light", CornerRadius = 6,
            WindowBackground = "#F3F5F9", PanelBackground = "#FFFFFF", CardBackground = "#EDF0F5",
            CardBorder = "#D6DBE4", RowAlternate = "#F7F9FC",
            InputBackground = "#FFFFFF", InputBorder = "#C4CBD8", InputHover = "#98A2B3",
            Text = "#1B2333", SubtleText = "#5C6577",
            Accent = "#0EA5E9", AccentHover = "#0369A1",
            Normal = "#16A34A", Warm = "#D97706", Hot = "#EA580C", Critical = "#DC2626",
            BannerBackground = "#FDECEC",
            Series1 = "#0EA5E9", Series2 = "#EA580C", Series3 = "#6366F1", Series4 = "#16A34A",
        },
    };
}