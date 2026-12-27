using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace OnyxAim.License;

/// <summary>
/// Replaces the original left sidebar with an OnyxAim top command deck.
/// Runs once on the real main form using the controls the original app already created,
/// so every page, hotkey, timer and hidden feature keeps working unchanged.
/// </summary>
internal static class LayoutCustomizer
{
    private static readonly ConditionalWeakTable<Form, object> Applied = new();

    public static void TryApply(Form form)
    {
        if (Applied.TryGetValue(form, out _)) return;
        try
        {
            Type type = form.GetType();
            if (type.FullName != "G_Mouse_Macro.a") return;

            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            Control[]? nav = type.GetField("hV", Flags)?.GetValue(form) as Control[];
            Control[]? pages = type.GetField("hW", Flags)?.GetValue(form) as Control[];
            Label? pageTitle = type.GetField("hX", Flags)?.GetValue(form) as Label;
            Label? pageSubtitle = type.GetField("hY", Flags)?.GetValue(form) as Label;
            if (nav == null || pages == null || nav.Length != 10 || nav[0] == null || pages.Length == 0 || pages[0] == null) return;
            Control? side = nav[0].Parent;
            Control? pageHost = pages[0].Parent;
            if (side == null || pageHost == null) return;

            float scale = Math.Max(1f, form.DeviceDpi / 96f);
            int S(float value) => (int)Math.Round(value * scale);

            // Hide the old large page header; the active tab plus the card headings are enough.
            if (pageTitle?.Parent != null) pageTitle.Parent.Visible = false;
            pageHost.Padding = new Padding(S(32), S(4), S(32), S(24));

            // Convert the left sidebar into a top command deck.
            side.SuspendLayout();
            side.Dock = DockStyle.Top;
            side.Height = S(100);
            side.Padding = Padding.Empty;
            side.BackColor = Color.FromArgb(11, 11, 14);

            var sectionLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "UTAMA", "SISTEM" };
            foreach (Control child in side.Controls.Cast<Control>().ToArray())
            {
                string typeName = child.GetType().Name;
                if (typeName.Contains("BrandLogo", StringComparison.Ordinal))
                {
                    child.Bounds = new Rectangle(S(20), S(24), S(40), S(40));
                    continue;
                }
                if (child is Label label)
                {
                    string text = label.Text ?? "";
                    if (sectionLabels.Contains(text.Trim()))
                    {
                        label.Visible = false;
                    }
                    else if (text == "OnyxAim")
                    {
                        label.Location = new Point(S(68), S(18));
                    }
                    else if (text.StartsWith("Precision Macro", StringComparison.OrdinalIgnoreCase))
                    {
                        label.Location = new Point(S(69), S(41));
                    }
                    else if (text.StartsWith("v1.0.0", StringComparison.OrdinalIgnoreCase))
                    {
                        label.Location = new Point(S(22), S(72));
                    }
                    continue;
                }
                if (child is Panel panel && panel.Width <= S(4))
                {
                    // The old vertical divider becomes the bottom accent line of the deck.
                    panel.Dock = DockStyle.Bottom;
                    panel.Height = Math.Max(1, S(1));
                }
            }

            const int Columns = 5;
            const int GapX = 6;
            const int GapY = 8;
            const int Top = 10;
            const int Height = 36;
            const int Left = 176;
            const int Right = 16;

            void Arrange()
            {
                int available = Math.Max(600, side.ClientSize.Width - S(Left) - S(Right));
                int gapX = S(GapX);
                int width = (available - gapX * (Columns - 1)) / Columns;
                int[] order = { 0, 1, 9, 2, 3, 4, 5, 6, 7, 8 }; // main pages, then system pages
                for (int i = 0; i < order.Length; i++)
                {
                    int row = i / Columns;
                    int col = i % Columns;
                    nav[order[i]].Bounds = new Rectangle(S(Left) + col * (width + gapX), S(Top) + row * (S(Height) + S(GapY)), width, S(Height));
                }
            }

            side.Resize -= OnSideResize;
            side.Resize += OnSideResize;
            void OnSideResize(object? sender, EventArgs e) => Arrange();

            Arrange();
            side.ResumeLayout(true);
            pageHost.PerformLayout();
            form.PerformLayout();
            Applied.Add(form, new object());
            form.Invalidate(true);
            ControlSkin.TryApply(form);
        }
        catch
        {
            // Never let a cosmetic layout issue block activation or startup.
        }
    }
}
