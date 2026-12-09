using System.Collections.Generic;

namespace DeskCat.Models;

public sealed class CoatPreset
{
    public string Name { get; set; } = string.Empty;
    public string Body { get; set; } = "#F4A261";
    public string Belly { get; set; } = "#FFF3E0";
    public string Ears { get; set; } = "#F6B8C6";
    public string Stripes { get; set; } = "#D67733";
    public string Nose { get; set; } = "#FF8FA3";
    public string Eyes { get; set; } = "#E5B84B";

    public static IReadOnlyList<CoatPreset> BuiltInPresets { get; } = new[]
    {
        new CoatPreset
        {
            Name = "Orange Tabby",
            Body = "#F4A261", Belly = "#FFF3E0", Ears = "#F6B8C6",
            Stripes = "#D67733", Nose = "#FF8FA3", Eyes = "#E5B84B"
        },
        new CoatPreset
        {
            Name = "Black",
            Body = "#141417", Belly = "#F7F7F7", Ears = "#141417",
            Stripes = "#141417", Nose = "#141417", Eyes = "#E5B93B"
        },
        new CoatPreset
        {
            Name = "White",
            Body = "#FAFAFA", Belly = "#FFFFFF", Ears = "#FAD2DC",
            Stripes = "#E5E7EB", Nose = "#FF99AC", Eyes = "#38BDF8"
        },
        new CoatPreset
        {
            Name = "Grey",
            Body = "#9CA3AF", Belly = "#E5E7EB", Ears = "#F3C1CD",
            Stripes = "#6B7280", Nose = "#F48FB1", Eyes = "#34D399"
        },
        new CoatPreset
        {
            Name = "Calico",
            Body = "#FFF8F0", Belly = "#FFFFFF", Ears = "#F6B8C6",
            Stripes = "#E76F51", Nose = "#FF8FA3", Eyes = "#E5B84B"
        },
        new CoatPreset
        {
            Name = "Tuxedo",
            Body = "#2B2D42", Belly = "#FFFFFF", Ears = "#D99AA8",
            Stripes = "#1A1B26", Nose = "#F48FB1", Eyes = "#4ADE80"
        },
        new CoatPreset
        {
            Name = "Siamese",
            Body = "#F3E5D0", Belly = "#FFFBF2", Ears = "#5C4033",
            Stripes = "#6F4E37", Nose = "#4A352A", Eyes = "#3B82F6"
        },
        new CoatPreset
        {
            Name = "Cream",
            Body = "#F6DFB8", Belly = "#FFF8EB", Ears = "#F5C6D0",
            Stripes = "#DFC08E", Nose = "#FF9EAB", Eyes = "#D9A036"
        },
        new CoatPreset
        {
            Name = "Brown Tabby",
            Body = "#A47148", Belly = "#EEDCC8", Ears = "#D99AA8",
            Stripes = "#583101", Nose = "#D47A84", Eyes = "#84CC16"
        },
        new CoatPreset
        {
            Name = "Tortoiseshell",
            Body = "#4A3525", Belly = "#D48C46", Ears = "#8C5A3C",
            Stripes = "#E07A2E", Nose = "#C97B84", Eyes = "#FBBF24"
        }
    };
}
