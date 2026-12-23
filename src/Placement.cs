using System;
using System.Drawing;

namespace CaretFollower;

public static class Placement
{
    /// <summary>Offset is measured from the caret's top right to the overlay's bottom left.
    /// Try the opposite side before clamping to the monitor work area.</summary>
    public static Point Target(Rectangle caret, Size overlay, Rectangle area, Point offset)
    {
        if (overlay.Width < 1 || overlay.Height < 1) throw new ArgumentOutOfRangeException(nameof(overlay));
        if (area.Width < 1 || area.Height < 1) throw new ArgumentOutOfRangeException(nameof(area));
        return new Point(
            Fit(caret.Right + offset.X, caret.Left - offset.X - overlay.Width,
                area.Left, area.Right - overlay.Width),
            Fit(caret.Top + offset.Y - overlay.Height, caret.Bottom - offset.Y,
                area.Top, area.Bottom - overlay.Height));
    }

    private static int Fit(int preferred, int other, int min, int max)
    {
        if (preferred >= min && preferred <= max) return preferred;
        if (other >= min && other <= max) return other;
        return Math.Max(min, Math.Min(preferred, max));
    }

    /// <summary>Frame-rate independent exponential approach. Snap on initial appearance.</summary>
    public static PointF Glide(PointF? previous, Point target, double elapsedMs, double responseMs = 75)
    {
        if (!previous.HasValue || responseMs <= 0) return target;
        var start = previous.Value;
        float alpha = (float)(1 - Math.Exp(-Math.Max(0, elapsedMs) / responseMs));
        return new PointF(start.X + (target.X - start.X) * alpha, start.Y + (target.Y - start.Y) * alpha);
    }
}
