using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using MainFormD = Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.MainForm;

namespace TDMS.Verify;

/// <summary>Resizing the main window must be stable: no zoom / font change while the edge is dragged, no oscillation, and the same state after a round trip.</summary>
public static partial class Checks
{
    private static string RsState(DpiCtx c)
    {
        string F(Control? x) => x == null ? "-" : x.Font.SizeInPoints.ToString("0.##");
        var side = c.Field<Panel>("panelSidebar");
        Button? sb = side == null ? null : Find<Button>(side);
        return $"zoom {UiZoom.Effective:0.###}|title {F(c.Field<Label>("lblHeaderTitle"))}|logout {F(c.Field<Button>("btnLogout"))}|side {F(sb)}";
    }
    private static T? Find<T>(Control root) where T : Control => DpiCtx.Find<T>(root);

    private static void RsSettle(DpiCtx c) { for (int i = 0; i < 6; i++) Pump(300); }
    private static void RsSize(DpiCtx c, int w, int h, List<string> log)
    {
        c.Main.ClientSize = new Size(w, h); RsSettle(c);
        log.Add($"{w}x{h}: {RsState(c)}");
    }

    [Check]
    public static string ResizeStable_RoundTripAndNoOscillation() => DpiGroup(1.0f, true, c =>
    {
        UiZoom.WorkAreaOverride = new Rectangle(-5000, -5000, 2400, 1400);
        c.Main.Location = new Point(-5000, -5000);
        c.Nav("btnNavDashboard_Click");
        var log = new List<string>();
        RsSize(c, 1366, 768, log); string start = RsState(c);
        RsSize(c, 1100, 700, log); string small = RsState(c);
        RsSize(c, 1600, 900, log); string big = RsState(c);
        RsSize(c, 1366, 768, log); string end = RsState(c);
        string Fonts(string s) => string.Join("|", s.Split('|').Skip(1));
        if (big != start) c.Issues.Add($"1600x900 differs from 1366x768: [{big}] vs [{start}]");
        if (end != start) c.Issues.Add($"final state differs from start: [{end}] vs [{start}]");
        if (small.Split('|')[0] == start.Split('|')[0] && Fonts(small) != Fonts(start)) c.Issues.Add($"fonts changed at the same zoom at 1100x700: [{small}] vs [{start}]");
        // running the fit twice in a row changes nothing
        string before = RsState(c);
        c.Main.FitZoomToWindow(); RsSettle(c); string a1 = RsState(c);
        c.Main.FitZoomToWindow(); RsSettle(c); string a2 = RsState(c);
        if (a1 != before || a2 != before) c.Issues.Add($"fit run changed the state: [{before}] -> [{a1}] -> [{a2}]");
        // a jittering width around the header threshold keeps the same state
        string jit0 = "";
        for (int i = 0; i < 6; i++)
        {
            c.Main.ClientSize = new Size(1296 + (i % 2) * 8, 768); RsSettle(c);
            var s = RsState(c); if (i == 1) jit0 = s;   // the first two sizes may legitimately settle one step apart (the content just fits or not); after that the state must hold
            if (i >= 2 && s != jit0) c.Issues.Add($"state flipped around the header threshold: [{s}] vs [{jit0}]");
        }
        if (Environment.GetEnvironmentVariable("TDMS_DPI_NOTES") == "1") c.Issues.AddRange(log);
    });

    [Check]
    public static string ResizeStable_NoChangeBetweenResizeBeginAndEnd() => DpiGroup(1.0f, true, c =>
    {
        UiZoom.WorkAreaOverride = new Rectangle(-5000, -5000, 2400, 1400);
        c.Main.Location = new Point(-5000, -5000);
        c.Nav("btnNavDashboard_Click");
        c.Main.ClientSize = new Size(1366, 768); RsSettle(c);
        string start = RsState(c);
        var begin = typeof(Form).GetMethod("OnResizeBegin", DpF)!; var end = typeof(Form).GetMethod("OnResizeEnd", DpF)!;
        begin.Invoke(c.Main, new object[] { EventArgs.Empty });
        foreach (var w in new[] { 1300, 1150, 1060, 1100, 1250, 1500, 1366 })
        {
            c.Main.ClientSize = new Size(w, 700); Pump(700);
            var s = RsState(c);
            if (s != start) c.Issues.Add($"changed during the drag at {w} wide: [{s}] vs [{start}]");
        }
        end.Invoke(c.Main, new object[] { EventArgs.Empty });
        c.Main.ClientSize = new Size(1366, 768); RsSettle(c);
        if (RsState(c) != start) c.Issues.Add($"after the drag: [{RsState(c)}] vs [{start}]");
    });

    // ------------------------------------------------------------------ idle: nothing may move without input
    private static Dictionary<Control, (Rectangle, string, float)> RsSnap(Control root)
    {
        var d = new Dictionary<Control, (Rectangle, string, float)>();
        void W(Control c) { if (!c.Visible || c.GetType().Name is "ToastCard" or "ValidationBubble") return; d[c] = (c.Bounds, c.Text ?? "", c.Font.Size); foreach (Control k in c.Controls) W(k); }
        W(root); return d;
    }
    private static void RsIdle(DpiCtx c, string label)
    {
        Pump(1000);
        var a = RsSnap(c.Main); string za = $"{UiZoom.Effective:0.###}";
        for (int i = 0; i < 10; i++) Pump(300);
        var b = RsSnap(c.Main);
        int n = 0;
        foreach (var kv in a)
        {
            if (!b.TryGetValue(kv.Key, out var o)) { if (n++ < 3) c.Issues.Add($"{label}: {kv.Key.GetType().Name}[{kv.Key.Name}] disappeared"); continue; }
            if (o != kv.Value && n++ < 5) c.Issues.Add($"{label}: {kv.Key.GetType().Name}[{kv.Key.Name}] '{kv.Key.Text}' moved/changed {kv.Value.Item1} -> {o.Item1} font {kv.Value.Item3} -> {o.Item3}");
        }
        foreach (var kv in b) if (!a.ContainsKey(kv.Key) && n++ < 5) c.Issues.Add($"{label}: {kv.Key.GetType().Name}[{kv.Key.Name}] appeared");
        if (za != $"{UiZoom.Effective:0.###}") c.Issues.Add($"{label}: zoom changed {za} -> {UiZoom.Effective:0.###}");
    }

    private static void RsIdleAll(DpiCtx c, int w, int h)
    {
        UiZoom.WorkAreaOverride = new Rectangle(-5000, -5000, w, h);
        c.Main.Bounds = new Rectangle(-5000, -5000, w, h);
        string tag = $"{w}x{h} ";
        c.Nav("btnNavDashboard_Click"); RsIdle(c, tag + "Dashboard");
        void Hub<T>(string label, string nav, string[] keys) where T : Control
        {
            c.Nav(nav); var hub = (T)c.Page; var select = typeof(T).GetMethod("SelectTab", DpF)!;
            foreach (var k in keys)
            {
                try { select.Invoke(hub, new object[] { k }); } catch (Exception ex) { c.Issues.Add($"{label} > {k}: {ex.Message}"); continue; }
                RsIdle(c, $"{tag}{label} > {k}");
            }
        }
        Hub<OperationsHubView>("Operations", "btnNavOperations_Click", new[] { "Dispatch", "TripReports", "History", "Incidents", "SpecialTrips" });
        Hub<FinanceHubView>("Payments", "btnNavFinance_Click", new[] { "StatementOfAccount", "Billing", "Collections", "History" });
        Hub<ResourcesHubView>("Resources", "btnNavResources_Click", new[] { "Trucks", "Crew", "CrewHistory", "IncidentLog" });
        Hub<MasterDataHubView>("MasterData", "btnNavMasterData_Click", new[] { "Clients", "Routes", "Archive", "History" });
        void Open<TView>(string label, string nav, string tab, Action<TView> open, int[]? steps = null) where TView : Control
        {
            c.Nav(nav); var hub = c.Page;
            hub.GetType().GetMethod("SelectTab", DpF)!.Invoke(hub, new object[] { tab }); Pump(1000);
            var view = DpiCtx.Find<TView>(hub);
            if (view == null) { c.Issues.Add($"{label}: screen not found"); return; }
            try { open(view); } catch (Exception ex) { c.Issues.Add($"{label}: could not open ({ex.Message})"); return; }
            Pump(800);
            if (steps == null) { RsIdle(c, tag + label); return; }
            foreach (int st in steps) { view.GetType().GetMethod("GoToStep", DpF)?.Invoke(view, new object[] { st }); Pump(600); RsIdle(c, $"{tag}{label} step {st}"); }
        }
        Open<DispatchManagementView>("New dispatch order", "btnNavOperations_Click", "Dispatch", v => v.OpenNewOrderForm(), new[] { 1, 2, 3 });
        Open<TripReportView>("New trip report", "btnNavOperations_Click", "TripReports", v => typeof(TripReportView).GetMethod("OpenNewTripReport", DpF)!.Invoke(v, null), new[] { 1, 2 });
        Open<StatementOfAccountView>("New statement", "btnNavFinance_Click", "StatementOfAccount", v => typeof(StatementOfAccountView).GetMethod("OpenNewStatement", DpF)!.Invoke(v, null), new[] { 1, 2 });
        Open<BillingView>("New service invoice", "btnNavFinance_Click", "Billing", v => typeof(BillingView).GetMethod("OpenNewRecordForm", DpF)!.Invoke(v, null), new[] { 1, 2 });
        Open<CollectionView>("New collection receipt", "btnNavFinance_Click", "Collections", v => typeof(CollectionView).GetMethod("OpenNewRecordForm", DpF)!.Invoke(v, null), new[] { 1, 2 });
        Open<ClientManagementView>("New client", "btnNavMasterData_Click", "Clients", v => typeof(ClientManagementView).GetMethod("OpenNewClient", DpF)!.Invoke(v, null));
        Open<TruckManagementView>("New truck", "btnNavResources_Click", "Trucks", v => typeof(TruckManagementView).GetMethod("OpenNewRecordForm", DpF)!.Invoke(v, null));
        Open<CrewManagementView>("New crew member", "btnNavResources_Click", "Crew", v => typeof(CrewManagementView).GetMethod("OpenNewRecordForm", DpF)!.Invoke(v, null));
    }

    [Check] public static string ResizeStable_IdleNoMovement_1920x1080() => DpiGroup(1.0f, true, c => RsIdleAll(c, 1920, 1080));
    [Check] public static string ResizeStable_IdleNoMovement_1366x768() => DpiGroup(1.0f, true, c => RsIdleAll(c, 1366, 768));
}
