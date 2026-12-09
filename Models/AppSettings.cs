using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DeskCat.Models;

public enum CatSizePreset
{
    Mini,
    Small,
    Normal,
    Big
}

public sealed class AppSettings
{
    public double Left { get; set; } = double.NaN;
    public double Top { get; set; } = double.NaN;
    public CatSizePreset SizePreset { get; set; } = CatSizePreset.Normal;
    public double Opacity { get; set; } = 1.0;

    public string SelectedCoat { get; set; } = "Black";
    public string BodyColor { get; set; } = "#141417";
    public string BellyColor { get; set; } = "#F7F7F7";
    public string EarsColor { get; set; } = "#141417";
    public string StripesColor { get; set; } = "#141417";
    public string NoseColor { get; set; } = "#141417";
    public string EyesColor { get; set; } = "#E5B93B";
    public List<CoatPreset> CustomCoats { get; set; } = new();

    public string KeyboardColor { get; set; } = "#232529";
    public string KeycapColor { get; set; } = "#F3F4F6";
    public string KeyHighlightColor { get; set; } = "#FBBF24";
    public string MouseColor { get; set; } = "#E5E7EB";

    public bool EyesFollowPointer { get; set; } = true;
    public int DaydreamSeconds { get; set; } = 30;
    public int SleepySeconds { get; set; } = 120;
    public double AnimationSmoothness { get; set; } = 1.0;
    public bool SaveResourcesOnFullscreen { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;

    public bool PrivacyMode { get; set; } = false;
    public string LockHotkey { get; set; } = "Ctrl+Alt+L";
    public string PrivacyHotkey { get; set; } = "Ctrl+Alt+P";

    public bool GreenScreenMode { get; set; } = false;

    public double GetScaleFactor() => SizePreset switch
    {
        CatSizePreset.Mini => 0.65,
        CatSizePreset.Small => 0.82,
        CatSizePreset.Normal => 1.0,
        CatSizePreset.Big => 1.25,
        _ => 1.0
    };
}

public static class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    public static string DefaultFilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskCat", "settings.json");

    public static AppSettings Load(string? path = null)
    {
        string filePath = path ?? DefaultFilePath;
        try
        {
            if (!File.Exists(filePath))
            {
                return new AppSettings();
            }

            string json = File.ReadAllText(filePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            return settings ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public static void Save(AppSettings settings, string? path = null)
    {
        string filePath = path ?? DefaultFilePath;
        try
        {
            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(filePath, json);
        }
        catch
        {
            // Ignore write failures (e.g. read-only permissions) so app stays responsive
        }
    }
}
