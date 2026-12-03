using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;

namespace TDMS.Verify;

/// <summary>
/// Dec 3: every button reads at 12 pt (UITheme.ButtonFontSize) at 100 % display size, and 12 pt x the zoom factor at other sizes.
/// Opens the same screens as ZoomNoClipping (hubs and their tabs, settings, the new-record forms) and checks every visible Button:
/// its font size is 12 x zoom (+/- 0.1) and its one-line text fits inside its client area (no clipping), at 100 % and at A+ (150 %).
/// </summary>
public static partial class Checks
{
    private static int bf12Seen;
    private static Func<Control, string, IEnumerable<string>> Bf12Scanner() => (root, screen) =>
    {
        var found = new List<string>();
        float want0 = UITheme.ButtonFontSize * UiZoom.Factor;
        bool mainWindow = root is Form && root.GetType().Name == "MainForm";
        void Walk(Control c)
        {
            if (!c.Visible || c.Width < 4 || c.Height < 4) return;
            if (c is Button b && b.Text.Length > 0 && b.Visible)
            {
                float want = want0;
                if (mainWindow) { bool inContent = false; for (Control? a = b.Parent; a != null; a = a.Parent) if (a.Name == "panelMainContent") { inContent = true; break; } if (!inContent) want = UITheme.ButtonFontSize; }
                bf12Seen++;
                string name = (string.IsNullOrEmpty(b.Parent?.Name) ? b.Parent?.GetType().Name : b.Parent!.Name) + "/" + (string.IsNullOrEmpty(b.Name) ? "(button)" : b.Name);
                string txt = b.Text.Length > 24 ? b.Text.Substring(0, 24) + "…" : b.Text;
                if (Math.Abs(b.Font.SizeInPoints - want) > 0.1f)
                    found.Add($"{screen} › {name} '{txt}': font {b.Font.SizeInPoints:0.##} pt, want {want:0.##}");
                else
                {
                    // one line of text must fit the client area (the image, when there is one, takes room too)
                    var sz = TextRenderer.MeasureText(b.Text.Replace("\r", ""), b.Font, new Size(int.MaxValue, 0), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                    int availW = b.ClientSize.Width - b.Padding.Horizontal - (b.Image != null ? b.Image.Width + 6 : 0), availH = b.ClientSize.Height - b.Padding.Vertical;
                    bool oneLine = !b.Text.Contains('\n');
                    if (oneLine && sz.Width > availW) found.Add($"{screen} › {name} '{txt}': text clipped, needs {sz.Width} px wide, has {availW}");
                    if (sz.Height > availH) found.Add($"{screen} › {name} '{txt}': text clipped, needs {sz.Height} px high, has {availH}");
                }
            }
            if (c is DataGridView or ComboBox or NumericUpDown or TextBoxBase or ScrollBar) return;
            foreach (Control k in c.Controls) Walk(k);
        }
        foreach (Control k in root.Controls) Walk(k);
        return found;
    };

    private static string Bf12(Func<float, string> screens, float zoom, int minButtons = 8)
    {
        znExtra = Bf12Scanner(); znOnlyExtra = true;
        bf12Seen = 0;
        try { string r = screens(zoom); return bf12Seen < minButtons ? r + $"\n     sanity: the scan only saw {bf12Seen} buttons (it cannot see the bug)" : r; } finally { znExtra = null; znOnlyExtra = false; }
    }

    [Check] public static string ButtonFont12_Dashboard_100() => Bf12(ZnDashboard, 1f, 3);
    [Check] public static string ButtonFont12_Operations_100() => Bf12(ZnOperations, 1f);
    [Check] public static string ButtonFont12_Payments_100() => Bf12(ZnPayments, 1f);
    [Check] public static string ButtonFont12_Resources_100() => Bf12(ZnResources, 1f);
    [Check] public static string ButtonFont12_Settings_100() => Bf12(ZnSettings, 1f);
    [Check] public static string ButtonFont12_Forms_100() => Bf12(ZnForms, 1f);

    [Check] public static string ButtonFont12_Dashboard_150() => Bf12(ZnDashboard, 1.5f, 3);
    [Check] public static string ButtonFont12_Operations_150() => Bf12(ZnOperations, 1.5f);
    [Check] public static string ButtonFont12_Payments_150() => Bf12(ZnPayments, 1.5f);
    [Check] public static string ButtonFont12_Resources_150() => Bf12(ZnResources, 1.5f);
    [Check] public static string ButtonFont12_Settings_150() => Bf12(ZnSettings, 1.5f);
    [Check] public static string ButtonFont12_Forms_150() => Bf12(ZnForms, 1.5f);

    /// <summary>The main window itself (sidebar, header, status bar): the same font / no-clipping rules for its buttons.</summary>
    private static string Bf12Main(float zoom)
    {
        string? db = FromCopy();
        if (db == null) Fresh(); else { Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database.MJdatabase.InitializeDatabase(); Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database.MJdatabase.RunOneTimeMigrations(); }
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            UiZoom.PersistToDisk = false;
            using var boxes = new BoxCloser(GetCurrentThreadId());
            Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.MainForm? main = null;
            try
            {
                UiZoom.Set(zoom);
                main = new Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.MainForm(SessionContext.ActiveUser!);
                main.WindowState = FormWindowState.Normal; main.StartPosition = FormStartPosition.Manual; main.Location = new Point(-5000, -5000);
                main.Size = new Size(1830, 930); main.ShowInTaskbar = false; main.Opacity = 0; main.Show(); Pump(1800);
                bf12Seen = 0;
                var found = Bf12Scanner()(main, "Main window").Distinct().ToList();
                if (bf12Seen < 4) found.Add($"sanity: the scan only saw {bf12Seen} buttons (it cannot see the bug)");
                return found.Count == 0 ? "" : "\n     " + string.Join("\n     ", found);
            }
            finally { try { main?.Hide(); main?.Dispose(); } catch { } UiZoom.Set(1f); UiZoom.PersistToDisk = true; }
        });
    }
    [Check] public static string ButtonFont12_MainWindow_100() => Bf12Main(1f);
    [Check] public static string ButtonFont12_MainWindow_150() => Bf12Main(1.5f);
}
