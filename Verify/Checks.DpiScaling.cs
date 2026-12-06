using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Forms;
using MainFormD = Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.MainForm;

namespace TDMS.Verify;

/// <summary>
/// Windows display scaling 100 / 125 / 150 / 175 % on a 1366 x 768 screen. The real main window (sidebar, top bar, page) is sized to the scaled working area
/// and every main page, hub tab, full-page form and main dialog is opened in it. Fails on clipped text, cut column headers, clipped buttons, controls outside
/// their parent or the screen, overlapping controls, and a sidebar / top bar / bottom action bar that is hidden.
/// The scaling is simulated on top of this PC's own: UiZoom.SimScale multiplies every size the zoom computes and the shell's own sizes.
/// DpiScale_SmallScreen_*: the same on a 1366 x 768 PHYSICAL screen at 150 / 175 %, where the window can not hold the page at the chosen size and
/// lowers its own zoom (shrink to fit).
/// </summary>
public static partial class Checks
{
    private const BindingFlags DpF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private sealed class DpiCtx
    {
        public MainFormD Main = null!;
        public readonly List<string> Issues = new();
        public readonly List<string> Notes = new();
        public Rectangle WorkArea;
        public readonly List<Form> Dialogs = new();

        public MainFormD NewMain()
        {
            CloseMain();
            var m = new MainFormD(SessionContext.ActiveUser!);
            m.WindowState = FormWindowState.Normal; m.StartPosition = FormStartPosition.Manual;
            m.Location = WorkArea.Location; m.ShowInTaskbar = false; m.Opacity = 0; m.Show();
            Pump(800);
            m.Bounds = WorkArea;   // after the window exists: the sizes it was built with are already scaled
            Pump(1800);
            Main = m;
            return m;
        }
        public void CloseMain() { CloseDialogs(); if (Main != null) { try { Main.Hide(); Main.Dispose(); } catch { } Main = null!; } }
        public void CloseDialogs() { foreach (var d in Dialogs.ToList()) { try { d.Close(); d.Dispose(); } catch { } } Dialogs.Clear(); }

        public T? Field<T>(string name) where T : class => typeof(MainFormD).GetField(name, DpF)?.GetValue(Main) as T;
        public void Nav(string handler) { typeof(MainFormD).GetMethod(handler, DpF)!.Invoke(Main, new object?[] { Main, EventArgs.Empty }); Pump(1500); }
        public Control Page => Field<Panel>("panelMainContent")!.Controls[0];
        public static T? Find<T>(Control root) where T : Control
        {
            if (root is T t) return t;
            foreach (Control c in root.Controls) { var r = Find<T>(c); if (r != null) return r; }
            return null;
        }

        /// <summary>Waits for the shrink-to-fit pass, then scans the whole main window.</summary>
        public void Scan(string label)
        {
            Pump(900);
            for (int i = 0; i < 3; i++) Pump(300);
            Issues.AddRange(ShellIssues(label));
            Issues.AddRange(LayoutScan.All(Main, label));
            Notes.Add($"{label}: zoom {UiZoom.Effective:0.##}");
        }

        private IEnumerable<string> ShellIssues(string label)
        {
            var header = Field<Panel>("panelHeader"); var side = Field<Panel>("panelSidebar"); var content = Field<Panel>("panelMainContent");
            var client = Main.ClientRectangle;
            if (header == null || side == null || content == null) { yield return $"{label}: shell panels not found"; yield break; }
            if (Main.InFocusMode) yield break;   // the dispatch order form is a full-window form by design: it hides the menu and top bar until Back / Save
            if (!header.Visible || header.Height < 20 || header.Top < 0 || header.Bottom > client.Bottom || header.Right > client.Right + 1) yield return $"{label}: top bar hidden or off the window ({header.Bounds}, window {client.Size})";
            if (!side.Visible || side.Width < 20 || side.Bottom > client.Bottom + 1) yield return $"{label}: sidebar hidden or off the window ({side.Bounds}, window {client.Size})";
            if (content.Height < 120 || content.Width < 300) yield return $"{label}: page area squeezed to {content.Size}";
            if (content.Bottom > client.Bottom + 1 || content.Right > client.Right + 1) yield return $"{label}: page area runs out of the window ({content.Bounds}, window {client.Size})";
            foreach (Control k in header.Controls)
                if (k.Visible && (k.Right > header.ClientSize.Width + 1 || k.Bottom > header.ClientSize.Height + 1)) yield return $"{label}: top bar item '{k.Name}' is cut off ({k.Bounds}, bar {header.ClientSize})";
            var b = Main.Bounds;
            if (b.Right > WorkArea.Right + 2 || b.Bottom > WorkArea.Bottom + 2) yield return $"{label}: window {b} is bigger than the working area {WorkArea}";
        }

        /// <summary>A dialog / window: inside the working area, and everything in it fits.</summary>
        public void ScanDialog(string label, Form d)
        {
            Pump(1200);
            var b = d.Bounds;
            if (b.Left < WorkArea.Left - 2 || b.Top < WorkArea.Top - 2 || b.Right > WorkArea.Right + 2 || b.Bottom > WorkArea.Bottom + 2)
                Issues.Add($"{label}: window {b} is not inside the working area {WorkArea}");
            Issues.AddRange(LayoutScan.All(d, label));
        }
    }

    private static string DpiGroup(float scale, bool physicalSmall, Action<DpiCtx> body)
    {
        FeDb();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            UiZoom.PersistToDisk = false;
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var ctx = new DpiCtx();
            try
            {
                UiZoom.Set(1f); UiZoom.SetFitLimit(float.MaxValue);
                float sys; using (var probe = new Form()) sys = probe.DeviceDpi / 96f;
                UiZoom.SimScale = scale / sys;
                int w = physicalSmall ? 1366 : (int)Math.Round(1366 * scale), h = physicalSmall ? 728 : (int)Math.Round(728 * scale);
                ctx.WorkArea = new Rectangle(-5000, -5000, w, h);
                UiZoom.WorkAreaOverride = ctx.WorkArea;
                ctx.NewMain();
                body(ctx);
            }
            catch (Exception ex) { ctx.Issues.Add("check crashed: " + (ex is TargetInvocationException t && t.InnerException != null ? t.InnerException.ToString() : ex.ToString())); }
            finally
            {
                ctx.CloseMain();
                UiZoom.SimScale = 1f; UiZoom.WorkAreaOverride = null; UiZoom.SetFitLimit(float.MaxValue); UiZoom.Set(1f); UiZoom.PersistToDisk = true;
            }
            var lines = ctx.Issues.Distinct().ToList();
            if (lines.Count > 40) { int more = lines.Count - 40; lines = lines.Take(40).ToList(); lines.Add($"... and {more} more"); }
            if (lines.Count > 0 && Environment.GetEnvironmentVariable("TDMS_DPI_NOTES") == "1") lines.AddRange(ctx.Notes);
            return lines.Count == 0 ? "" : "\n     " + string.Join("\n     ", lines);
        });
    }

    // ------------------------------------------------------------------ pages and hub tabs
    private static void DpiPages(DpiCtx c)
    {
        c.Nav("btnNavDashboard_Click"); c.Scan("Dashboard");
        void Hub<T>(string label, string nav, string[] keys) where T : Control
        {
            c.Nav(nav);
            var hub = (T)c.Page;
            var select = typeof(T).GetMethod("SelectTab", DpF)!;
            foreach (var k in keys)
            {
                try { select.Invoke(hub, new object[] { k }); } catch (Exception ex) { c.Issues.Add($"{label} > {k}: could not open ({ex.GetType().Name}: {ex.Message})"); continue; }
                Pump(1200);
                c.Scan($"{label} > {k}");
            }
        }
        Hub<OperationsHubView>("Operations", "btnNavOperations_Click", new[] { "Dispatch", "TripReports", "History", "Incidents", "SpecialTrips" });
        Hub<FinanceHubView>("Payments", "btnNavFinance_Click", new[] { "StatementOfAccount", "Billing", "Collections", "History" });
        Hub<ResourcesHubView>("Resources", "btnNavResources_Click", new[] { "Trucks", "Crew", "CrewHistory", "IncidentLog" });
        Hub<MasterDataHubView>("MasterData", "btnNavMasterData_Click", new[] { "Clients", "Routes", "Archive", "History" });
        c.Nav("btnNavSettings_Click");
        var sv = c.Page as SettingsView;
        if (sv != null) foreach (var k in new[] { "Features", "Categories", "Users", "Reports", "Appearance", "Customization", "PrintLayouts", "AuditTrail", "Backup" })
            {
                try { sv.SelectTab(k); } catch (Exception ex) { c.Issues.Add($"Settings > {k}: could not open ({ex.GetType().Name})"); continue; }
                Pump(1000); c.Scan($"Settings > {k}");
            }
    }

    // ------------------------------------------------------------------ forms
    private static void DpiForms(DpiCtx c)
    {
        void Open<TView>(string label, string nav, string tab, Action<TView> open, int[]? steps = null) where TView : Control
        {
            c.NewMain();
            c.Nav(nav);
            var hub = c.Page;
            hub.GetType().GetMethod("SelectTab", DpF)!.Invoke(hub, new object[] { tab }); Pump(1300);
            var view = DpiCtx.Find<TView>(hub);
            if (view == null) { c.Issues.Add($"{label}: screen not found in {hub.GetType().Name}/{tab}"); return; }
            try { open(view); } catch (Exception ex) { c.Issues.Add($"{label}: could not open ({(ex is TargetInvocationException t && t.InnerException != null ? t.InnerException.Message : ex.Message)})"); return; }
            Pump(1200);
            if (steps == null) { c.Scan(label); return; }
            foreach (int s in steps)
            {
                view.GetType().GetMethod("GoToStep", DpF)?.Invoke(view, new object[] { s });
                Pump(900);
                c.Scan($"{label} step {s}");
            }
        }
        Open<DispatchManagementView>("New dispatch order", "btnNavOperations_Click", "Dispatch", v => v.OpenNewOrderForm(), new[] { 1, 2, 3 });
        Open<TripReportView>("New trip report", "btnNavOperations_Click", "TripReports", v => typeof(TripReportView).GetMethod("OpenNewTripReport", DpF)!.Invoke(v, null), new[] { 1, 2, 3 });
        Open<StatementOfAccountView>("New statement", "btnNavFinance_Click", "StatementOfAccount", v => typeof(StatementOfAccountView).GetMethod("OpenNewStatement", DpF)!.Invoke(v, null), new[] { 1, 2 });
        Open<BillingView>("New service invoice", "btnNavFinance_Click", "Billing", v => typeof(BillingView).GetMethod("OpenNewRecordForm", DpF)!.Invoke(v, null), new[] { 1, 2 });
        Open<CollectionView>("New collection receipt", "btnNavFinance_Click", "Collections", v => typeof(CollectionView).GetMethod("OpenNewRecordForm", DpF)!.Invoke(v, null), new[] { 1, 2 });
        Open<ClientManagementView>("New client", "btnNavMasterData_Click", "Clients", v => typeof(ClientManagementView).GetMethod("OpenNewClient", DpF)!.Invoke(v, null));
        Open<TruckManagementView>("New truck", "btnNavResources_Click", "Trucks", v => typeof(TruckManagementView).GetMethod("OpenNewRecordForm", DpF)!.Invoke(v, null));
        Open<CrewManagementView>("New crew member", "btnNavResources_Click", "Crew", v => typeof(CrewManagementView).GetMethod("OpenNewRecordForm", DpF)!.Invoke(v, null));
    }

    // ------------------------------------------------------------------ dialogs
    private static void DpiDialogs(DpiCtx c)
    {
        c.Nav("btnNavOperations_Click");
        var hub = (OperationsHubView)c.Page;
        hub.SelectTab("Dispatch"); Pump(1500);
        var del = MJdatabase.GetDeliveries().FirstOrDefault();
        if (del == null) c.Issues.Add("Dispatch details: the data has no order to open");
        else
        {
            bool old = DispatchDetailsDialog.ShowModeless; DispatchDetailsDialog.ShowModeless = true;
            try
            {
                DispatchDetailsDialog.ShowFor(c.Page, del);
                var d = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f is DispatchDetailsDialog);
                if (d == null) c.Issues.Add("Dispatch details: did not open"); else { c.Dialogs.Add(d); c.ScanDialog("Dispatch details", d); }
            }
            finally { DispatchDetailsDialog.ShowModeless = old; c.CloseDialogs(); }
        }
        var truck = MJdatabase.GetTrucks().FirstOrDefault();
        if (truck == null) c.Issues.Add("Capacity check: the data has no truck");
        else
        {
            var res = CapacityValidator.Validate(truck, MJdatabase.CargoCold, 900, 0);
            var cap = new CapacityCheckDialog(res, MJdatabase.GetTrucks(), true);
            c.Dialogs.Add(cap); cap.Show(c.Main); c.ScanDialog("Capacity check", cap); c.CloseDialogs();
        }
        var can = new CancellationReasonDialog("Dispatch Order", "D-0001", "Sample client", 500m);
        c.Dialogs.Add(can); can.Show(c.Main); c.ScanDialog("Cancellation", can); c.CloseDialogs();
    }

    // ------------------------------------------------------------------ the checks
    [Check] public static string DpiScale_Pages_100() => DpiGroup(1.0f, false, DpiPages);
    [Check] public static string DpiScale_Pages_125() => DpiGroup(1.25f, false, DpiPages);
    [Check] public static string DpiScale_Pages_150() => DpiGroup(1.5f, false, DpiPages);
    [Check] public static string DpiScale_Pages_175() => DpiGroup(1.75f, false, DpiPages);
    [Check] public static string DpiScale_Forms_100() => DpiGroup(1.0f, false, DpiForms);
    [Check] public static string DpiScale_Forms_125() => DpiGroup(1.25f, false, DpiForms);
    [Check] public static string DpiScale_Forms_150() => DpiGroup(1.5f, false, DpiForms);
    [Check] public static string DpiScale_Forms_175() => DpiGroup(1.75f, false, DpiForms);
    [Check] public static string DpiScale_Dialogs_100() => DpiGroup(1.0f, false, DpiDialogs);
    [Check] public static string DpiScale_Dialogs_125() => DpiGroup(1.25f, false, DpiDialogs);
    [Check] public static string DpiScale_Dialogs_150() => DpiGroup(1.5f, false, DpiDialogs);
    [Check] public static string DpiScale_Dialogs_175() => DpiGroup(1.75f, false, DpiDialogs);

    // a 1366 x 768 PHYSICAL screen at 150 / 175 %: the window lowers its own zoom
    [Check] public static string DpiScale_SmallScreen_Pages_150() => DpiGroup(1.5f, true, DpiPages);
    [Check] public static string DpiScale_SmallScreen_Pages_175() => DpiGroup(1.75f, true, DpiPages);
    [Check] public static string DpiScale_SmallScreen_Forms_150() => DpiGroup(1.5f, true, DpiForms);
    [Check] public static string DpiScale_SmallScreen_Forms_175() => DpiGroup(1.75f, true, DpiForms);
    [Check] public static string DpiScale_SmallScreen_Dialogs_150() => DpiGroup(1.5f, true, DpiDialogs);
    [Check] public static string DpiScale_SmallScreen_Dialogs_175() => DpiGroup(1.75f, true, DpiDialogs);
}
