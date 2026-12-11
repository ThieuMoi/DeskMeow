using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using DeskCat.Input;
using DeskCat.ViewModels;

namespace DeskCat.Views;

public partial class CatView : UserControl
{
    public event EventHandler? DragRequested;
    public IntPtr HostHwnd { get; set; }

    private const double KeyboardCanvasLeft = 96.0;
    private const double KeyboardCanvasTop = 205.0;
    private const double MouseRestCenterX = 62.0;
    private const double MouseRestCenterY = 225.0;
    private const double RightPawKeyboardX = 148.0;
    private const double RightPawKeyboardY = 207.0;
    private const double RightPawCurledX = 124.0;
    private const double RightPawCurledY = 184.0;
    private const double LeftPawRestCenterX = 172.0;
    private const double LeftPawRestCenterY = 184.0;

    private static readonly SolidColorBrush AccentKeyBrush = FreezeBrush(Color.FromRgb(0xE5, 0xA9, 0x52));
    private static readonly SolidColorBrush ModifierKeyBrush = FreezeBrush(Color.FromRgb(0xD8, 0xD4, 0xCC));
    private static readonly SolidColorBrush KeyBorderBrush = FreezeBrush(Color.FromArgb(75, 0, 0, 0));
    private static readonly SolidColorBrush KeyLabelBrush = FreezeBrush(Color.FromRgb(45, 52, 64));
    private static readonly SolidColorBrush MiddleMouseRestBrush = FreezeBrush(Color.FromRgb(107, 114, 128));
    private static readonly SolidColorBrush LightEyelidBrush = FreezeBrush(Color.FromRgb(0xD1, 0xD5, 0xDB));
    private static readonly SolidColorBrush DarkEyelidBrush = FreezeBrush(Color.FromRgb(0x2D, 0x25, 0x22));
    private static readonly SolidColorBrush SolidHindFootStroke = FreezeBrush(Color.FromArgb(0x73, 0x4B, 0x50, 0x59));
    private static readonly SolidColorBrush PatternedPawStroke = FreezeBrush(Color.FromArgb(0x8C, 0x9C, 0xA3, 0xAF));

    private readonly Dictionary<int, KeyVisual> _keyVisuals = new();
    private readonly HashSet<int> _pressedVisualKeys = new();
    private readonly PawAnimState _leftPaw = new();
    private readonly PawAnimState _rightPaw = new();
    private readonly DispatcherTimer _eyePollTimer;
    private readonly IdleStateMachine _idleState = new();

    private readonly TranslateTransform _z1Translate = new();
    private readonly TranslateTransform _z2Translate = new();
    private readonly TranslateTransform _z3Translate = new();
    private readonly TranslateTransform _heart1Translate = new();
    private readonly TranslateTransform _heart2Translate = new();

    private readonly Spring1D _chestX = new(140.0, 14.0);
    private readonly Spring1D _chestY = new(180.0, 15.0);
    private readonly Spring1D _bodyTilt = new(150.0, 14.0);
    private readonly Spring1D _leftEarSpring = new(160.0, 10.0);
    private readonly Spring1D _rightEarSpring = new(160.0, 10.0);

    private MainViewModel? _viewModel;
    private bool _isRenderingHooked;
    private long _lastRenderTimestamp;
    private bool _spaceUseLeft = true;

    // Mouse mirroring & right-paw linger state
    private long _lastMouseActivityTick;
    private long _lastMouseMoveTick;
    private long _lastRightPawKeyTick;
    private int _lastCursorX;
    private int _lastCursorY;
    private bool _hasLastCursor;
    private double _targetMouseOffsetX;
    private double _targetMouseOffsetY;
    private double _currentMouseOffsetX;
    private double _currentMouseOffsetY;
    private double _wheelFlickOffset;
    private double _rightPawMouseBlend = 1.0;

    // Eye tracking & 2.5D head/neck gaze state
    private long _lastKeyLookTick;
    private double _targetPupilX;
    private double _targetPupilY;
    private double _currentPupilX;
    private double _currentPupilY;
    private double _targetPupilScale = 1.0;
    private double _currentPupilScale = 1.0;
    private double _targetGazeX;
    private double _targetGazeY;
    private double _currentGazeX;
    private double _currentGazeY;

    // Idle, patting & procedural animation state
    private CatIdleState _lastIdleState = CatIdleState.Active;
    private double _idleAnimTime;
    private double _wakeElapsed;
    private double _blinkTimer;
    private bool _isBlinking;
    private bool _isPatting;
    private double _patElapsed;
    private double _typingEnergy;
    private double _tailPhase;
    private double _currentHeadY;
    private double _currentHeadAngle;
    private double _currentCheekOpacity;

    public CatView()
    {
        InitializeComponent();
        BuildKeyboardVisuals();
        InitializeIdleVisuals();
        UpdateProceduralRig(CatIdleState.Active);
        DataContextChanged += OnDataContextChanged;

        _eyePollTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };
        _eyePollTimer.Tick += (_, _) => OnPollTick();
        Loaded += (_, _) => _eyePollTimer.Start();
        Unloaded += (_, _) =>
        {
            _eyePollTimer.Stop();
            StopRenderingLoop();
        };
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PrivacyModeChanged -= OnPrivacyModeChanged;
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as MainViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PrivacyModeChanged += OnPrivacyModeChanged;
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            ApplyPrivacyModeVisuals(_viewModel.PrivacyMode);
            ApplyCoatStyle();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.BodyBrush) or nameof(MainViewModel.StripesBrush) or "")
        {
            ApplyCoatStyle();
        }
    }

    private void OnPrivacyModeChanged(object? sender, bool isPrivacy)
    {
        ApplyPrivacyModeVisuals(isPrivacy);
    }

    private void ApplyCoatStyle()
    {
        bool isSolidCoat = _viewModel is not null &&
                           string.Equals(_viewModel.Settings.BodyColor, _viewModel.Settings.StripesColor, StringComparison.OrdinalIgnoreCase);
        var vis = isSolidCoat ? Visibility.Collapsed : Visibility.Visible;
        BellyPath.Visibility = vis;
        HeadStripesPath.Visibility = vis;
        NosePath.Visibility = vis;
        MouthPath.Visibility = vis;

        string pawFillProp = isSolidCoat ? nameof(MainViewModel.BodyBrush) : nameof(MainViewModel.BellyBrush);
        var pawFillBinding = new Binding(pawFillProp);
        RightHindPaw.SetBinding(Shape.FillProperty, pawFillBinding);
        LeftHindPaw.SetBinding(Shape.FillProperty, pawFillBinding);
        RightPawEllipse.SetBinding(Shape.FillProperty, pawFillBinding);
        LeftPawEllipse.SetBinding(Shape.FillProperty, pawFillBinding);

        Brush hindStroke = isSolidCoat ? SolidHindFootStroke : PatternedPawStroke;
        RightHindPaw.Stroke = hindStroke;
        LeftHindPaw.Stroke = hindStroke;

        Brush? frontStroke = isSolidCoat ? null : PatternedPawStroke;
        RightPawEllipse.Stroke = frontStroke;
        LeftPawEllipse.Stroke = frontStroke;
        RightPawEllipse.StrokeThickness = isSolidCoat ? 0.0 : 1.0;
        LeftPawEllipse.StrokeThickness = isSolidCoat ? 0.0 : 1.0;

        if (_viewModel is not null)
        {
            Color c = _viewModel.BodyBrush.Color;
            double luminance = (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;
            Brush lidBrush = luminance < 0.45 ? LightEyelidBrush : DarkEyelidBrush;
            LeftHappyLid.Stroke = lidBrush;
            RightHappyLid.Stroke = lidBrush;
            LeftSleepLid.Stroke = lidBrush;
            RightSleepLid.Stroke = lidBrush;
        }
    }

    private void BuildKeyboardVisuals()
    {
        KeyboardKeysCanvas.Children.Clear();
        _keyVisuals.Clear();

        foreach (var key in KeyboardLayout.Keys)
        {
            var pressTranslate = new TranslateTransform();
            var border = new Border
            {
                Width = Math.Max(4, key.Width),
                Height = key.Height,
                CornerRadius = new CornerRadius(1.4),
                BorderBrush = KeyBorderBrush,
                BorderThickness = new Thickness(0.5),
                RenderTransform = pressTranslate
            };

            TextBlock? labelBlock = null;
            if (!string.IsNullOrEmpty(key.Label))
            {
                labelBlock = new TextBlock
                {
                    Text = key.Label,
                    FontSize = key.Label.Length > 1 ? 3.4 : 4.2,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = KeyLabelBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                border.Child = labelBlock;
            }

            Canvas.SetLeft(border, key.X);
            Canvas.SetTop(border, key.Y);
            KeyboardKeysCanvas.Children.Add(border);

            var visual = new KeyVisual(border, labelBlock, key, pressTranslate);
            ApplyRestKeycapBrush(visual);
            _keyVisuals[key.VkCode] = visual;
        }
    }

    private static void ApplyRestKeycapBrush(KeyVisual visual)
    {
        if (visual.Info.IsAccent)
        {
            visual.Cap.Background = AccentKeyBrush;
        }
        else if (visual.Info.IsModifier)
        {
            visual.Cap.Background = ModifierKeyBrush;
        }
        else
        {
            visual.Cap.SetBinding(Border.BackgroundProperty, new Binding(nameof(MainViewModel.KeycapBrush)));
        }
    }

    public void ApplyPrivacyModeVisuals(bool privacyMode)
    {
        if (privacyMode)
        {
            ClearAllKeyHighlights();
        }

        foreach (var (_, visual) in _keyVisuals)
        {
            if (visual.Label is not null)
            {
                visual.Label.Visibility = privacyMode ? Visibility.Collapsed : Visibility.Visible;
            }
        }
    }

    private bool IsMouseRecentlyActive() =>
        _lastMouseActivityTick != 0 && Environment.TickCount64 - _lastMouseActivityTick < 800;

    private bool IsMouseActiveWithin(long ms) =>
        _lastMouseActivityTick != 0 && Environment.TickCount64 - _lastMouseActivityTick < ms;

    private bool IsRightPawOnKeyboard() =>
        !IsMouseRecentlyActive() &&
        _lastRightPawKeyTick != 0 &&
        Environment.TickCount64 - _lastRightPawKeyTick < 900;

    public void OnKeyActivity(int vkCode, bool isDown)
    {
        if (_viewModel?.PrivacyMode == true)
        {
            return;
        }

        NotifyInput();

        if (KeyboardLayout.TryGetKey(vkCode, out var info) && info is not null)
        {
            if (_keyVisuals.TryGetValue(info.VkCode, out var visual))
            {
                if (isDown)
                {
                    _pressedVisualKeys.Add(info.VkCode);
                    visual.Cap.SetBinding(Border.BackgroundProperty, new Binding(nameof(MainViewModel.KeyHighlightBrush)));
                    visual.PressTranslate.Y = 1.5;
                }
                else
                {
                    _pressedVisualKeys.Remove(info.VkCode);
                    ApplyRestKeycapBrush(visual);
                    visual.PressTranslate.Y = 0.0;
                }
            }

            if (isDown)
            {
                double targetCanvasX = KeyboardCanvasLeft + info.X + info.Width / 2.0;
                double targetCanvasY = KeyboardCanvasTop + info.Y + info.Height / 2.0;
                TriggerPawStrike(info.Paw, targetCanvasX, targetCanvasY);
                LookAtCanvasPoint(targetCanvasX, targetCanvasY);
            }
        }
        else if (isDown)
        {
            PawSide side = KeyboardLayout.GetPawForVk(vkCode);
            double fallbackX = side == PawSide.Right ? 148.0 : 244.0;
            double fallbackY = KeyboardCanvasTop + 22.0;
            TriggerPawStrike(side, fallbackX, fallbackY);
            LookAtCanvasPoint(fallbackX, fallbackY);
        }
    }

    public void OnPrivacyKeyActivity(PawSide side, bool isDown)
    {
        NotifyInput();
        if (!isDown) return;

        PawSide resolved = ResolvePawSide(side);
        double targetX = resolved == PawSide.Right ? 150.0 : 240.0;
        TriggerPawStrike(resolved, targetX, 236.0);
    }

    public void OnMouseButtonActivity(CatMouseButton button, bool isDown)
    {
        NotifyInput();
        _lastMouseActivityTick = Environment.TickCount64;
        string propName = isDown ? nameof(MainViewModel.KeyHighlightBrush) : nameof(MainViewModel.MouseBrush);

        switch (button)
        {
            case CatMouseButton.Left:
                MouseLeftBtn.SetBinding(Shape.FillProperty, new Binding(propName));
                break;
            case CatMouseButton.Right:
                MouseRightBtn.SetBinding(Shape.FillProperty, new Binding(propName));
                break;
            case CatMouseButton.Middle:
                MouseWheelBtn.Background = isDown && _viewModel is not null
                    ? _viewModel.KeyHighlightBrush
                    : MiddleMouseRestBrush;
                break;
        }

        EnsureRenderingLoop();
    }

    public void OnMouseWheelActivity(int direction)
    {
        NotifyInput();
        _lastMouseActivityTick = Environment.TickCount64;
        _wheelFlickOffset = direction > 0 ? -3.0 : 3.0;
        EnsureRenderingLoop();
    }

    public void OnMouseMoveActivity(int screenX, int screenY)
    {
        NotifyInput();
        long tick = Environment.TickCount64;
        _lastMouseActivityTick = tick;
        _lastMouseMoveTick = tick;
        _lastKeyLookTick = 0;

        if (_hasLastCursor)
        {
            double dx = (screenX - _lastCursorX) * 0.10;
            double dy = (screenY - _lastCursorY) * 0.08;
            _targetMouseOffsetX = Math.Clamp(_targetMouseOffsetX + dx, -14.0, 6.0);
            _targetMouseOffsetY = Math.Clamp(_targetMouseOffsetY + dy, -9.0, 9.0);
        }

        _lastCursorX = screenX;
        _lastCursorY = screenY;
        _hasLastCursor = true;

        UpdateEyeTargetFromCursor(screenX, screenY);
        EnsureRenderingLoop();
    }

    private bool IsKeyLookActive() =>
        _lastKeyLookTick != 0 && Environment.TickCount64 - _lastKeyLookTick < 750;

    private void LookAtCanvasPoint(double canvasX, double canvasY)
    {
        double eyeX = 134.0 + HeadTranslate.X;
        double eyeY = 72.0 + HeadTranslate.Y;
        double dx = canvasX - eyeX;
        double dy = canvasY - eyeY;
        double dist = Math.Max(1.0, Math.Sqrt(dx * dx + dy * dy));

        _targetGazeX = Math.Clamp(dx / 95.0, -1.0, 1.0);
        _targetGazeY = Math.Clamp(dy / 95.0, -1.0, 1.0);
        _targetPupilX = Math.Clamp((dx / dist) * 3.5, -3.5, 3.5);
        _targetPupilY = Math.Clamp((dy / dist) * 3.0, -3.0, 3.0);
        _targetPupilScale = 1.12;
        _lastKeyLookTick = Environment.TickCount64;
        EnsureRenderingLoop();
    }

    private void UpdateEyeTargetFromCursor()
    {
        if (_idleState.State is CatIdleState.Daydream or CatIdleState.Sleepy || IsKeyLookActive())
        {
            return;
        }

        if (_viewModel?.Settings.EyesFollowPointer != true)
        {
            if (Math.Abs(_targetPupilX) > 0.01 || Math.Abs(_targetPupilY) > 0.01 ||
                Math.Abs(_targetPupilScale - 1.0) > 0.01 ||
                Math.Abs(_targetGazeX) > 0.01 || Math.Abs(_targetGazeY) > 0.01)
            {
                _targetPupilX = 0;
                _targetPupilY = 0;
                _targetPupilScale = 1.0;
                _targetGazeX = 0;
                _targetGazeY = 0;
                EnsureRenderingLoop();
            }
            return;
        }

        if (NativeMethods.GetCursorPos(out var pt))
        {
            UpdateEyeTargetFromCursor(pt.X, pt.Y);
        }
    }

    private void UpdateEyeTargetFromCursor(int screenX, int screenY)
    {
        if (_idleState.State is CatIdleState.Daydream or CatIdleState.Sleepy || IsKeyLookActive())
        {
            return;
        }

        if (_viewModel?.Settings.EyesFollowPointer != true || !IsLoaded)
        {
            return;
        }

        try
        {
            var eyeCenterScreen = PointToScreen(new Point(148, 82));
            double dx = screenX - eyeCenterScreen.X;
            double dy = screenY - eyeCenterScreen.Y;
            double dist = Math.Sqrt(dx * dx + dy * dy);

            double newX = 0;
            double newY = 0;
            if (dist > 1.0)
            {
                double maxOffset = 3.2;
                double strength = Math.Min(1.0, dist / 120.0);
                newX = (dx / dist) * maxOffset * strength;
                newY = (dy / dist) * maxOffset * strength;
            }

            double newScale = dist < 150.0 ? 1.24 : 1.0;
            double newGazeX = Math.Clamp(dx / 180.0, -1.0, 1.0);
            double newGazeY = Math.Clamp(dy / 180.0, -1.0, 1.0);

            if (Math.Abs(newX - _targetPupilX) > 0.1 ||
                Math.Abs(newY - _targetPupilY) > 0.1 ||
                Math.Abs(newScale - _targetPupilScale) > 0.02 ||
                Math.Abs(newGazeX - _targetGazeX) > 0.02 ||
                Math.Abs(newGazeY - _targetGazeY) > 0.02)
            {
                _targetPupilX = newX;
                _targetPupilY = newY;
                _targetPupilScale = newScale;
                _targetGazeX = newGazeX;
                _targetGazeY = newGazeY;
                EnsureRenderingLoop();
            }
        }
        catch
        {
            // PointToScreen may throw if window is not yet attached to PresentationSource
        }
    }

    private PawSide ResolvePawSide(PawSide requested)
    {
        if (IsMouseRecentlyActive())
        {
            // Right paw (viewer-left) stays on the mouse while left paw (viewer-right) types
            return PawSide.Left;
        }

        if (requested != PawSide.Either)
        {
            return requested;
        }

        if (!_leftPaw.IsActive && _rightPaw.IsActive) return PawSide.Left;
        if (_rightPaw.IsActive && !_leftPaw.IsActive) return PawSide.Right;

        bool useLeft = _spaceUseLeft;
        _spaceUseLeft = !_spaceUseLeft;
        return useLeft ? PawSide.Left : PawSide.Right;
    }

    private void TriggerPawStrike(PawSide side, double targetCanvasX, double targetCanvasY)
    {
        PawSide resolved = ResolvePawSide(side);
        double smoothness = _viewModel?.Settings.AnimationSmoothness ?? 1.0;
        double duration = 0.11 * Math.Clamp(smoothness, 0.5, 2.0);

        if (resolved == PawSide.Right)
        {
            _lastRightPawKeyTick = Environment.TickCount64;
            _rightPawMouseBlend = 0.0;
            _rightPaw.StartStrike(targetCanvasX, targetCanvasY, duration);
        }
        else
        {
            _leftPaw.StartStrike(targetCanvasX, targetCanvasY, duration);
        }

        // Tiny subtle vertical rhythm only; spine never bends sideways on keystrokes
        _chestY.Impulse(18.0);
        _typingEnergy = Math.Min(1.0, _typingEnergy + 0.22);
        EnsureRenderingLoop();
    }

    private void EnsureRenderingLoop()
    {
        if (_isRenderingHooked) return;
        _isRenderingHooked = true;
        _lastRenderTimestamp = Stopwatch.GetTimestamp();
        CompositionTarget.Rendering += OnRendering;
    }

    private void StopRenderingLoop()
    {
        if (!_isRenderingHooked) return;
        _isRenderingHooked = false;
        CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        long now = Stopwatch.GetTimestamp();
        double elapsedMs = (double)(now - _lastRenderTimestamp) * 1000.0 / Stopwatch.Frequency;

        bool fullscreenThrottle = _viewModel?.Settings.SaveResourcesOnFullscreen == true &&
                                  InputHook.IsForegroundFullscreen(HostHwnd);
        if (fullscreenThrottle && elapsedMs < 22.0)
        {
            return;
        }

        double dt = Math.Clamp(elapsedMs / 1000.0, 0.001, 0.1);
        _lastRenderTimestamp = now;

        bool anyActive = false;

        // 0. Idle state machine & patting
        SyncIdleThresholds();
        var prevIdle = _lastIdleState;
        var currentIdle = _idleState.Update(DateTime.UtcNow);
        if (currentIdle != prevIdle)
        {
            ApplyIdleStateTransition(prevIdle, currentIdle);
        }

        if (UpdateIdleAndPatVisuals(dt, currentIdle))
        {
            anyActive = true;
        }

        // 1. Mouse mirroring & right-paw mouse blend
        bool mouseActive = IsMouseRecentlyActive();
        bool rightOnKeyboard = IsRightPawOnKeyboard();
        double targetBlend = rightOnKeyboard ? 0.0 : 1.0;
        if (Math.Abs(targetBlend - _rightPawMouseBlend) > 0.01)
        {
            _rightPawMouseBlend += (targetBlend - _rightPawMouseBlend) * Math.Min(1.0, dt * 10.0);
            anyActive = true;
        }
        else
        {
            _rightPawMouseBlend = targetBlend;
        }

        if (!mouseActive)
        {
            _targetMouseOffsetX *= Math.Max(0.0, 1.0 - dt * 6.0);
            _targetMouseOffsetY *= Math.Max(0.0, 1.0 - dt * 6.0);
        }
        _currentMouseOffsetX += (_targetMouseOffsetX - _currentMouseOffsetX) * Math.Min(1.0, dt * 16.0);
        _currentMouseOffsetY += (_targetMouseOffsetY - _currentMouseOffsetY) * Math.Min(1.0, dt * 16.0);
        MouseTranslate.X = _currentMouseOffsetX;
        MouseTranslate.Y = _currentMouseOffsetY;
        if (Math.Abs(_currentMouseOffsetX) > 0.05 || Math.Abs(_currentMouseOffsetY) > 0.05)
        {
            anyActive = true;
        }

        if (Math.Abs(_wheelFlickOffset) > 0.05)
        {
            _wheelFlickOffset *= Math.Max(0.0, 1.0 - dt * 18.0);
            anyActive = true;
        }
        else
        {
            _wheelFlickOffset = 0;
        }
        MouseWheelTranslate.Y = _wheelFlickOffset;

        // 2. Paws (RightPaw = viewer-left on mouse / keyboard / curled near belly; LeftPaw = curled near belly & strikes keys)
        double rightMouseX = MouseRestCenterX + _currentMouseOffsetX + 2.0;
        double rightMouseY = MouseRestCenterY + _currentMouseOffsetY - 8.0;
        bool mouseRecentForPose = IsMouseActiveWithin(1800);
        double targetRightIdleX = mouseRecentForPose ? rightMouseX : RightPawCurledX;
        double targetRightIdleY = mouseRecentForPose ? rightMouseY : RightPawCurledY;

        double rightRestX = RightPawKeyboardX + (targetRightIdleX - RightPawKeyboardX) * _rightPawMouseBlend;
        double rightRestY = RightPawKeyboardY + (targetRightIdleY - RightPawKeyboardY) * _rightPawMouseBlend;
        if (_rightPaw.Update(dt, rightRestX, rightRestY))
        {
            anyActive = true;
        }
        RightPawTranslate.X = _rightPaw.CurrentX;
        RightPawTranslate.Y = _rightPaw.CurrentY;
        RightPawScale.ScaleX = 1.0 + _rightPaw.Squash * 0.14;
        RightPawScale.ScaleY = 1.0 - _rightPaw.Squash * 0.14;

        if (_leftPaw.Update(dt, LeftPawRestCenterX, LeftPawRestCenterY))
        {
            anyActive = true;
        }
        LeftPawTranslate.X = _leftPaw.CurrentX;
        LeftPawTranslate.Y = _leftPaw.CurrentY;
        LeftPawScale.ScaleX = 1.0 + _leftPaw.Squash * 0.14;
        LeftPawScale.ScaleY = 1.0 - _leftPaw.Squash * 0.14;

        // 3. Whole-body springs, 2.5D head/neck gaze, typing energy & procedural Bezier rig
        double gazeLerp = Math.Min(1.0, dt * 10.0);
        _currentGazeX += (_targetGazeX - _currentGazeX) * gazeLerp;
        _currentGazeY += (_targetGazeY - _currentGazeY) * gazeLerp;
        FaceParallaxTranslate.X = _currentGazeX * 4.5;
        FaceParallaxTranslate.Y = _currentGazeY * 3.5;
        if (Math.Abs(_targetGazeX - _currentGazeX) > 0.005 || Math.Abs(_targetGazeY - _currentGazeY) > 0.005)
        {
            anyActive = true;
        }
        if (_typingEnergy > 0.005)
        {
            _typingEnergy = Math.Max(0.0, _typingEnergy - dt * 1.4);
            anyActive = true;
        }
        else
        {
            _typingEnergy = 0.0;
        }

        // Spine & torso pull/lean driven solely while actively moving the mouse (and not patting)
        bool mouseActivelyMoving = !_isPatting &&
                                   _lastMouseMoveTick != 0 &&
                                   Environment.TickCount64 - _lastMouseMoveTick < 250;
        if (mouseActivelyMoving)
        {
            _chestX.Target = _currentMouseOffsetX * 1.4;
            _chestY.Target = _currentMouseOffsetY * 0.7 + (currentIdle == CatIdleState.Daydream ? -2.0 : 0.0);
            _bodyTilt.Target = _currentMouseOffsetX * 0.85;
            anyActive = true;
        }
        else
        {
            _chestX.Target = 0.0;
            _chestY.Target = currentIdle == CatIdleState.Daydream ? -2.0 : 0.0;
            _bodyTilt.Target = 0.0;
        }
        _leftEarSpring.Target = -_bodyTilt.Value * 0.35;
        _rightEarSpring.Target = _bodyTilt.Value * 0.35;

        _chestX.Update(dt);
        _chestY.Update(dt);
        _bodyTilt.Update(dt);
        _leftEarSpring.Update(dt);
        _rightEarSpring.Update(dt);

        if (!_chestX.IsSettled() || !_chestY.IsSettled() || !_bodyTilt.IsSettled() ||
            !_leftEarSpring.IsSettled() || !_rightEarSpring.IsSettled())
        {
            anyActive = true;
        }

        LeftEarRotate.Angle = Math.Clamp(_leftEarSpring.Value, -7.0, 7.0);
        RightEarRotate.Angle = Math.Clamp(_rightEarSpring.Value, -7.0, 7.0);

        double wagSpeed = 2.6 + _typingEnergy * 6.5;
        _tailPhase += dt * wagSpeed;
        UpdateProceduralRig(currentIdle);

        // 4. Eye pupils
        double eyeLerp = Math.Min(1.0, dt * 14.0);
        _currentPupilX += (_targetPupilX - _currentPupilX) * eyeLerp;
        _currentPupilY += (_targetPupilY - _currentPupilY) * eyeLerp;
        _currentPupilScale += (_targetPupilScale - _currentPupilScale) * eyeLerp;

        LeftPupilTranslate.X = _currentPupilX;
        LeftPupilTranslate.Y = _currentPupilY;
        RightPupilTranslate.X = _currentPupilX;
        RightPupilTranslate.Y = _currentPupilY;
        LeftEyeHighlightTranslate.X = _currentPupilX;
        LeftEyeHighlightTranslate.Y = _currentPupilY;
        RightEyeHighlightTranslate.X = _currentPupilX;
        RightEyeHighlightTranslate.Y = _currentPupilY;
        LeftPupilScale.ScaleX = _currentPupilScale;
        LeftPupilScale.ScaleY = _currentPupilScale;
        RightPupilScale.ScaleX = _currentPupilScale;
        RightPupilScale.ScaleY = _currentPupilScale;

        if (Math.Abs(_targetPupilX - _currentPupilX) > 0.05 ||
            Math.Abs(_targetPupilY - _currentPupilY) > 0.05 ||
            Math.Abs(_targetPupilScale - _currentPupilScale) > 0.01)
        {
            anyActive = true;
        }

        if (!anyActive)
        {
            StopRenderingLoop();
        }
    }

    public void ClearAllKeyHighlights()
    {
        foreach (int vk in _pressedVisualKeys)
        {
            if (_keyVisuals.TryGetValue(vk, out var visual))
            {
                ApplyRestKeycapBrush(visual);
                visual.PressTranslate.Y = 0.0;
            }
        }
        _pressedVisualKeys.Clear();
    }

    private void BodyHitArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        DragRequested?.Invoke(this, EventArgs.Empty);
    }

    private void HeadGroup_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        _isPatting = true;
        _patElapsed = 0;
        HeadGroup.CaptureMouse();
        HeartsGroup.Visibility = Visibility.Visible;
        NotifyInput();
        UpdateEyeLids(_idleState.State);
    }

    private void HeadGroup_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        EndPatting();
    }

    private void HeadGroup_MouseLeave(object sender, MouseEventArgs e)
    {
        if (!HeadGroup.IsMouseCaptured)
        {
            EndPatting();
        }
    }

    private void EndPatting()
    {
        if (HeadGroup.IsMouseCaptured)
        {
            HeadGroup.ReleaseMouseCapture();
        }
        if (!_isPatting) return;
        _isPatting = false;
        HeartsGroup.Visibility = Visibility.Collapsed;
        UpdateEyeLids(_idleState.State);
        EnsureRenderingLoop();
    }

    private void InitializeIdleVisuals()
    {
        Z1.RenderTransform = _z1Translate;
        Z2.RenderTransform = _z2Translate;
        Z3.RenderTransform = _z3Translate;
        Heart1.RenderTransform = _heart1Translate;
        Heart2.RenderTransform = _heart2Translate;

        _rightPaw.SetImmediate(MouseRestCenterX + 2.0, MouseRestCenterY - 8.0);
        _leftPaw.SetImmediate(LeftPawRestCenterX, LeftPawRestCenterY);
        RightPawTranslate.X = _rightPaw.CurrentX;
        RightPawTranslate.Y = _rightPaw.CurrentY;
        LeftPawTranslate.X = _leftPaw.CurrentX;
        LeftPawTranslate.Y = _leftPaw.CurrentY;
    }

    private void SyncIdleThresholds()
    {
        if (_viewModel is null) return;
        _idleState.DaydreamSeconds = Math.Max(1.0, _viewModel.Settings.DaydreamSeconds);
        _idleState.SleepySeconds = Math.Max(1.0, _viewModel.Settings.SleepySeconds);
    }

    private void OnPollTick()
    {
        SyncIdleThresholds();
        var prev = _lastIdleState;
        var current = _idleState.Update(DateTime.UtcNow);
        if (current != prev)
        {
            ApplyIdleStateTransition(prev, current);
            EnsureRenderingLoop();
        }
        else if (current != CatIdleState.Active || _isPatting)
        {
            EnsureRenderingLoop();
        }

        UpdateEyeTargetFromCursor();
    }

    private void NotifyInput()
    {
        SyncIdleThresholds();
        var prev = _lastIdleState;
        _idleState.OnInput(DateTime.UtcNow);
        if (_idleState.State != prev)
        {
            ApplyIdleStateTransition(prev, _idleState.State);
        }
        EnsureRenderingLoop();
    }

    private void ApplyIdleStateTransition(CatIdleState prev, CatIdleState next)
    {
        _lastIdleState = next;
        _idleAnimTime = 0;
        _blinkTimer = 0;
        _isBlinking = false;

        if (next == CatIdleState.WakingUp)
        {
            _wakeElapsed = 0;
        }

        ZzzGroup.Visibility = next == CatIdleState.Sleepy ? Visibility.Visible : Visibility.Collapsed;
        UpdateEyeLids(next);
    }

    private void UpdateEyeLids(CatIdleState state)
    {
        bool happy = _isPatting;
        bool sleepy = !happy && state == CatIdleState.Sleepy;
        bool blink = !happy && !sleepy && _isBlinking;
        bool closed = happy || sleepy || blink;

        var openVis = closed ? Visibility.Collapsed : Visibility.Visible;
        var happyVis = happy ? Visibility.Visible : Visibility.Collapsed;
        var sleepVis = (!happy && (sleepy || blink)) ? Visibility.Visible : Visibility.Collapsed;

        LeftEyeOpenGroup.Visibility = openVis;
        RightEyeOpenGroup.Visibility = openVis;
        LeftHappyLid.Visibility = happyVis;
        RightHappyLid.Visibility = happyVis;
        LeftSleepLid.Visibility = sleepVis;
        RightSleepLid.Visibility = sleepVis;
    }

    private bool UpdateIdleAndPatVisuals(double dt, CatIdleState state)
    {
        bool active = false;
        _idleAnimTime += dt;

        double targetHeadY = 0.0;
        double targetHeadAngle = 0.0;
        double targetCheekOpacity = 0.0;

        if (_isPatting)
        {
            _patElapsed += dt;
            targetHeadY = 1.5;
            targetHeadAngle = 5.0 + Math.Sin(_patElapsed * 4.5) * 2.0;
            targetCheekOpacity = 0.75;
            UpdateFloatingElement(_patElapsed, 1.4, 0.0, 1.0, _heart1Translate, Heart1, 18.0);
            UpdateFloatingElement(_patElapsed, 1.4, 0.5, -1.0, _heart2Translate, Heart2, 18.0);
            active = true;
        }
        else if (state == CatIdleState.WakingUp)
        {
            _wakeElapsed += dt;
            double t = Math.Clamp(_wakeElapsed / IdleStateMachine.WakeDurationSeconds, 0.0, 1.0);
            _currentHeadAngle = Math.Sin(t * Math.PI * 5.0) * 10.0 * (1.0 - t);
            active = true;
        }
        else if (state == CatIdleState.Sleepy)
        {
            targetHeadY = 2.5 + Math.Sin(_idleAnimTime * 2.1) * 1.6;
            _targetGazeX = 0.0;
            _targetGazeY = 0.25;
            const double zPeriod = 2.4;
            UpdateFloatingElement(_idleAnimTime, zPeriod, 0.0, 1.0, _z1Translate, Z1, 16.0);
            UpdateFloatingElement(_idleAnimTime, zPeriod, 0.33, 1.0, _z2Translate, Z2, 18.0);
            UpdateFloatingElement(_idleAnimTime, zPeriod, 0.66, 1.0, _z3Translate, Z3, 20.0);
            active = true;
        }
        else if (state == CatIdleState.Daydream)
        {
            targetHeadY = -3.0 + Math.Sin(_idleAnimTime * 1.6) * 0.8;
            _targetPupilX = 1.8;
            _targetPupilY = -2.2;
            _targetPupilScale = 1.0;
            _targetGazeX = 0.35;
            _targetGazeY = -0.35;

            _blinkTimer += dt;
            if (!_isBlinking && _blinkTimer >= 3.4)
            {
                _isBlinking = true;
                _blinkTimer = 0;
                UpdateEyeLids(state);
            }
            else if (_isBlinking && _blinkTimer >= 0.16)
            {
                _isBlinking = false;
                _blinkTimer = 0;
                UpdateEyeLids(state);
            }
            active = true;
        }

        double headLerp = Math.Min(1.0, dt * 12.0);
        _currentHeadY += (targetHeadY - _currentHeadY) * headLerp;
        if (Math.Abs(targetHeadY - _currentHeadY) > 0.05)
        {
            active = true;
        }

        if (state != CatIdleState.WakingUp || _isPatting)
        {
            _currentHeadAngle += (targetHeadAngle - _currentHeadAngle) * headLerp;
            if (Math.Abs(targetHeadAngle - _currentHeadAngle) > 0.05)
            {
                active = true;
            }
        }

        _currentCheekOpacity += (targetCheekOpacity - _currentCheekOpacity) * headLerp;
        LeftCheek.Opacity = _currentCheekOpacity;
        RightCheek.Opacity = _currentCheekOpacity;
        if (Math.Abs(targetCheekOpacity - _currentCheekOpacity) > 0.01)
        {
            active = true;
        }

        return active;
    }

    private void UpdateProceduralRig(CatIdleState state)
    {
        double breathe = state == CatIdleState.Sleepy
            ? Math.Sin(_idleAnimTime * 2.1) * 1.6
            : Math.Sin(_idleAnimTime * 2.3) * 1.1;

        double chestX = 148.0 + _chestX.Value;
        double chestY = 108.0 + _chestY.Value + breathe * 0.6;
        double spineBend = _chestX.Value * 0.65;

        HeadTranslate.X = _chestX.Value * 1.05 + _currentGazeX * 6.5;
        HeadTranslate.Y = _chestY.Value * 0.95 + _currentHeadY + breathe * 0.4 + _currentGazeY * 5.0;
        HeadRotate.Angle = _bodyTilt.Value * 0.55 + _currentHeadAngle + _currentGazeX * 7.5;

        double headCenterX = 148.0 + HeadTranslate.X;
        double headCenterY = 82.0 + HeadTranslate.Y;
        var leftNeck = new Point(headCenterX - 24.0, headCenterY + 14.0);
        var rightNeck = new Point(headCenterX + 26.0, headCenterY + 10.0);

        // Plush, rounded, pear-shaped sitting torso with smooth bottom belly arc (zero sharp corners)
        var torso = new StreamGeometry();
        using (var ctx = torso.Open())
        {
            ctx.BeginFigure(leftNeck, true, true);
            ctx.BezierTo(
                new Point(chestX - 38.0 + spineBend * 0.35, chestY + 26.0),
                new Point(110.0 + spineBend * 0.2, 178.0),
                new Point(132.0, 194.0),
                true, true);
            ctx.BezierTo(
                new Point(148.0, 201.0),
                new Point(176.0, 201.0),
                new Point(192.0, 194.0),
                true, true);
            ctx.BezierTo(
                new Point(214.0 + spineBend * 0.25, 178.0),
                new Point(chestX + 36.0 + spineBend * 0.55, chestY + 26.0),
                rightNeck,
                true, true);
            ctx.LineTo(leftNeck, true, true);
        }
        torso.Freeze();
        TorsoPath.Data = torso;

        var belly = new StreamGeometry();
        using (var ctx = belly.Open())
        {
            ctx.BeginFigure(new Point(chestX - 4.0, chestY + 24.0), true, true);
            ctx.BezierTo(
                new Point(chestX - 24.0 + spineBend * 0.3, chestY + 46.0),
                new Point(132.0, 186.0),
                new Point(144.0, 192.0),
                true, true);
            ctx.BezierTo(
                new Point(162.0, 195.0),
                new Point(178.0, 192.0),
                new Point(186.0, 186.0),
                true, true);
            ctx.BezierTo(
                new Point(188.0 + spineBend * 0.25, 162.0),
                new Point(chestX + 14.0 + spineBend * 0.35, chestY + 42.0),
                new Point(chestX - 4.0, chestY + 24.0),
                true, true);
        }
        belly.Freeze();
        BellyPath.Data = belly;

        // Seamless thick shoulder-to-arm blend tucked cleanly inside torso silhouette
        UpdateArmGeometry(
            RightArmPath,
            RightArmEdgePath,
            new Point(chestX - 15.0, chestY + 22.0),
            new Point(_rightPaw.CurrentX, _rightPaw.CurrentY),
            elbowBendX: -6.0,
            halfWidthShoulder: 11.5,
            halfWidthWrist: 7.2);

        UpdateArmGeometry(
            LeftArmPath,
            LeftArmEdgePath,
            new Point(chestX + 14.0, chestY + 24.0),
            new Point(_leftPaw.CurrentX, _leftPaw.CurrentY),
            elbowBendX: 5.0,
            halfWidthShoulder: 11.5,
            halfWidthWrist: 7.2);

        // Undulating S-curve Bezier tail
        UpdateTailGeometry(state);
    }

    private static void UpdateArmGeometry(
        Path armPath,
        Path edgePath,
        Point shoulder,
        Point paw,
        double elbowBendX,
        double halfWidthShoulder,
        double halfWidthWrist)
    {
        double dx = paw.X - shoulder.X;
        double dy = paw.Y - shoulder.Y;
        double len = Math.Max(1.0, Math.Sqrt(dx * dx + dy * dy));
        double dirX = dx / len;
        double dirY = dy / len;
        double nx = -dirY;
        double ny = dirX;

        var elbow = new Point(
            (shoulder.X + paw.X) * 0.5 + elbowBendX,
            (shoulder.Y + paw.Y) * 0.5 + 6.0);

        double halfElbow = (halfWidthShoulder + halfWidthWrist) * 0.5;

        var sLeft = new Point(shoulder.X - nx * halfWidthShoulder, shoulder.Y - ny * halfWidthShoulder);
        var sRight = new Point(shoulder.X + nx * halfWidthShoulder, shoulder.Y + ny * halfWidthShoulder);
        var sCap = new Point(shoulder.X - dirX * halfWidthShoulder, shoulder.Y - dirY * halfWidthShoulder);
        var eLeft = new Point(elbow.X - nx * halfElbow, elbow.Y - ny * halfElbow);
        var eRight = new Point(elbow.X + nx * halfElbow, elbow.Y + ny * halfElbow);
        var pLeft = new Point(paw.X - nx * halfWidthWrist, paw.Y - ny * halfWidthWrist);
        var pRight = new Point(paw.X + nx * halfWidthWrist, paw.Y + ny * halfWidthWrist);

        var arm = new StreamGeometry();
        using (var ctx = arm.Open())
        {
            ctx.BeginFigure(sLeft, true, true);
            ctx.QuadraticBezierTo(eLeft, pLeft, true, true);
            ctx.LineTo(pRight, true, true);
            ctx.QuadraticBezierTo(eRight, sRight, true, true);
            ctx.QuadraticBezierTo(sCap, sLeft, true, true);
        }
        arm.Freeze();
        armPath.Data = arm;

        // 2 delicate open side crease lines starting ~45% down the arm toward the wrist
        var edge = new StreamGeometry();
        using (var ctx = edge.Open())
        {
            const double tStart = 0.45;
            var leftStart = EvalQuadBezier(sLeft, eLeft, pLeft, tStart);
            var leftCtrl = LerpPoint(eLeft, pLeft, tStart);
            ctx.BeginFigure(leftStart, false, false);
            ctx.QuadraticBezierTo(leftCtrl, pLeft, true, true);

            var rightStart = EvalQuadBezier(sRight, eRight, pRight, tStart);
            var rightCtrl = LerpPoint(eRight, pRight, tStart);
            ctx.BeginFigure(rightStart, false, false);
            ctx.QuadraticBezierTo(rightCtrl, pRight, true, true);
        }
        edge.Freeze();
        edgePath.Data = edge;
    }

    private static Point LerpPoint(Point a, Point b, double t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    private static Point EvalQuadBezier(Point p0, Point p1, Point p2, double t)
    {
        double u = 1.0 - t;
        return new Point(
            u * u * p0.X + 2.0 * u * t * p1.X + t * t * p2.X,
            u * u * p0.Y + 2.0 * u * t * p1.Y + t * t * p2.Y);
    }

    private void UpdateTailGeometry(CatIdleState state)
    {
        var hip = new Point(198.0, 174.0);
        var tail = new StreamGeometry();

        using (var ctx = tail.Open())
        {
            ctx.BeginFigure(hip, false, false);
            if (state == CatIdleState.Sleepy)
            {
                double droopWave = Math.Sin(_tailPhase * 0.7) * 2.5;
                ctx.BezierTo(
                    new Point(236.0, 184.0),
                    new Point(264.0, 192.0 + droopWave),
                    new Point(288.0, 186.0 + droopWave),
                    true, true);
            }
            else
            {
                double amp = 6.5 + _typingEnergy * 6.0;
                double w1 = Math.Sin(_tailPhase) * amp;
                double w2 = Math.Sin(_tailPhase - 1.3) * amp;
                double w3 = Math.Sin(_tailPhase - 2.4) * (amp * 0.85);
                ctx.BezierTo(
                    new Point(238.0, 182.0 + w1),
                    new Point(262.0, 152.0 + w2),
                    new Point(290.0, 146.0 + w3),
                    true, true);
            }
        }

        tail.Freeze();
        TailPath.Data = tail;
    }

    private static void UpdateFloatingElement(
        double elapsed,
        double period,
        double offsetFraction,
        double swaySign,
        TranslateTransform transform,
        UIElement element,
        double riseHeight)
    {
        double p = ((elapsed + period * offsetFraction) % period) / period;
        transform.Y = -p * riseHeight;
        transform.X = swaySign * Math.Sin(p * Math.PI * 2.0) * 2.8;
        element.Opacity = Math.Sin(p * Math.PI);
    }

    private static SolidColorBrush FreezeBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private sealed record KeyVisual(
        Border Cap,
        TextBlock? Label,
        KeyCapInfo Info,
        TranslateTransform PressTranslate);

    private sealed class Spring1D
    {
        private readonly double _stiffness;
        private readonly double _damping;

        public Spring1D(double stiffness, double damping)
        {
            _stiffness = stiffness;
            _damping = damping;
        }

        public double Value { get; private set; }
        public double Velocity { get; private set; }
        public double Target { get; set; }

        public void Impulse(double dv) => Velocity += dv;

        public void Update(double dt)
        {
            double force = (Target - Value) * _stiffness;
            Velocity = (Velocity + force * dt) * Math.Exp(-_damping * dt);
            Value += Velocity * dt;
        }

        public bool IsSettled(double tolerance = 0.05) =>
            Math.Abs(Target - Value) < tolerance && Math.Abs(Velocity) < tolerance;
    }

    private sealed class PawAnimState
    {
        public double CurrentX { get; private set; }
        public double CurrentY { get; private set; }
        public double Squash { get; private set; }
        public bool IsActive { get; private set; }

        private double _startX;
        private double _startY;
        private double _targetX;
        private double _targetY;
        private double _elapsed;
        private double _duration = 0.11;

        public void SetImmediate(double x, double y)
        {
            CurrentX = x;
            CurrentY = y;
            Squash = 0.0;
            IsActive = false;
        }

        public void StartStrike(double targetX, double targetY, double durationSeconds)
        {
            _startX = CurrentX;
            _startY = CurrentY;
            _targetX = targetX;
            _targetY = targetY;
            _elapsed = 0;
            _duration = Math.Max(0.05, durationSeconds);
            IsActive = true;
        }

        public bool Update(double dt, double restX, double restY)
        {
            if (!IsActive)
            {
                Squash = Math.Max(0.0, Squash - dt * 10.0);
                double dx = restX - CurrentX;
                double dy = restY - CurrentY;
                if (Math.Abs(dx) < 0.05 && Math.Abs(dy) < 0.05 && Squash < 0.01)
                {
                    CurrentX = restX;
                    CurrentY = restY;
                    Squash = 0.0;
                    return false;
                }
                CurrentX += dx * Math.Min(1.0, dt * 16.0);
                CurrentY += dy * Math.Min(1.0, dt * 16.0);
                return true;
            }

            _elapsed += dt;
            double t = Math.Clamp(_elapsed / _duration, 0.0, 1.0);

            if (t < 0.35)
            {
                double p = EaseOutCubic(t / 0.35);
                CurrentX = Lerp(_startX, _targetX, p);
                CurrentY = Lerp(_startY, _targetY - 7.0, p);
                Squash = 0.0;
            }
            else if (t < 0.55)
            {
                double p = EaseOutCubic((t - 0.35) / 0.20);
                CurrentX = _targetX;
                CurrentY = Lerp(_targetY - 7.0, _targetY + 1.5, p);
                Squash = Math.Sin(p * Math.PI);
            }
            else
            {
                double p = EaseInOutCubic((t - 0.55) / 0.45);
                CurrentX = Lerp(_targetX, restX, p);
                CurrentY = Lerp(_targetY + 1.5, restY, p);
                Squash = 0.0;
            }

            if (t >= 1.0)
            {
                CurrentX = restX;
                CurrentY = restY;
                Squash = 0.0;
                IsActive = false;
                return false;
            }

            return true;
        }

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;
        private static double EaseOutCubic(double t) => 1.0 - Math.Pow(1.0 - t, 3);
        private static double EaseInOutCubic(double t) => t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
    }
}
