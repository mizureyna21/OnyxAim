using System.Collections.Concurrent;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;

namespace OnyxAim.License;

/// <summary>
/// OnyxAim control painters. The patcher redirects the original WinForms OnPaint bodies
/// (FlatButton, Dropdown, CardPanel) to these methods so every page shares one visual
/// language: rounded onyx surfaces, hairline borders and an amber accent.
/// The originals' animation state (hover / press / open) is read from the control's
/// private fields, so existing timers and behaviour keep working unchanged.
/// </summary>
public static class Skin
{
    internal static readonly Color Bg = Color.FromArgb(6, 6, 8);
    internal static readonly Color Surface = Color.FromArgb(17, 17, 21);
    internal static readonly Color Field = Color.FromArgb(29, 29, 37);
    internal static readonly Color FieldHover = Color.FromArgb(38, 38, 48);
    internal static readonly Color Border = Color.FromArgb(52, 52, 64);
    internal static readonly Color BorderSoft = Color.FromArgb(34, 34, 43);
    internal static readonly Color Amber = Color.FromArgb(245, 158, 11);
    internal static readonly Color AmberSoft = Color.FromArgb(138, 104, 38);
    internal static readonly Color TextMuted = Color.FromArgb(138, 138, 148);
    internal static readonly Color DisabledFill = Color.FromArgb(30, 30, 37);
    internal static readonly Color DisabledText = Color.FromArgb(110, 110, 122);

    private static readonly ConcurrentDictionary<(Type, string), FieldInfo?> FieldCache = new();
    private static readonly ConcurrentDictionary<(Type, string), PropertyInfo?> PropCache = new();

    internal static Color Mix(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return Color.FromArgb(
            a.A + (int)((b.A - a.A) * t),
            a.R + (int)((b.R - a.R) * t),
            a.G + (int)((b.G - a.G) * t),
            a.B + (int)((b.B - a.B) * t));
    }

    internal static Color Lighten(Color c, float amount) => Mix(c, Color.FromArgb(c.A, 255, 255, 255), amount);

    internal static Color Darken(Color c, float amount) => Mix(c, Color.FromArgb(c.A, 0, 0, 0), amount);

    internal static float Luminance(Color c) => (0.299f * c.R + 0.587f * c.G + 0.114f * c.B) / 255f;

    internal static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(Math.Min(radius * 2f, r.Width), r.Height);
        if (d <= 1f)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180f, 90f);
        path.AddArc(r.Right - d, r.Y, d, d, 270f, 90f);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
        path.AddArc(r.X, r.Bottom - d, d, d, 90f, 90f);
        path.CloseFigure();
        return path;
    }

    internal static Color ParentBg(Control c)
    {
        try
        {
            return c.Parent != null ? c.Parent.BackColor : Bg;
        }
        catch
        {
            return Bg;
        }
    }

    private static FieldInfo? FindField(Type type, string name)
    {
        return FieldCache.GetOrAdd((type, name), static key =>
        {
            for (Type? t = key.Item1; t != null; t = t.BaseType)
            {
                FieldInfo? f = t.GetField(key.Item2, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (f != null) return f;
            }
            return null;
        });
    }

    private static PropertyInfo? FindProp(Type type, string name)
    {
        return PropCache.GetOrAdd((type, name), static key =>
            key.Item1.GetProperty(key.Item2, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public));
    }

    internal static float ReadFloat(object o, string name)
    {
        try
        {
            object? v = FindField(o.GetType(), name)?.GetValue(o);
            return v is float f && !float.IsNaN(f) && !float.IsInfinity(f) ? Math.Clamp(f, 0f, 1f) : 0f;
        }
        catch
        {
            return 0f;
        }
    }

    internal static int ReadInt(object o, string name, int fallback)
    {
        try
        {
            object? v = FindField(o.GetType(), name)?.GetValue(o);
            return v is int i ? i : fallback;
        }
        catch
        {
            return fallback;
        }
    }

    internal static Color ReadColor(object o, string name, Color fallback)
    {
        try
        {
            object? v = FindField(o.GetType(), name)?.GetValue(o);
            return v is Color c ? c : fallback;
        }
        catch
        {
            return fallback;
        }
    }

    internal static object? ReadProp(object o, string name)
    {
        try
        {
            return FindProp(o.GetType(), name)?.GetValue(o);
        }
        catch
        {
            return null;
        }
    }

    // ---------------- CardPanel.OnPaint ----------------

    public static void PaintCard(Control c, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg = ParentBg(c);
            int w = c.Width, h = c.Height;
            g.Clear(bg);
            if (w < 2 || h < 2) return;
            var rect = new RectangleF(0.5f, 0.5f, w - 1f, h - 1f);
            using GraphicsPath path = RoundRect(rect, 10f);
            using (var fill = new SolidBrush(c.BackColor)) g.FillPath(fill, path);
            using (var pen = new Pen(BorderSoft, 1f)) g.DrawPath(pen, path);
            Color accent = ReadProp(c, "d") is Color ac ? ac : Color.Empty;
            if (accent.A > 0 && w > 70)
            {
                using GraphicsPath bar = RoundRect(new RectangleF(18f, 0f, 44f, 3f), 1.5f);
                using var brush = new SolidBrush(accent);
                g.FillPath(brush, bar);
            }
        }
        catch
        {
            try
            {
                g.SmoothingMode = SmoothingMode.None;
                g.Clear(ParentBg(c));
            }
            catch
            {
                // painting must never crash the app
            }
        }
    }

    // ---------------- FlatButton.OnPaint ----------------

    public static void PaintButton(Control c, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(ParentBg(c));
            int w = c.Width, h = c.Height;
            if (w < 2 || h < 2) return;

            bool enabled = c.Enabled;
            float hover = ReadFloat(c, "j");
            float press = ReadFloat(c, "k");
            Color back = c.BackColor;
            Color fore = c.ForeColor;
            if (!enabled)
            {
                back = Color.FromArgb(46, 46, 54);
                fore = TextMuted;
            }
            else
            {
                back = Mix(back, Lighten(back, 0.14f), hover);
                back = Mix(back, Darken(back, 0.16f), press);
                if (Luminance(back) > 0.6f) fore = Color.FromArgb(10, 10, 14);
            }

            bool swatch = w <= 34 && h <= 34;
            float radius = swatch ? 6f : Math.Min(10f, h / 2f - 0.5f);
            var rect = new RectangleF(0.5f, 0.5f, w - 1f, h - 1f);
            float hl = Math.Max(hover, press);
            using (GraphicsPath path = RoundRect(rect, radius))
            {
                Color top = enabled ? Lighten(back, 0.06f) : back;
                using (var fill = new LinearGradientBrush(new RectangleF(0.5f, 0.5f, w - 1f, h), top, back, 90f))
                    g.FillPath(fill, path);

                Color border;
                if (!enabled) border = BorderSoft;
                else if (Luminance(back) > 0.3f) border = Darken(back, 0.25f);
                else border = Mix(Border, Amber, hl * 0.7f);
                using (var pen = new Pen(border, 1f)) g.DrawPath(pen, path);
            }

            if (!string.IsNullOrEmpty(c.Text))
            {
                bool upper = ReadInt(c, "o", 0) == 0 && w >= 56 && h >= 26;
                string text = upper ? c.Text.ToUpperInvariant() : c.Text;
                int dy = (int)Math.Round(press);
                TextRenderer.DrawText(g, text, c.Font, new Rectangle(0, dy, w, h), fore,
                    TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
            }
        }
        catch
        {
            try
            {
                g.SmoothingMode = SmoothingMode.None;
                g.Clear(ParentBg(c));
                using var brush = new SolidBrush(c.Enabled ? c.BackColor : Color.FromArgb(46, 46, 54));
                g.FillRectangle(brush, 0, 0, c.Width, c.Height);
                if (!string.IsNullOrEmpty(c.Text))
                {
                    TextRenderer.DrawText(g, c.Text, c.Font, new Rectangle(0, 0, c.Width, c.Height), c.ForeColor,
                        TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
                }
            }
            catch
            {
                // painting must never crash the app
            }
        }
    }

    // ---------------- Dropdown.OnPaint ----------------

    public static void PaintDropdown(Control c, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(ParentBg(c));
            int w = c.Width, h = c.Height;
            if (w < 2 || h < 2) return;

            bool enabled = c.Enabled;
            float hover = ReadFloat(c, "w");
            float open = ReadFloat(c, "x");
            bool focused = c.Focused;
            float emphasis = Math.Max(Math.Max(hover, open), focused ? 0.7f : 0f);

            float radius = Math.Min(10f, h / 2f - 0.5f);
            var rect = new RectangleF(0.5f, 0.5f, w - 1f, h - 1f);
            Color fill = enabled ? Mix(Field, FieldHover, Math.Max(hover, open)) : Color.FromArgb(21, 21, 27);
            using (GraphicsPath path = RoundRect(rect, radius))
            {
                using (var brush = new LinearGradientBrush(new RectangleF(0.5f, 0.5f, w - 1f, h), Lighten(fill, 0.05f), fill, 90f))
                    g.FillPath(brush, path);
                Color border = !enabled ? BorderSoft : Mix(Border, AmberSoft, emphasis);
                if (enabled && (open > 0.45f || focused)) border = Amber;
                using (var pen = new Pen(border, 1f)) g.DrawPath(pen, path);
            }

            string text = "";
            object? item = ReadProp(c, "F");
            if (item != null)
            {
                try { text = item.ToString() ?? ""; } catch { text = ""; }
            }
            Color textColor = enabled ? c.ForeColor : TextMuted;
            TextRenderer.DrawText(g, text, c.Font, new Rectangle(14, 0, w - 14 - 30, h), textColor,
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.Left);

            Color chevron = enabled ? Mix(TextMuted, Amber, emphasis) : Color.FromArgb(70, 70, 82);
            GraphicsState state = g.Save();
            try
            {
                g.TranslateTransform(w - 17f, h / 2f);
                g.RotateTransform(180f * open);
                using var pen = new Pen(chevron, 1.8f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                };
                g.DrawLines(pen, new[] { new PointF(-4f, -2f), new PointF(0f, 2f), new PointF(4f, -2f) });
            }
            finally
            {
                g.Restore(state);
            }
        }
        catch
        {
            try
            {
                g.SmoothingMode = SmoothingMode.None;
                g.Clear(ParentBg(c));
                using var brush = new SolidBrush(c.Enabled ? Field : Color.FromArgb(21, 21, 27));
                g.FillRectangle(brush, 0, 0, c.Width, c.Height);
            }
            catch
            {
                // painting must never crash the app
            }
        }
    }
}
