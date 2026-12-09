using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Media;
using DeskCat.Models;

namespace DeskCat.ViewModels;

public sealed class ColorFieldViewModel : ViewModelBase
{
    private readonly Action<string> _onColorChanged;
    private string _hex;
    private byte _r;
    private byte _g;
    private byte _b;
    private SolidColorBrush _previewBrush;
    private bool _isUpdating;

    public ColorFieldViewModel(string label, string initialHex, Action<string> onColorChanged)
    {
        Label = label;
        _onColorChanged = onColorChanged;
        _hex = NormalizeOrFallback(initialHex, "#FFFFFF");
        var color = ParseColor(_hex, Colors.White);
        _r = color.R;
        _g = color.G;
        _b = color.B;
        _previewBrush = CreateFrozenBrush(color);
    }

    public string Label { get; }

    public string Hex
    {
        get => _hex;
        set
        {
            if (SetProperty(ref _hex, value) && !_isUpdating)
            {
                if (TryParseHexColor(value, out var color))
                {
                    _isUpdating = true;
                    R = color.R;
                    G = color.G;
                    B = color.B;
                    PreviewBrush = CreateFrozenBrush(color);
                    _isUpdating = false;
                    _onColorChanged(FormatHex(color));
                }
            }
        }
    }

    public byte R
    {
        get => _r;
        set
        {
            if (SetProperty(ref _r, value) && !_isUpdating)
            {
                SyncFromRgb();
            }
        }
    }

    public byte G
    {
        get => _g;
        set
        {
            if (SetProperty(ref _g, value) && !_isUpdating)
            {
                SyncFromRgb();
            }
        }
    }

    public byte B
    {
        get => _b;
        set
        {
            if (SetProperty(ref _b, value) && !_isUpdating)
            {
                SyncFromRgb();
            }
        }
    }

    public SolidColorBrush PreviewBrush
    {
        get => _previewBrush;
        private set => SetProperty(ref _previewBrush, value);
    }

    public void SetSilently(string hex)
    {
        _isUpdating = true;
        var normalized = NormalizeOrFallback(hex, "#FFFFFF");
        var color = ParseColor(normalized, Colors.White);
        _hex = normalized;
        _r = color.R;
        _g = color.G;
        _b = color.B;
        _previewBrush = CreateFrozenBrush(color);
        OnPropertyChanged(nameof(Hex));
        OnPropertyChanged(nameof(R));
        OnPropertyChanged(nameof(G));
        OnPropertyChanged(nameof(B));
        OnPropertyChanged(nameof(PreviewBrush));
        _isUpdating = false;
    }

    private void SyncFromRgb()
    {
        _isUpdating = true;
        var color = Color.FromRgb(_r, _g, _b);
        var formatted = FormatHex(color);
        _hex = formatted;
        OnPropertyChanged(nameof(Hex));
        PreviewBrush = CreateFrozenBrush(color);
        _isUpdating = false;
        _onColorChanged(formatted);
    }

    private static string FormatHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private static string NormalizeOrFallback(string hex, string fallback) =>
        TryParseHexColor(hex, out var c) ? FormatHex(c) : fallback;

    private static Color ParseColor(string hex, Color fallback) =>
        TryParseHexColor(hex, out var c) ? c : fallback;

    public static bool TryParseHexColor(string? input, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        string trimmed = input.Trim();
        if (!trimmed.StartsWith('#'))
        {
            trimmed = "#" + trimmed;
        }

        if (trimmed.Length != 7 && trimmed.Length != 4 && trimmed.Length != 9)
        {
            return false;
        }

        try
        {
            color = (Color)ColorConverter.ConvertFromString(trimmed);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly MainViewModel _mainViewModel;
    private CoatPreset? _selectedCoatPreset;
    private string _customPresetName = string.Empty;
    private bool _isSyncingPreset;

    public SettingsViewModel(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel ?? throw new ArgumentNullException(nameof(mainViewModel));

        BodyColor = new ColorFieldViewModel("Body", Settings.BodyColor, v => UpdateCatColor(s => s.BodyColor = v));
        BellyColor = new ColorFieldViewModel("Belly", Settings.BellyColor, v => UpdateCatColor(s => s.BellyColor = v));
        EarsColor = new ColorFieldViewModel("Ears", Settings.EarsColor, v => UpdateCatColor(s => s.EarsColor = v));
        StripesColor = new ColorFieldViewModel("Stripes", Settings.StripesColor, v => UpdateCatColor(s => s.StripesColor = v));
        NoseColor = new ColorFieldViewModel("Nose", Settings.NoseColor, v => UpdateCatColor(s => s.NoseColor = v));
        EyesColor = new ColorFieldViewModel("Eyes", Settings.EyesColor, v => UpdateCatColor(s => s.EyesColor = v));

        CatColorFields = new[] { BodyColor, BellyColor, EarsColor, StripesColor, NoseColor, EyesColor };

        SaveCustomPresetCommand = new RelayCommand(SaveCustomPreset, CanSaveCustomPreset);
        DeleteCustomPresetCommand = new RelayCommand(DeleteCustomPreset, () => IsSelectedCoatCustom);

        LoadAvailableCoats();
        SelectCurrentCoat();
    }

    public event Action? HotkeysChanged;
    public event Action<bool>? StartWithWindowsChanged;

    public AppSettings Settings => _mainViewModel.Settings;

    public ObservableCollection<CoatPreset> AvailableCoats { get; } = new();

    public IReadOnlyList<CatSizePreset> SizePresets { get; } = new[]
    {
        CatSizePreset.Big,
        CatSizePreset.Normal,
        CatSizePreset.Small,
        CatSizePreset.Mini
    };

    public IReadOnlyList<ColorFieldViewModel> CatColorFields { get; }

    public ColorFieldViewModel BodyColor { get; }
    public ColorFieldViewModel BellyColor { get; }
    public ColorFieldViewModel EarsColor { get; }
    public ColorFieldViewModel StripesColor { get; }
    public ColorFieldViewModel NoseColor { get; }
    public ColorFieldViewModel EyesColor { get; }

    public CoatPreset? SelectedCoatPreset
    {
        get => _selectedCoatPreset;
        set
        {
            if (SetProperty(ref _selectedCoatPreset, value))
            {
                OnPropertyChanged(nameof(IsSelectedCoatCustom));
                DeleteCustomPresetCommand.RaiseCanExecuteChanged();
                if (value is not null && !_isSyncingPreset)
                {
                    ApplyCoatPreset(value);
                }
            }
        }
    }

    public bool IsSelectedCoatCustom =>
        SelectedCoatPreset is not null && Settings.CustomCoats.Contains(SelectedCoatPreset);

    public string CustomPresetName
    {
        get => _customPresetName;
        set
        {
            if (SetProperty(ref _customPresetName, value))
            {
                SaveCustomPresetCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public RelayCommand SaveCustomPresetCommand { get; }
    public RelayCommand DeleteCustomPresetCommand { get; }

    public string KeyboardColor
    {
        get => Settings.KeyboardColor;
        set
        {
            if (Settings.KeyboardColor != value)
            {
                Settings.KeyboardColor = value;
                OnPropertyChanged();
                if (ColorFieldViewModel.TryParseHexColor(value, out _))
                {
                    OnPropertyChanged(nameof(KeyboardBrush));
                    ApplyAndSave();
                }
            }
        }
    }

    public string KeycapColor
    {
        get => Settings.KeycapColor;
        set
        {
            if (Settings.KeycapColor != value)
            {
                Settings.KeycapColor = value;
                OnPropertyChanged();
                if (ColorFieldViewModel.TryParseHexColor(value, out _))
                {
                    OnPropertyChanged(nameof(KeycapBrush));
                    ApplyAndSave();
                }
            }
        }
    }

    public string KeyHighlightColor
    {
        get => Settings.KeyHighlightColor;
        set
        {
            if (Settings.KeyHighlightColor != value)
            {
                Settings.KeyHighlightColor = value;
                OnPropertyChanged();
                if (ColorFieldViewModel.TryParseHexColor(value, out _))
                {
                    OnPropertyChanged(nameof(KeyHighlightBrush));
                    ApplyAndSave();
                }
            }
        }
    }

    public string MouseColor
    {
        get => Settings.MouseColor;
        set
        {
            if (Settings.MouseColor != value)
            {
                Settings.MouseColor = value;
                OnPropertyChanged();
                if (ColorFieldViewModel.TryParseHexColor(value, out _))
                {
                    OnPropertyChanged(nameof(MouseBrush));
                    ApplyAndSave();
                }
            }
        }
    }

    public SolidColorBrush KeyboardBrush => MainViewModel.CreateBrush(Settings.KeyboardColor, "#374151");
    public SolidColorBrush KeycapBrush => MainViewModel.CreateBrush(Settings.KeycapColor, "#F3F4F6");
    public SolidColorBrush KeyHighlightBrush => MainViewModel.CreateBrush(Settings.KeyHighlightColor, "#FBBF24");
    public SolidColorBrush MouseBrush => MainViewModel.CreateBrush(Settings.MouseColor, "#E5E7EB");

    public CatSizePreset SizePreset
    {
        get => Settings.SizePreset;
        set
        {
            if (Settings.SizePreset != value)
            {
                Settings.SizePreset = value;
                OnPropertyChanged();
                ApplyAndSave();
            }
        }
    }

    public double OpacityPercent
    {
        get => Math.Round(Math.Clamp(Settings.Opacity, 0.2, 1.0) * 100.0);
        set
        {
            double clamped = Math.Clamp(value, 20.0, 100.0) / 100.0;
            if (Math.Abs(Settings.Opacity - clamped) > 0.001)
            {
                Settings.Opacity = clamped;
                OnPropertyChanged();
                ApplyAndSave();
            }
        }
    }

    public bool EyesFollowPointer
    {
        get => Settings.EyesFollowPointer;
        set
        {
            if (Settings.EyesFollowPointer != value)
            {
                Settings.EyesFollowPointer = value;
                OnPropertyChanged();
                ApplyAndSave();
            }
        }
    }

    public int DaydreamSeconds
    {
        get => Settings.DaydreamSeconds;
        set
        {
            int clamped = Math.Clamp(value, 5, 3600);
            if (Settings.DaydreamSeconds != clamped)
            {
                Settings.DaydreamSeconds = clamped;
                OnPropertyChanged();
                ApplyAndSave();
            }
        }
    }

    public int SleepySeconds
    {
        get => Settings.SleepySeconds;
        set
        {
            int clamped = Math.Clamp(value, 10, 7200);
            if (Settings.SleepySeconds != clamped)
            {
                Settings.SleepySeconds = clamped;
                OnPropertyChanged();
                ApplyAndSave();
            }
        }
    }

    public double AnimationSmoothness
    {
        get => Settings.AnimationSmoothness;
        set
        {
            double clamped = Math.Clamp(Math.Round(value, 2), 0.2, 2.0);
            if (Math.Abs(Settings.AnimationSmoothness - clamped) > 0.001)
            {
                Settings.AnimationSmoothness = clamped;
                OnPropertyChanged();
                ApplyAndSave();
            }
        }
    }

    public bool SaveResourcesOnFullscreen
    {
        get => Settings.SaveResourcesOnFullscreen;
        set
        {
            if (Settings.SaveResourcesOnFullscreen != value)
            {
                Settings.SaveResourcesOnFullscreen = value;
                OnPropertyChanged();
                ApplyAndSave();
            }
        }
    }

    public bool StartWithWindows
    {
        get => Settings.StartWithWindows;
        set
        {
            if (Settings.StartWithWindows != value)
            {
                Settings.StartWithWindows = value;
                OnPropertyChanged();
                ApplyAndSave();
                StartWithWindowsChanged?.Invoke(value);
            }
        }
    }

    public bool PrivacyMode
    {
        get => Settings.PrivacyMode;
        set
        {
            if (Settings.PrivacyMode != value)
            {
                Settings.PrivacyMode = value;
                OnPropertyChanged();
                ApplyAndSave();
            }
        }
    }

    public string LockHotkey
    {
        get => Settings.LockHotkey;
        set
        {
            string normalized = value?.Trim() ?? string.Empty;
            if (Settings.LockHotkey != normalized)
            {
                Settings.LockHotkey = normalized;
                OnPropertyChanged();
                ApplyAndSave();
                HotkeysChanged?.Invoke();
            }
        }
    }

    public string PrivacyHotkey
    {
        get => Settings.PrivacyHotkey;
        set
        {
            string normalized = value?.Trim() ?? string.Empty;
            if (Settings.PrivacyHotkey != normalized)
            {
                Settings.PrivacyHotkey = normalized;
                OnPropertyChanged();
                ApplyAndSave();
                HotkeysChanged?.Invoke();
            }
        }
    }

    public bool GreenScreenMode
    {
        get => Settings.GreenScreenMode;
        set
        {
            if (Settings.GreenScreenMode != value)
            {
                Settings.GreenScreenMode = value;
                OnPropertyChanged();
                ApplyAndSave();
            }
        }
    }

    private void UpdateCatColor(Action<AppSettings> setter)
    {
        setter(Settings);
        ApplyAndSave();
    }

    private void ApplyCoatPreset(CoatPreset preset)
    {
        Settings.SelectedCoat = preset.Name;
        Settings.BodyColor = preset.Body;
        Settings.BellyColor = preset.Belly;
        Settings.EarsColor = preset.Ears;
        Settings.StripesColor = preset.Stripes;
        Settings.NoseColor = preset.Nose;
        Settings.EyesColor = preset.Eyes;

        BodyColor.SetSilently(preset.Body);
        BellyColor.SetSilently(preset.Belly);
        EarsColor.SetSilently(preset.Ears);
        StripesColor.SetSilently(preset.Stripes);
        NoseColor.SetSilently(preset.Nose);
        EyesColor.SetSilently(preset.Eyes);

        ApplyAndSave();
    }

    private bool CanSaveCustomPreset()
    {
        string name = CustomPresetName.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }

        return !CoatPreset.BuiltInPresets.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    private void SaveCustomPreset()
    {
        string name = CustomPresetName.Trim();
        if (!CanSaveCustomPreset())
        {
            return;
        }

        var existing = Settings.CustomCoats.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            existing.Body = Settings.BodyColor;
            existing.Belly = Settings.BellyColor;
            existing.Ears = Settings.EarsColor;
            existing.Stripes = Settings.StripesColor;
            existing.Nose = Settings.NoseColor;
            existing.Eyes = Settings.EyesColor;
        }
        else
        {
            existing = new CoatPreset
            {
                Name = name,
                Body = Settings.BodyColor,
                Belly = Settings.BellyColor,
                Ears = Settings.EarsColor,
                Stripes = Settings.StripesColor,
                Nose = Settings.NoseColor,
                Eyes = Settings.EyesColor
            };
            Settings.CustomCoats.Add(existing);
        }

        Settings.SelectedCoat = existing.Name;
        CustomPresetName = string.Empty;

        LoadAvailableCoats();
        _isSyncingPreset = true;
        SelectedCoatPreset = existing;
        _isSyncingPreset = false;

        ApplyAndSave();
    }

    private void DeleteCustomPreset()
    {
        if (SelectedCoatPreset is null || !Settings.CustomCoats.Contains(SelectedCoatPreset))
        {
            return;
        }

        Settings.CustomCoats.Remove(SelectedCoatPreset);
        LoadAvailableCoats();

        var fallback = AvailableCoats.FirstOrDefault();
        if (fallback is not null)
        {
            SelectedCoatPreset = fallback;
        }
        else
        {
            ApplyAndSave();
        }
    }

    private void LoadAvailableCoats()
    {
        AvailableCoats.Clear();
        foreach (var preset in CoatPreset.BuiltInPresets)
        {
            AvailableCoats.Add(preset);
        }

        foreach (var custom in Settings.CustomCoats)
        {
            AvailableCoats.Add(custom);
        }
    }

    private void SelectCurrentCoat()
    {
        _isSyncingPreset = true;
        SelectedCoatPreset = AvailableCoats.FirstOrDefault(p =>
            p.Name.Equals(Settings.SelectedCoat, StringComparison.OrdinalIgnoreCase))
            ?? AvailableCoats.FirstOrDefault();
        _isSyncingPreset = false;
    }

    private void ApplyAndSave()
    {
        _mainViewModel.ApplyFromSettings();
        SettingsStore.Save(Settings);
    }
}
