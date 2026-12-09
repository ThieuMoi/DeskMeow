using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using DeskCat.Input;
using DeskCat.Models;
using DeskCat.ViewModels;

namespace DeskCat.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private IntPtr _hwnd;
    private HotkeyManager? _hotkeyManager;

    public event Action? SettingsRequested;
    public event Action<bool>? StartWithWindowsToggled;
    public event Action? QuitRequested;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        CatViewControl.DragRequested += (_, _) =>
        {
            if (!_viewModel.IsLocked)
            {
                try
                {
                    DragMove();
                }
                catch
                {
                    // Ignore if mouse button was already released
                }
            }
        };

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        LocationChanged += OnLocationChanged;
        Closed += OnClosed;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsLocked))
        {
            ApplyLockExStyle();
        }
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        CatViewControl.HostHwnd = _hwnd;
        ApplyLockExStyle();

        _hotkeyManager = new HotkeyManager(_hwnd);
        _hotkeyManager.LockPressed += () => _viewModel.IsLocked = !_viewModel.IsLocked;
        _hotkeyManager.PrivacyPressed += () =>
        {
            _viewModel.PrivacyMode = !_viewModel.PrivacyMode;
            SettingsStore.Save(_viewModel.Settings);
        };
        RefreshHotkeys();
    }

    public void RefreshHotkeys()
    {
        _hotkeyManager?.Register(
            _viewModel.Settings.LockHotkey,
            _viewModel.Settings.PrivacyHotkey);
    }

    private void ApplyLockExStyle()
    {
        if (_hwnd == IntPtr.Zero) return;

        int exStyle = NativeMethods.GetWindowLong(_hwnd, NativeMethods.GWL_EXSTYLE);
        exStyle |= NativeMethods.WS_EX_TOOLWINDOW;

        if (_viewModel.IsLocked)
        {
            exStyle |= NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_LAYERED;
        }
        else
        {
            exStyle &= ~NativeMethods.WS_EX_TRANSPARENT;
        }

        NativeMethods.SetWindowLong(_hwnd, NativeMethods.GWL_EXSTYLE, exStyle);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        double w = ActualWidth > 0 ? ActualWidth : 360 * _viewModel.ScaleFactor;
        double h = ActualHeight > 0 ? ActualHeight : 260 * _viewModel.ScaleFactor;
        var (clampedLeft, clampedTop) = MonitorHelper.ClampToVisibleMonitors(
            this,
            _viewModel.Settings.Left,
            _viewModel.Settings.Top,
            w,
            h);

        Left = clampedLeft;
        Top = clampedTop;
        _viewModel.Settings.Left = clampedLeft;
        _viewModel.Settings.Top = clampedTop;
    }

    private void OnLocationChanged(object? sender, EventArgs e)
    {
        if (IsLoaded)
        {
            _viewModel.Settings.Left = Left;
            _viewModel.Settings.Top = Top;
        }
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();

    private void OnStartWithWindowsClick(object sender, RoutedEventArgs e) =>
        StartWithWindowsToggled?.Invoke(_viewModel.StartWithWindows);

    private void OnQuitClick(object sender, RoutedEventArgs e) => QuitRequested?.Invoke();

    private void OnClosed(object? sender, EventArgs e)
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _hotkeyManager?.Dispose();
        _hotkeyManager = null;
    }

    public void SavePosition()
    {
        _viewModel.Settings.Left = Left;
        _viewModel.Settings.Top = Top;
        SettingsStore.Save(_viewModel.Settings);
    }
}
