namespace RigVitals.Models;

/// <summary>
/// Overlay HUD styling: background opacity (0 = fully transparent "floating text"),
/// text scale, text shadow, footer hint, and color slots stored as "#RRGGBB"
/// so overlay.json stays human-editable (same convention as AppThemeSettings).
/// </summary>
public sealed class OverlaySettings
{
    public string Name { get; set; } = "RigVitals Cyan";

    /// <summary>Card background opacity in percent (0–95). 0 means floating text.</summary>
    public int BackgroundOpacity { get; set; } = 0;

    /// <summary>Base value font size (12 / 14 / 16). Labels, footer and header derive from it.</summary>
    public int TextScale { get; set; } = 14;

    public bool TextShadow { get; set; } = true;
    public bool ShowFooterHint { get; set; }

    // Color slots ("#RRGGBB").
    public string LabelColor { get; set; } = "#9A9AA6";   // labels, header, footer
    public string ValueColor { get; set; } = "#4ADE80";   // CPU/GPU temperature values
    public string FpsColor { get; set; } = "#4ADE80";     // FPS, 1% low, frame time
    public string HotColor { get; set; } = "#F97316";     // CPU/GPU load, memory
    public string CardTint { get; set; } = "#141418";     // card background hue (alpha from opacity)

    public OverlaySettings Clone() => (OverlaySettings)MemberwiseClone();

    public static IReadOnlyList<OverlaySettings> BuiltInPresets { get; } =
    [
        new()
        {
            Name = "RigVitals Cyan", BackgroundOpacity = 0, TextScale = 14, TextShadow = true, ShowFooterHint = false,
            LabelColor = "#9A9AA6", ValueColor = "#4ADE80", FpsColor = "#4ADE80", HotColor = "#F97316", CardTint = "#141418",
        },
        new()
        {
            Name = "RTSS Amber", BackgroundOpacity = 0, TextScale = 14, TextShadow = true, ShowFooterHint = false,
            LabelColor = "#9C8A5A", ValueColor = "#FFB000", FpsColor = "#FFB000", HotColor = "#FF6A00", CardTint = "#100D08",
        },
        new()
        {
            Name = "Afterburner Red", BackgroundOpacity = 65, TextScale = 14, TextShadow = true, ShowFooterHint = false,
            LabelColor = "#A0A0A8", ValueColor = "#FF2A2A", FpsColor = "#FF2A2A", HotColor = "#FF3B3B", CardTint = "#0B0B0D",
        },
        new()
        {
            Name = "FPS Green", BackgroundOpacity = 0, TextScale = 14, TextShadow = true, ShowFooterHint = false,
            LabelColor = "#6E9A77", ValueColor = "#4ADE80", FpsColor = "#4ADE80", HotColor = "#F97316", CardTint = "#050B06",
        },
        new()
        {
            Name = "Stealth White", BackgroundOpacity = 0, TextScale = 14, TextShadow = true, ShowFooterHint = false,
            LabelColor = "#9CA3AF", ValueColor = "#F3F4F6", FpsColor = "#F3F4F6", HotColor = "#EF4444", CardTint = "#000000",
        },
        new()
        {
            Name = "Synth Purple", BackgroundOpacity = 65, TextScale = 14, TextShadow = true, ShowFooterHint = false,
            LabelColor = "#9C8FB8", ValueColor = "#A855F7", FpsColor = "#A855F7", HotColor = "#FB7185", CardTint = "#0D0A14",
        },
        // Colors are re-derived from the live theme skin whenever this preset is applied.
        new()
        {
            Name = "Match App Skin", BackgroundOpacity = 65, TextScale = 14, TextShadow = true, ShowFooterHint = false,
            LabelColor = "#9A9AA6", ValueColor = "#4ADE80", FpsColor = "#4ADE80", HotColor = "#F97316", CardTint = "#141418",
        },
    ];

    public const string MatchSkinPresetName = "Match App Skin";
}