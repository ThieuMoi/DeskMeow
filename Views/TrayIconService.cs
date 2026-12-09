using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using DeskCat.Input;

namespace DeskCat.Views;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _lockItem;
    private readonly ToolStripMenuItem _privacyItem;
    private readonly ToolStripMenuItem _startupItem;
    private readonly Icon _icon;
    private bool _disposed;

    public event Action? SettingsRequested;
    public event Action? LockToggled;
    public event Action? PrivacyModeToggled;
    public event Action? StartWithWindowsToggled;
    public event Action? QuitRequested;

    public TrayIconService()
    {
        _icon = CreateCatIcon();

        _lockItem = new ToolStripMenuItem("Lock");
        _lockItem.Click += (_, _) => LockToggled?.Invoke();

        _privacyItem = new ToolStripMenuItem("Privacy Mode");
        _privacyItem.Click += (_, _) => PrivacyModeToggled?.Invoke();

        _startupItem = new ToolStripMenuItem("Start with Windows");
        _startupItem.Click += (_, _) => StartWithWindowsToggled?.Invoke();

        var settingsItem = new ToolStripMenuItem("Settings");
        settingsItem.Click += (_, _) => SettingsRequested?.Invoke();

        var quitItem = new ToolStripMenuItem("Quit");
        quitItem.Click += (_, _) => QuitRequested?.Invoke();

        _menu = new ContextMenuStrip();
        _menu.Items.Add(settingsItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_lockItem);
        _menu.Items.Add(_privacyItem);
        _menu.Items.Add(_startupItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(quitItem);

        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = "DeskCat",
            ContextMenuStrip = _menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => SettingsRequested?.Invoke();
    }

    public void SyncState(bool isLocked, bool privacyMode, bool startWithWindows)
    {
        _lockItem.Checked = isLocked;
        _privacyItem.Checked = privacyMode;
        _startupItem.Checked = startWithWindows;
    }

    private static Icon CreateCatIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var bodyBrush = new SolidBrush(Color.FromArgb(0xF4, 0xA2, 0x61));
        using var earInnerBrush = new SolidBrush(Color.FromArgb(0xF6, 0xB8, 0xC6));
        using var eyeBrush = new SolidBrush(Color.FromArgb(0x2B, 0x2D, 0x42));
        using var noseBrush = new SolidBrush(Color.FromArgb(0xFF, 0x8F, 0xA3));

        // Left and right outer ears
        g.FillPolygon(bodyBrush, new[] { new Point(4, 15), new Point(6, 3), new Point(14, 10) });
        g.FillPolygon(bodyBrush, new[] { new Point(28, 15), new Point(26, 3), new Point(18, 10) });

        // Inner ears
        g.FillPolygon(earInnerBrush, new[] { new Point(6, 13), new Point(7, 6), new Point(12, 10) });
        g.FillPolygon(earInnerBrush, new[] { new Point(26, 13), new Point(25, 6), new Point(20, 10) });

        // Head
        g.FillEllipse(bodyBrush, 4, 8, 24, 21);

        // Eyes
        g.FillEllipse(eyeBrush, 9, 15, 4, 4);
        g.FillEllipse(eyeBrush, 19, 15, 4, 4);

        // Nose
        g.FillPolygon(noseBrush, new[] { new Point(14, 21), new Point(18, 21), new Point(16, 24) });

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _icon.Dispose();
    }
}
