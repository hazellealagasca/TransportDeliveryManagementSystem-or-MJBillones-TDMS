using System.Data;
using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;
using MainFormT = Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.MainForm;

namespace TDMS.Verify;

/// <summary>
/// Dec 3: the sidebar hover menus use the sidebar's colours, "Completed trips" is no longer in the Operations menu, and every export
/// button / menu item is disabled while its table has no rows (the "no tabular data" pop-up can no longer be reached).
/// </summary>
public static partial class Checks
{
    private const BindingFlags FeAny = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private static void FeRaise(Control c, string method) => typeof(Control).GetMethod(method, FeAny)!.Invoke(c, new object[] { EventArgs.Empty });

    private static void FeDb() { if (FromCopy() == null) Fresh(); else { MJdatabase.InitializeDatabase(); MJdatabase.RunOneTimeMigrations(); } }

    private static MainFormT FeOpenMain()
    {
        var main = new MainFormT(SessionContext.ActiveUser!);
        main.WindowState = FormWindowState.Normal; main.StartPosition = FormStartPosition.Manual; main.Location = new Point(-4000, -4000);
        main.ShowInTaskbar = false; main.Opacity = 0; main.Show(); Pump(1500);
        return main;
    }

    /// <summary>Hovers a sidebar hub button and returns the flyout panel.</summary>
    private static Panel FeShowFlyout(MainFormT main, string buttonField)
    {
        var btn = (Button)typeof(MainFormT).GetField(buttonField, FeAny)!.GetValue(main)!;
        var fly = (Panel)typeof(MainFormT).GetField("pnlNavFlyout", FeAny)!.GetValue(main)!;
        for (int attempt = 0; attempt < 4; attempt++) { FeRaise(btn, "OnMouseEnter"); Pump(60); if (fly.Visible) break; Pump(300); }
        return (Panel)typeof(MainFormT).GetField("pnlNavFlyout", FeAny)!.GetValue(main)!;
    }

    private static IEnumerable<Button> FeItems(Panel fly) => fly.Controls.Cast<Control>().SelectMany(c => c.Controls.Cast<Control>()).OfType<Button>();

    [Check]
    public static string NavFlyout_Operations_HasNoCompletedTrips() => RunOnSta(() =>
    {
        FeDb(); SignInAsAdmin();
        using var boxes = new BoxCloser(GetCurrentThreadId());
        var main = FeOpenMain();
        try
        {
            var fly = FeShowFlyout(main, "btnNavOperations");
            var texts = FeItems(fly).Select(b => b.Text).ToList();
            if (!fly.Visible || texts.Count == 0) return "the Operations flyout did not open";
            if (texts.Any(t => t.Contains("Completed", StringComparison.OrdinalIgnoreCase))) return "Operations flyout still lists: " + string.Join(" | ", texts);
            return "";
        }
        finally { main.Close(); main.Dispose(); }
    });

    private static string FeColourProblems(MainFormT main, string tag, bool mayBeWhite = false)
    {
        var bad = new List<string>();
        var side = (Panel)typeof(MainFormT).GetField("panelSidebar", FeAny)!.GetValue(main)!;
        foreach (var field in new[] { "btnNavOperations", "btnNavResources", "btnNavFinance", "btnNavMasterData" })
        {
            var fly = FeShowFlyout(main, field);
            if (!fly.Visible) { bad.Add($"{tag} {field}: flyout not shown (button visible={((Button)typeof(MainFormT).GetField(field, FeAny)!.GetValue(main)!).Visible})"); continue; }
            if (fly.BackColor.ToArgb() != AppTheme.Sidebar.ToArgb()) bad.Add($"{tag} {field}: menu fill {Hex(fly.BackColor)}, sidebar {Hex(AppTheme.Sidebar)}");
            if (!mayBeWhite && fly.BackColor.ToArgb() == Color.White.ToArgb()) bad.Add($"{tag} {field}: menu is white");
            var items = FeItems(fly).ToList();
            foreach (var b in items)
            {
                if (b.ForeColor.ToArgb() != AppTheme.SidebarText.ToArgb()) bad.Add($"{tag} {field} '{b.Text}': text {Hex(b.ForeColor)}, want {Hex(AppTheme.SidebarText)}");
                if (b.FlatAppearance.MouseOverBackColor.ToArgb() != AppTheme.SidebarHover.ToArgb()) bad.Add($"{tag} {field} '{b.Text}': hover fill {Hex(b.FlatAppearance.MouseOverBackColor)}, want {Hex(AppTheme.SidebarHover)}");
            }
            var title = fly.Controls.Cast<Control>().SelectMany(c => c.Controls.Cast<Control>()).OfType<Label>().FirstOrDefault();
            if (title == null || title.ForeColor.ToArgb() != AppTheme.SidebarTextMuted.ToArgb()) bad.Add($"{tag} {field}: title colour {(title == null ? "(no title)" : Hex(title.ForeColor))}, want {Hex(AppTheme.SidebarTextMuted)}");
            if (items.Count > 0) { var first = items[0]; FeRaise(first, "OnGotFocus"); if (first.BackColor.ToArgb() != AppTheme.SidebarHover.ToArgb()) bad.Add($"{tag} {field}: focused item fill {Hex(first.BackColor)}"); FeRaise(first, "OnLostFocus"); }
            FeRaise((Button)typeof(MainFormT).GetField(field, FeAny)!.GetValue(main)!, "OnMouseLeave"); Pump(450);
        }
        return string.Join("; ", bad);
    }

    [Check]
    public static string NavFlyout_MatchesSidebarColour() => RunOnSta(() =>
    {
        FeDb(); SignInAsAdmin();
        var accent0 = ThemeManager.AccentColor; var side0 = ThemeManager.Sidebar; var mode0 = ThemeManager.Mode;
        using var boxes = new BoxCloser(GetCurrentThreadId());
        var main = FeOpenMain();
        try
        {
            ThemeManager.Apply(ThemeMode.Light, accent0, SidebarStyle.Charcoal, persist: false, quiet: true); Pump(300);
            string a = FeColourProblems(main, "Charcoal");
            ThemeManager.Apply(ThemeMode.Dark, accent0, SidebarStyle.Charcoal, persist: false, quiet: true); Pump(300);
            string b = FeColourProblems(main, "Dark");
            ThemeManager.Apply(ThemeMode.Light, accent0, SidebarStyle.Light, persist: false, quiet: true); Pump(300);
            string c = FeColourProblems(main, "LightSidebar", true);
            return string.Join("; ", new[] { a, b, c }.Where(x => x.Length > 0));
        }
        finally { ThemeManager.Apply(mode0, accent0, side0, persist: false, quiet: true); main.Close(); main.Dispose(); }
    });

    // ---------------------------------------------------------------- export enabled only with rows
    private static IEnumerable<ContextMenuStrip> FeMenus(Control root)
    {
        var key = (typeof(Control).GetField("s_clickEvent", BindingFlags.NonPublic | BindingFlags.Static) ?? typeof(Control).GetField("EventClick", BindingFlags.NonPublic | BindingFlags.Static))!.GetValue(null)!;
        var evProp = typeof(System.ComponentModel.Component).GetProperty("Events", FeAny)!;
        foreach (var b in FeAll(root).OfType<Button>())
        {
            var list = (System.ComponentModel.EventHandlerList)evProp.GetValue(b)!;
            if (list[key] is not Delegate d) continue;
            foreach (var h in d.GetInvocationList())
                if (h.Target != null)
                    foreach (var f in h.Target.GetType().GetFields(FeAny))
                        if (f.GetValue(h.Target) is ContextMenuStrip m) yield return m;
        }
    }
    private static IEnumerable<Control> FeAll(Control c) { yield return c; foreach (Control k in c.Controls) foreach (var x in FeAll(k)) yield return x; }

    private static IEnumerable<ToolStripItem> FeExportMenuItems(Control view) =>
        FeMenus(view).SelectMany(m => m.Items.Cast<ToolStripItem>()).Where(i => i.Text != null && i.Text.Contains("Export", StringComparison.OrdinalIgnoreCase));

    private static string FeExportOn(Func<Control> make, string gridField, Func<Control, IEnumerable<ToolStripItem>>? extra = null)
    {
        Fresh(); SignInAsAdmin();
        return RunOnSta(() =>
        {
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var view = make();
            var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ClientSize = new Size(1500, 800), FormBorderStyle = FormBorderStyle.None, Opacity = 0 };
            try
            {
                view.Dock = DockStyle.Fill; host.Controls.Add(view); host.Show(); Pump(1500);
                var grid = (DataGridView)view.GetType().GetField(gridField, FeAny)!.GetValue(view)!;
                var buttons = FeAll(view).OfType<Button>().Where(b => b.Text.Contains("Export", StringComparison.OrdinalIgnoreCase)).ToList();
                var items = FeExportMenuItems(view).ToList();
                if (extra != null) items.AddRange(extra(view));
                if (buttons.Count + items.Count == 0) return $"{view.GetType().Name}: no export button or menu item found";
                var bad = new List<string>();
                // empty table
                if (grid.Rows.Count != 0) { try { grid.DataSource = null; } catch { } grid.Rows.Clear(); }
                Pump(200);
                foreach (var m in FeMenus(view)) FeOpening(m);
                foreach (var b in buttons) if (b.Enabled) bad.Add($"'{b.Text}' enabled with 0 rows");
                foreach (var i in items) if (i.Enabled) bad.Add($"'{i.Text}' enabled with 0 rows");
                // add a row
                if (grid.Columns.Count == 0) grid.Columns.Add("c", "C");
                if (grid.DataSource == null) grid.Rows.Add(); else { var dt = new DataTable(); dt.Columns.Add("c"); dt.Rows.Add("x"); grid.DataSource = dt; }
                Pump(200);
                if (grid.Rows.Count == 0) return $"{view.GetType().Name}: could not add a test row";
                foreach (var m in FeMenus(view)) FeOpening(m);
                foreach (var b in buttons) if (!b.Enabled) bad.Add($"'{b.Text}' still disabled with rows");
                foreach (var i in items) if (!i.Enabled) bad.Add($"'{i.Text}' still disabled with rows");
                return bad.Count == 0 ? "" : $"{view.GetType().Name}: " + string.Join("; ", bad);
            }
            finally { host.Close(); host.Dispose(); }
        });
    }
    private static void FeOpening(ToolStripDropDown m) =>
        typeof(ToolStripDropDown).GetMethod("OnOpening", FeAny)!.Invoke(m, new object[] { new System.ComponentModel.CancelEventArgs() });

    [Check] public static string Export_DisabledWhenEmpty_EnabledWithRows_Statements() => FeExportOn(() => new StatementOfAccountView(), "gridSoa");
    [Check] public static string Export_DisabledWhenEmpty_EnabledWithRows_Dispatch() => FeExportOn(() => new DispatchManagementView(), "gridDispatch", v =>
    {
        var m = new ContextMenuStrip();
        v.GetType().GetMethod("BuildMultiMenu", FeAny)!.Invoke(v, new object[] { m, new List<Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models.Delivery> { new() } });
        return m.Items.Cast<ToolStripItem>().OfType<ToolStripMenuItem>().SelectMany(i => i.DropDownItems.Cast<ToolStripItem>()).Where(i => (i.Text ?? "").StartsWith("To "));
    });
    [Check] public static string Export_DisabledWhenEmpty_EnabledWithRows_Crew() => FeExportOn(() => new CrewManagementView(), "gridCrew");
    [Check] public static string Export_DisabledWhenEmpty_EnabledWithRows_DeliveryRoutes() => FeExportOn(() => new DeliveryRoutesView(), "gridRoutes");

    [Check]
    public static string Export_EmptyGrid_NoPopup() => RunOnSta(() =>
    {
        using var boxes = new BoxCloser(GetCurrentThreadId());
        using var grid = new DataGridView();
        grid.Columns.Add("c", "C");
        bool csv = DataExportHelper.ExportToCsv(grid, "x", "x");
        bool xml = DataExportHelper.ExportToExcelXml(grid, "x", "x");
        Pump(1200);
        List<string> seen; lock (boxes.Boxes) seen = boxes.Boxes.ToList();
        if (csv || xml) return "an empty grid exported";
        return seen.Count == 0 ? "" : "a dialog appeared: " + string.Join(" | ", seen);
    });

    // ---------------------------------------------------------------- a secondary button that becomes primary stays primary
    [Check]
    public static string SecondaryButtons_SwitchToPrimary_HoverKeepsPrimary() => RunOnSta(() =>
    {
        Fresh(); SignInAsAdmin();
        using var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), Opacity = 0 };
        var b = new Button { Text = "Completed", Size = new Size(120, 36) };
        form.Controls.Add(b); form.Show(); Pump(200);
        UIThemeHelper.SetButtonRole(b, "secondary");
        UIThemeHelper.SetButtonRole(b, "primary");
        var bad = new List<string>();
        void Check(string when)
        {
            if (b.BackColor.ToArgb() != AppTheme.Accent.ToArgb()) bad.Add($"{when}: fill {Hex(b.BackColor)}, want accent {Hex(AppTheme.Accent)}");
            if (b.FlatAppearance.BorderSize == 2) bad.Add($"{when}: still has the 2 px secondary border");
            if (b.FlatAppearance.MouseOverBackColor.ToArgb() != AppTheme.AccentHover.ToArgb()) bad.Add($"{when}: hover fill {Hex(b.FlatAppearance.MouseOverBackColor)}, want {Hex(AppTheme.AccentHover)}");
            if (b.ForeColor.ToArgb() != AppTheme.OnAccent.ToArgb()) bad.Add($"{when}: text {Hex(b.ForeColor)}");
        }
        Check("after switch");
        FeRaise(b, "OnMouseEnter"); Check("hover");
        FeRaise(b, "OnGotFocus"); Check("focus");
        FeRaise(b, "OnEnter"); Check("enter");
        FeRaise(b, "OnMouseLeave"); FeRaise(b, "OnLostFocus"); Check("after leave");
        // and back to secondary still works
        UIThemeHelper.SetButtonRole(b, "secondary");
        if (b.FlatAppearance.BorderSize != 2) bad.Add("secondary again: border not 2 px");
        form.Close();
        return string.Join("; ", bad);
    });
}
