using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OnyxAim.License;

/// <summary>
/// OnyxAim is free and open source: there is no activation key and no hardware binding.
/// <see cref="Boot"/> replaces the old startup gate; it only starts the cosmetic
/// customisations (dark title bars, top command deck, control skin).
/// </summary>
public static class Gate
{
    /// <summary>Unix seconds when the active license expires (unused in open source build).</summary>
    public static long ExpiryUnix { get; private set; } = long.MaxValue;

    /// <summary>Short plan name used by the original app's internal status field.</summary>
    public static string PlanLabel { get; private set; } = "OPEN SOURCE";

    /// <summary>Human-readable status text (the original license card is hidden).</summary>
    public static string StatusText { get; private set; } = "Gratis & Open Source \u2022 Tanpa Lisensi";

    /// <summary>Called from the patched startup method. Never blocks and never asks for a key.</summary>
    public static void Boot()
    {
        ExpiryUnix = long.MaxValue;
        PlanLabel = "OPEN SOURCE";
        StatusText = "Gratis & Open Source \u2022 Tanpa Lisensi";
        ScheduleDarkTitleBars();
    }

    private static System.Windows.Forms.Timer? _titleBarTimer;
    private static int _titleBarTicks;

    /// <summary>
    /// The original main window uses the native title bar. Switch every open form to the
    /// dark caption so the window frame matches the onyx theme, and apply the layout/skin.
    /// </summary>
    private static void ScheduleDarkTitleBars()
    {
        if (_titleBarTimer != null) return;
        _titleBarTicks = 0;
        _titleBarTimer = new System.Windows.Forms.Timer { Interval = 200 };
        _titleBarTimer.Tick += (_, _) =>
        {
            _titleBarTicks++;
            try
            {
                foreach (Form form in Application.OpenForms)
                {
                    if (form != null && form.IsHandleCreated)
                    {
                        LayoutCustomizer.TryApply(form);
                        ApplyDarkTitleBar(form.Handle);
                    }
                }
                if (_titleBarTicks >= 15)
                {
                    _titleBarTimer!.Stop();
                    _titleBarTimer.Dispose();
                    _titleBarTimer = null;
                }
            }
            catch
            {
                _titleBarTimer?.Stop();
                _titleBarTimer?.Dispose();
                _titleBarTimer = null;
            }
        };
        _titleBarTimer.Start();
    }

    private static void ApplyDarkTitleBar(IntPtr handle)
    {
        int dark = 1;
        DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
        int caption = 0x00080606; // COLORREF for #060608 (R=06, G=06, B=08)
        DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
