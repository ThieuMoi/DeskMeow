using System;
using System.ComponentModel;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using DeskCat.Input;
using DeskCat.Models;
using DeskCat.ViewModels;
using DeskCat.Views;

namespace DeskCat;

public partial class App : Application
{
    private const string MutexName = @"Local\DeskCat_SingleInstance";

    private Mutex? _singleInstanceMutex;
    private MainWindow? _mainWindow;
    private MainViewModel? _mainViewModel;
    private InputHook? _inputHook;
    private TrayIconService? _trayIcon;
    private SettingsWindow? _settingsWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (Array.Exists(e.Args, a => string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase)))
        {
            bool ok = RunSelfTest();
            Shutdown(ok ? 0 : 1);
            return;
        }

        _singleInstanceMutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
            Shutdown(0);
            return;
        }

        var settings = SettingsStore.Load();
        _mainViewModel = new MainViewModel(settings);
        _mainViewModel.PropertyChanged += OnMainViewModelPropertyChanged;

        _mainWindow = new MainWindow(_mainViewModel);
        _mainWindow.SettingsRequested += OpenSettings;
        _mainWindow.StartWithWindowsToggled += enabled => SetStartWithWindows(enabled);
        _mainWindow.QuitRequested += () => Shutdown();

        _trayIcon = new TrayIconService();
        _trayIcon.SettingsRequested += OpenSettings;
        _trayIcon.LockToggled += () => _mainViewModel.IsLocked = !_mainViewModel.IsLocked;
        _trayIcon.PrivacyModeToggled += () =>
        {
            _mainViewModel.PrivacyMode = !_mainViewModel.PrivacyMode;
            SettingsStore.Save(_mainViewModel.Settings);
        };
        _trayIcon.StartWithWindowsToggled += () => SetStartWithWindows(!_mainViewModel.StartWithWindows);
        _trayIcon.QuitRequested += () => Shutdown();
        SyncTrayState();

        _inputHook = new InputHook(Dispatcher)
        {
            PrivacyMode = _mainViewModel.PrivacyMode
        };

        _mainViewModel.PrivacyModeChanged += (_, isPrivacy) =>
        {
            if (_inputHook is not null)
            {
                _inputHook.PrivacyMode = isPrivacy;
            }
        };

        _inputHook.KeyStateChanged += (vk, isDown) =>
            _mainWindow.CatViewControl.OnKeyActivity(vk, isDown);

        _inputHook.PrivacyKeyActivity += (side, isDown) =>
            _mainWindow.CatViewControl.OnPrivacyKeyActivity(side, isDown);

        _inputHook.MouseButtonChanged += (btn, isDown) =>
            _mainWindow.CatViewControl.OnMouseButtonActivity(btn, isDown);

        _inputHook.MouseWheelScrolled += dir =>
            _mainWindow.CatViewControl.OnMouseWheelActivity(dir);

        _inputHook.MouseMoved += (x, y) =>
            _mainWindow.CatViewControl.OnMouseMoveActivity(x, y);

        _inputHook.Start();
        _mainWindow.Show();
    }

    private void OnMainViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.IsLocked)
            or nameof(MainViewModel.PrivacyMode)
            or nameof(MainViewModel.StartWithWindows))
        {
            SyncTrayState();
        }
    }

    private void SyncTrayState()
    {
        if (_trayIcon is null || _mainViewModel is null) return;
        _trayIcon.SyncState(_mainViewModel.IsLocked, _mainViewModel.PrivacyMode, _mainViewModel.StartWithWindows);
    }

    private void SetStartWithWindows(bool enabled)
    {
        if (_mainViewModel is null) return;
        _mainViewModel.StartWithWindows = enabled;
        StartupManager.SetEnabled(enabled);
        SettingsStore.Save(_mainViewModel.Settings);
        SyncTrayState();
    }

    private void OpenSettings()
    {
        if (_mainViewModel is null) return;

        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }

        var settingsVm = new SettingsViewModel(_mainViewModel);
        settingsVm.HotkeysChanged += () => _mainWindow?.RefreshHotkeys();
        settingsVm.StartWithWindowsChanged += enabled =>
        {
            StartupManager.SetEnabled(enabled);
            SyncTrayState();
        };

        _settingsWindow = new SettingsWindow(settingsVm);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    private bool RunSelfTest()
    {
        try
        {
            // 1. KeyboardLayout
            if (KeyboardLayout.Keys.Count != 61)
                throw new InvalidOperationException($"Expected 61 ANSI keys, got {KeyboardLayout.Keys.Count}");
            if (KeyboardLayout.GetPawForVk(0x41) != PawSide.Left)
                throw new InvalidOperationException("Expected 'A' to map to Left paw");
            if (KeyboardLayout.GetPawForVk(0x4C) != PawSide.Right)
                throw new InvalidOperationException("Expected 'L' to map to Right paw");
            if (KeyboardLayout.GetPawForVk(0x20) != PawSide.Either)
                throw new InvalidOperationException("Expected Space to map to Either paw");

            // 2. IdleStateMachine
            var t0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var sm = new IdleStateMachine(t0) { DaydreamSeconds = 10, SleepySeconds = 30 };
            if (sm.Update(t0.AddSeconds(5)) != CatIdleState.Active)
                throw new InvalidOperationException("Expected Active before DaydreamSeconds");
            if (sm.Update(t0.AddSeconds(11)) != CatIdleState.Daydream)
                throw new InvalidOperationException("Expected Daydream after DaydreamSeconds");
            if (sm.Update(t0.AddSeconds(31)) != CatIdleState.Sleepy)
                throw new InvalidOperationException("Expected Sleepy after SleepySeconds");
            sm.OnInput(t0.AddSeconds(32));
            if (sm.State != CatIdleState.WakingUp)
                throw new InvalidOperationException("Expected WakingUp on input from Sleepy");
            if (sm.Update(t0.AddSeconds(32.1)) != CatIdleState.WakingUp)
                throw new InvalidOperationException("Expected WakingUp during wake duration");
            if (sm.Update(t0.AddSeconds(32.0 + IdleStateMachine.WakeDurationSeconds + 0.05)) != CatIdleState.Active)
                throw new InvalidOperationException("Expected Active after wake duration");

            // 3. CoatPreset
            if (CoatPreset.BuiltInPresets.Count != 10)
                throw new InvalidOperationException($"Expected 10 built-in presets, got {CoatPreset.BuiltInPresets.Count}");
            var hexRegex = new Regex("^#[0-9A-Fa-f]{6}$");
            foreach (var preset in CoatPreset.BuiltInPresets)
            {
                foreach (string hex in new[] { preset.Body, preset.Belly, preset.Ears, preset.Stripes, preset.Nose, preset.Eyes })
                {
                    if (!hexRegex.IsMatch(hex))
                        throw new InvalidOperationException($"Invalid hex '{hex}' in preset '{preset.Name}'");
                }
            }

            // 4. SettingsStore JSON round-trip
            string tempFile = Path.Combine(Path.GetTempPath(), $"deskcat_selftest_{Guid.NewGuid():N}.json");
            try
            {
                var original = new AppSettings
                {
                    SelectedCoat = "Tuxedo",
                    PrivacyMode = true,
                    Opacity = 0.75,
                    DaydreamSeconds = 45,
                    SizePreset = CatSizePreset.Big
                };
                SettingsStore.Save(original, tempFile);
                var loaded = SettingsStore.Load(tempFile);
                if (loaded.SelectedCoat != "Tuxedo" || !loaded.PrivacyMode ||
                    Math.Abs(loaded.Opacity - 0.75) > 0.001 || loaded.DaydreamSeconds != 45 ||
                    loaded.SizePreset != CatSizePreset.Big)
                {
                    throw new InvalidOperationException("SettingsStore round-trip mismatch");
                }
            }
            finally
            {
                if (File.Exists(tempFile))
                {
                    File.Delete(tempFile);
                }
            }

            // 5. MonitorHelper.ClampRectToBounds
            var monitors = new[] { (0.0, 0.0, 1920.0, 1080.0) };
            var (cl, ct) = MonitorHelper.ClampRectToBounds(-100, -50, 360, 260, monitors);
            if (cl != 0.0 || ct != 0.0)
                throw new InvalidOperationException($"ClampRectToBounds top-left failed: ({cl}, {ct})");
            var (cr, cb) = MonitorHelper.ClampRectToBounds(5000, 5000, 360, 260, monitors);
            if (cr != 1560.0 || cb != 820.0)
                throw new InvalidOperationException($"ClampRectToBounds bottom-right failed: ({cr}, {cb})");

            // 6. HotkeyManager.TryParse
            if (!HotkeyManager.TryParse("Ctrl+Alt+L", out uint m1, out uint k1) ||
                m1 != (NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT) || k1 != 'L')
                throw new InvalidOperationException("TryParse failed for Ctrl+Alt+L");
            if (!HotkeyManager.TryParse("Ctrl+Alt+P", out uint m2, out uint k2) ||
                m2 != (NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT) || k2 != 'P')
                throw new InvalidOperationException("TryParse failed for Ctrl+Alt+P");
            if (HotkeyManager.TryParse("", out _, out _))
                throw new InvalidOperationException("TryParse should reject empty string");

            // 7. InputHook PrivacyMode
            using (var hook = new InputHook(Dispatcher) { PrivacyMode = true })
            {
                bool keyStateFired = false;
                PawSide? pawFired = null;
                bool? downFired = null;

                hook.KeyStateChanged += (_, _) => keyStateFired = true;
                hook.PrivacyKeyActivity += (side, down) =>
                {
                    pawFired = side;
                    downFired = down;
                };

                hook.DispatchKeyEvent(0x41, true);
                Dispatcher.Invoke(() => { }, DispatcherPriority.Background);

                if (keyStateFired)
                    throw new InvalidOperationException("KeyStateChanged must not fire in PrivacyMode");
                if (pawFired != PawSide.Left || downFired != true)
                    throw new InvalidOperationException("PrivacyKeyActivity did not fire expected paw/state");
            }

            Console.WriteLine("SELF-TEST PASSED");
            Console.Out.Flush();
            return true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"SELF-TEST FAILED: {ex.Message}");
            Console.Error.Flush();
            return false;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _settingsWindow?.Close();
        _trayIcon?.Dispose();
        _inputHook?.Dispose();
        _mainWindow?.SavePosition();

        if (_singleInstanceMutex is not null)
        {
            try
            {
                _singleInstanceMutex.ReleaseMutex();
            }
            catch
            {
                // Ignore if not owned
            }
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
        }

        base.OnExit(e);
    }
}
