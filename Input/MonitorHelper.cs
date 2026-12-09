using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Media;

namespace DeskCat.Input;

public static class MonitorHelper
{
    public static (double Left, double Top) ClampToVisibleMonitors(Window window, double left, double top, double width, double height)
    {
        var dpi = VisualTreeHelper.GetDpi(window);
        double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

        var bounds = new List<(double X, double Y, double W, double H)>();
        foreach (var screen in Screen.AllScreens)
        {
            var wa = screen.WorkingArea;
            bounds.Add((wa.X / scaleX, wa.Y / scaleY, wa.Width / scaleX, wa.Height / scaleY));
        }

        return ClampRectToBounds(left, top, width, height, bounds);
    }

    public static (double Left, double Top) ClampRectToBounds(
        double left,
        double top,
        double width,
        double height,
        IReadOnlyList<(double X, double Y, double W, double H)> monitors)
    {
        if (monitors.Count == 0)
        {
            return (Math.Max(0, left), Math.Max(0, top));
        }

        double centerX = left + width / 2.0;
        double centerY = top + height / 2.0;

        var best = monitors[0];
        double bestDistSq = double.MaxValue;

        foreach (var m in monitors)
        {
            double clampedCx = Math.Clamp(centerX, m.X, m.X + m.W);
            double clampedCy = Math.Clamp(centerY, m.Y, m.Y + m.H);
            double dx = centerX - clampedCx;
            double dy = centerY - clampedCy;
            double distSq = dx * dx + dy * dy;
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                best = m;
            }
        }

        double maxLeft = best.X + Math.Max(0, best.W - width);
        double maxTop = best.Y + Math.Max(0, best.H - height);

        double clampedLeft = double.IsNaN(left) ? best.X + (best.W - width) * 0.85 : Math.Clamp(left, best.X, maxLeft);
        double clampedTop = double.IsNaN(top) ? best.Y + (best.H - height) * 0.80 : Math.Clamp(top, best.Y, maxTop);

        return (clampedLeft, clampedTop);
    }
}
