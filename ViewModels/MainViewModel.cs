using System;
using System.Windows.Media;
using DeskCat.Models;

namespace DeskCat.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private SolidColorBrush _bodyBrush = CreateBrush("#F4A261");
    private SolidColorBrush _bellyBrush = CreateBrush("#FFF3E0");
    private SolidColorBrush _earsBrush = CreateBrush("#F6B8C6");
    private SolidColorBrush _stripesBrush = CreateBrush("#D67733");
    private SolidColorBrush _noseBrush = CreateBrush("#FF8FA3");
    private SolidColorBrush _eyesBrush = CreateBrush("#2B2D42");

    private SolidColorBrush _keyboardBrush = CreateBrush("#374151");
    private SolidColorBrush _keycapBrush = CreateBrush("#F3F4F6");
    private SolidColorBrush _keyHighlightBrush = CreateBrush("#FBBF24");
    private SolidColorBrush _mouseBrush = CreateBrush("#E5E7EB");

    private double _scaleFactor = 1.0;
    private double _windowOpacity = 1.0;
    private bool _isLocked;
    private bool _privacyMode;
    private bool _greenScreenMode;
    private bool _startWithWindows;

    public AppSettings Settings { get; }

    public MainViewModel(AppSettings settings)
    {
        Settings = settings;
        ApplyFromSettings();
    }

    public SolidColorBrush BodyBrush { get => _bodyBrush; private set => SetProperty(ref _bodyBrush, value); }
    public SolidColorBrush BellyBrush { get => _bellyBrush; private set => SetProperty(ref _bellyBrush, value); }
    public SolidColorBrush EarsBrush { get => _earsBrush; private set => SetProperty(ref _earsBrush, value); }
    public SolidColorBrush StripesBrush { get => _stripesBrush; private set => SetProperty(ref _stripesBrush, value); }
    public SolidColorBrush NoseBrush { get => _noseBrush; private set => SetProperty(ref _noseBrush, value); }
    public SolidColorBrush EyesBrush { get => _eyesBrush; private set => SetProperty(ref _eyesBrush, value); }

    public SolidColorBrush KeyboardBrush { get => _keyboardBrush; private set => SetProperty(ref _keyboardBrush, value); }
    public SolidColorBrush KeycapBrush { get => _keycapBrush; private set => SetProperty(ref _keycapBrush, value); }
    public SolidColorBrush KeyHighlightBrush { get => _keyHighlightBrush; private set => SetProperty(ref _keyHighlightBrush, value); }
    public SolidColorBrush MouseBrush { get => _mouseBrush; private set => SetProperty(ref _mouseBrush, value); }

    public double ScaleFactor
    {
        get => _scaleFactor;
        set => SetProperty(ref _scaleFactor, value);
    }

    public double WindowOpacity
    {
        get => _windowOpacity;
        set => SetProperty(ref _windowOpacity, Math.Clamp(value, 0.2, 1.0));
    }

    public bool IsLocked
    {
        get => _isLocked;
        set => SetProperty(ref _isLocked, value);
    }

    public bool PrivacyMode
    {
        get => _privacyMode;
        set
        {
            if (SetProperty(ref _privacyMode, value))
            {
                Settings.PrivacyMode = value;
                PrivacyModeChanged?.Invoke(this, value);
            }
        }
    }

    public bool GreenScreenMode
    {
        get => _greenScreenMode;
        set
        {
            if (SetProperty(ref _greenScreenMode, value))
            {
                Settings.GreenScreenMode = value;
                OnPropertyChanged(nameof(CanvasBackgroundBrush));
            }
        }
    }

    public Brush CanvasBackgroundBrush => GreenScreenMode
        ? new SolidColorBrush(Color.FromRgb(0x00, 0xFF, 0x00))
        : Brushes.Transparent;

    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            if (SetProperty(ref _startWithWindows, value))
            {
                Settings.StartWithWindows = value;
            }
        }
    }

    public event EventHandler<bool>? PrivacyModeChanged;

    public void ApplyFromSettings()
    {
        BodyBrush = CreateBrush(Settings.BodyColor, "#F4A261");
        BellyBrush = CreateBrush(Settings.BellyColor, "#FFF3E0");
        EarsBrush = CreateBrush(Settings.EarsColor, "#F6B8C6");
        StripesBrush = CreateBrush(Settings.StripesColor, "#D67733");
        NoseBrush = CreateBrush(Settings.NoseColor, "#FF8FA3");
        EyesBrush = CreateBrush(Settings.EyesColor, "#2B2D42");

        KeyboardBrush = CreateBrush(Settings.KeyboardColor, "#374151");
        KeycapBrush = CreateBrush(Settings.KeycapColor, "#F3F4F6");
        KeyHighlightBrush = CreateBrush(Settings.KeyHighlightColor, "#FBBF24");
        MouseBrush = CreateBrush(Settings.MouseColor, "#E5E7EB");

        ScaleFactor = Settings.GetScaleFactor();
        WindowOpacity = Settings.Opacity;
        PrivacyMode = Settings.PrivacyMode;
        GreenScreenMode = Settings.GreenScreenMode;
        StartWithWindows = Settings.StartWithWindows;
        OnPropertyChanged(nameof(CanvasBackgroundBrush));
    }

    public static SolidColorBrush CreateBrush(string hex, string fallback = "#FFFFFF")
    {
        try
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
        catch
        {
            var color = (Color)ColorConverter.ConvertFromString(fallback);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }
}
