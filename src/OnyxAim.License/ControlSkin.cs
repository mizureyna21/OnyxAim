using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace OnyxAim.License;

/// <summary>
/// Runtime polish for controls that are plain WinForms primitives in the original app
/// (the two active-macro summary labels and the small numeric/text input boxes).
/// Custom-painted controls (sliders, toggles, buttons, dropdowns, cards) are skinned
/// by <see cref="Skin"/> through the patched OnPaint methods instead.
/// </summary>
internal static class ControlSkin
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    public static void TryApply(Form form)
    {
        try
        {
            Type type = form.GetType();
            if (type.FullName != "G_Mouse_Macro.a") return;

            ReplaceLabel(type, form, "hp");
            ReplaceLabel(type, form, "hq");

            if (type.GetField("hW", Flags)?.GetValue(form) is Control[] pages)
            {
                foreach (Control page in pages)
                {
                    if (page == null) continue;
                    Walk(page);
                    RemoveLicenseCard(type, form, page);
                }
            }
        }
        catch
        {
            // cosmetic only: never block startup
        }
    }

    private static readonly ConditionalWeakTable<Control, object> InfoCleaned = new();

    /// <summary>
    /// Open source build: the Info page no longer shows the license status / Hardware ID card.
    /// The card holding the old license status label ("ho") is hidden and the remaining
    /// Help and About cards are moved up to fill the space.
    /// </summary>
    private static void RemoveLicenseCard(Type formType, Form form, Control page)
    {
        try
        {
            if (InfoCleaned.TryGetValue(page, out _)) return;
            if (formType.GetField("ho", Flags)?.GetValue(form) is not Label status) return;
            Control? card = status.Parent;
            if (card == null || card.Parent != page) return;

            var others = page.Controls.Cast<Control>()
                .Where(c => !ReferenceEquals(c, card) && c.GetType().Name == "CardPanel")
                .OrderBy(c => c.Top)
                .ToList();
            if (others.Count == 0) return;

            card.Visible = false;

            // The Help card had two buttons: "Laporkan bug / miss" and "Panduan hotkey".
            // Open source build: remove the bug report button and left-align the guide button.
            try
            {
                Control help = others[0];
                var buttons = help.Controls.Cast<Control>()
                    .Where(c => c.GetType().Name == "FlatButton")
                    .OrderBy(c => c.Left)
                    .ToList();
                if (buttons.Count >= 2)
                {
                    int left = buttons[0].Left;
                    buttons[0].Visible = false;
                    buttons[1].Left = left;
                }
            }
            catch
            {
                // keep the buttons when cleanup is not possible
            }

            void Reflow()
            {
                int y = 0;
                int width = page.ClientSize.Width;
                foreach (Control other in others)
                {
                    if (other.Width != width) other.Width = width;
                    other.Top = y;
                    y = other.Bottom + 20;
                }
            }

            // Run after the original layout delegate (which still positions the hidden card).
            page.Resize += (_, _) =>
            {
                try { Reflow(); } catch { }
            };
            Reflow();
            InfoCleaned.Add(page, new object());
        }
        catch
        {
            // keep the original Info page when cleanup is not possible
        }
    }

    private static void ReplaceLabel(Type formType, Form form, string fieldName)
    {
        try
        {
            FieldInfo? field = formType.GetField(fieldName, Flags);
            if (field?.GetValue(form) is not Label old || old.Parent == null) return;
            if (old is SelectionTile) return;

            var tile = new SelectionTile
            {
                Bounds = old.Bounds,
                Text = old.Text,
                Font = old.Font,
                ForeColor = old.ForeColor,
                Visible = old.Visible,
                Anchor = old.Anchor,
                Parent = old.Parent
            };
            field.SetValue(form, tile);
            old.Parent.Controls.Remove(old);
            old.Dispose();
            tile.Invalidate();
        }
        catch
        {
            // keep the original label when replacement is not possible
        }
    }

    private static void Walk(Control parent)
    {
        foreach (Control child in parent.Controls.Cast<Control>().ToArray())
        {
            try
            {
                if (child is TextBox tb) TryFrame(tb);
                if (child.HasChildren) Walk(child);
            }
            catch
            {
                // ignore a single control
            }
        }
    }

    private static void TryFrame(TextBox tb)
    {
        if (tb.Multiline || tb.BorderStyle != BorderStyle.FixedSingle || tb.Parent == null) return;
        if (tb.Parent is FieldFrame) return;
        string parentType = tb.Parent.GetType().Name;
        if (parentType == "BlockRow") return; // gradient rows paint their own background
        _ = new FieldFrame(tb);
    }
}

/// <summary>Rounded onyx tile with an amber accent bar that displays the active macro.</summary>
internal sealed class SelectionTile : Label
{
    private static readonly Color FillTop = Color.FromArgb(34, 34, 43);
    private static readonly Color FillBottom = Color.FromArgb(25, 25, 32);
    private static readonly Color BorderColor = Color.FromArgb(55, 55, 68);

    public SelectionTile()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        TabStop = false;
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        pevent.Graphics.Clear(Skin.ParentBg(this));
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Skin.ParentBg(this));
            int w = Width, h = Height;
            if (w < 2 || h < 2) return;
            var rect = new RectangleF(0.5f, 0.5f, w - 1f, h - 1f);
            using (GraphicsPath path = Skin.RoundRect(rect, 10f))
            {
                using (var fill = new LinearGradientBrush(new RectangleF(0.5f, 0.5f, w - 1f, h), FillTop, FillBottom, 90f))
                    g.FillPath(fill, path);
                using (var pen = new Pen(BorderColor, 1f)) g.DrawPath(pen, path);
            }
            float barH = Math.Max(10f, h * 0.5f);
            using (GraphicsPath bar = Skin.RoundRect(new RectangleF(11f, (h - barH) / 2f, 4f, barH), 2f))
            using (var brush = new SolidBrush(Skin.Amber))
                g.FillPath(brush, bar);

            Color fore = Enabled ? ForeColor : Skin.TextMuted;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(25, 0, w - 35, h), fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        catch
        {
            try { g.Clear(Skin.ParentBg(this)); } catch { }
        }
    }
}

/// <summary>Rounded frame drawn behind a borderless text box; follows the box's bounds.</summary>
internal sealed class FieldFrame : Control
{
    private readonly TextBox _box;
    private const int Pad = 3;

    public FieldFrame(TextBox box)
    {
        _box = box;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        box.Parent!.Controls.Add(this);
        Sync();
        SendToBack();

        box.BorderStyle = BorderStyle.None;
        box.BackColor = Skin.Field;
        box.LocationChanged += (_, _) => Sync();
        box.SizeChanged += (_, _) => Sync();
        box.VisibleChanged += (_, _) => Visible = box.Visible;
        box.Enter += (_, _) => Invalidate();
        box.Leave += (_, _) => Invalidate();
        Visible = box.Visible;
    }

    private void Sync()
    {
        try
        {
            Bounds = new Rectangle(_box.Left - Pad, _box.Top - Pad, _box.Width + Pad * 2, _box.Height + Pad * 2);
            Invalidate();
        }
        catch
        {
            // box may already be disposed
        }
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        pevent.Graphics.Clear(Skin.ParentBg(this));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Skin.ParentBg(this));
            int w = Width, h = Height;
            if (w < 4 || h < 4) return;
            float radius = Math.Min(10f, h / 2f - 0.5f);
            var rect = new RectangleF(0.5f, 0.5f, w - 1f, h - 1f);
            using GraphicsPath path = Skin.RoundRect(rect, radius);
            using (var fill = new SolidBrush(Skin.Field)) g.FillPath(fill, path);
            Color border = _box.Focused ? Skin.Amber : Skin.Border;
            using (var pen = new Pen(border, 1f)) g.DrawPath(pen, path);
        }
        catch
        {
            try { g.Clear(Skin.ParentBg(this)); } catch { }
        }
    }
}
