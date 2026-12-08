using System.Reflection;
using MainFormD = Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.MainForm;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;

namespace TDMS.Verify;

/// <summary>A focused / open ComboBox must not be resized, re-fonted, moved, re-created or reloaded by any background timer.</summary>
public static partial class Checks
{
    private static void CsWatch(DpiCtx c, string label, IEnumerable<ComboBox> combos, Action act)
    {
        var hits = new Dictionary<string, int>();
        void Rec(string what, Control cb)
        {
            var frames = Environment.StackTrace.Split('\n').Select(s => s.Trim())
                .Where(s => s.Contains("Transport_Delivery_Management_System") && !s.Contains("Verify")).Take(6);
            string key = $"{label} {cb.Name}.{what}: " + string.Join(" <- ", frames.Select(f => f.Replace("at Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.", "")));
            hits[key] = hits.GetValueOrDefault(key) + 1;
        }
        var undo = new List<Action>();
        foreach (var cb in combos)
        {
            var cc = cb;
            EventHandler r = (s, e) => Rec("Resize", cc), sc = (s, e) => Rec("SizeChanged", cc), f = (s, e) => Rec("FontChanged", cc),
                h = (s, e) => Rec("HandleCreated", cc), l = (s, e) => Rec("LocationChanged", cc), d = (s, e) => Rec("DataSourceChanged", cc);
            cc.Resize += r; cc.SizeChanged += sc; cc.FontChanged += f; cc.HandleCreated += h; cc.LocationChanged += l; cc.DataSourceChanged += d;
            undo.Add(() => { cc.Resize -= r; cc.SizeChanged -= sc; cc.FontChanged -= f; cc.HandleCreated -= h; cc.LocationChanged -= l; cc.DataSourceChanged -= d; });
            for (Control? p = cc.Parent; p != null; p = p.Parent)
            {
                var pp = p; EventHandler pr = (s, e) => Rec("parent-Resize(" + pp.GetType().Name + ":" + pp.Name + ")", cc);
                pp.Resize += pr; undo.Add(() => pp.Resize -= pr);
            }
        }
        act();
        foreach (var u in undo) u();
        foreach (var kv in hits) { if (kv.Key.Contains("parent-Resize") && kv.Value < 2) continue; /* one parent relayout (e.g. the client summary strip appearing) is legitimate; a repeat is the flicker */ c.Issues.Add($"{kv.Value}x {kv.Key}"); }
    }

    private static IEnumerable<ComboBox> CsAll(Control root)
    {
        foreach (Control k in root.Controls) { if (k is ComboBox cb) yield return cb; foreach (var x in CsAll(k)) yield return x; }
    }

    private static void CsRun(DpiCtx c, string label, Control view, ComboBox? focus)
    {
        var combos = CsAll(view).Where(x => x.Visible).ToList(); c.Notes.Add($"{label}: {combos.Count} combos, focus={focus?.Name}");
        if (focus == null) focus = combos.FirstOrDefault(); if (Environment.GetEnvironmentVariable("TDMS_DPI_NOTES") == "1") c.Issues.Add($"{label}: {combos.Count} combos [{string.Join(",", combos.Select(x => x.Name))}] focus={focus?.Name} active={Form.ActiveForm?.Name}");
        if (focus == null) { c.Issues.Add($"{label}: no combo found"); return; }
        CsWatch(c, label + " idle", combos, () =>
        {
            focus.Focus(); foreach (char ch in "STI") { focus.Text += ch; focus.SelectionStart = focus.Text.Length; focus.SelectionLength = 0; Pump(700); if (focus.SelectionLength != 0) c.Issues.Add($"{label}: text selected by itself after typing '{ch}'"); } Pump(4000);
            if (focus.SelectionLength != 0) c.Issues.Add($"{label}: text selection changed by itself (len {focus.SelectionLength})");
        });
        CsWatch(c, label + " open", combos, () =>
        {
            focus.Focus(); focus.DroppedDown = true; Pump(6000);
            if (!focus.DroppedDown) c.Issues.Add($"{label}: list closed by itself");
            focus.DroppedDown = false;
        });
    }

    private static void CsDispatch(DpiCtx c)
    {
        c.Nav("btnNavOperations_Click");
        var hub = c.Page; hub.GetType().GetMethod("SelectTab", DpF)!.Invoke(hub, new object[] { "Dispatch" }); Pump(1000);
        var view = DpiCtx.Find<DispatchManagementView>(hub);
        if (view == null) { c.Issues.Add("dispatch view not found"); return; }
        view.OpenNewOrderForm(); Pump(1500);
        CsRun(c, "dispatch", view, typeof(DispatchManagementView).GetField("cbClient", DpF)?.GetValue(view) as ComboBox);
    }
    private static void CsTrucks(DpiCtx c)
    {
        c.Nav("btnNavResources_Click");
        var hub = c.Page; hub.GetType().GetMethod("SelectTab", DpF)!.Invoke(hub, new object[] { "Trucks" }); Pump(1000);
        var view = DpiCtx.Find<TruckManagementView>(hub);
        if (view == null) { c.Issues.Add("truck view not found"); return; }
        typeof(TruckManagementView).GetMethod("OpenNewRecordForm", DpF)!.Invoke(view, null); Pump(1500);
        CsRun(c, "trucks", view, null);
    }
    [Check] public static string ComboSteady_Dispatch() => DpiGroup(1.0f, false, CsDispatch);
    [Check] public static string ComboSteady_Trucks() => DpiGroup(1.0f, false, CsTrucks);
    [Check] public static string ComboSteady_Dispatch_150() => DpiGroup(1.5f, false, CsDispatch);
    [Check] public static string ComboSteady_Trucks_150() => DpiGroup(1.5f, false, CsTrucks);
    [Check] public static string ComboSteady_Dispatch_Small150() => DpiGroup(1.5f, true, CsDispatch);
    [Check] public static string ComboSteady_Trucks_Small150() => DpiGroup(1.5f, true, CsTrucks);

    private static void CsPage(DpiCtx c, string label, Control root)
    {
        var combos = CsAll(root).Where(x => x.Visible).ToList();
        if (combos.Count == 0) return;
        CsWatch(c, label, combos, () =>
        {
            var f = combos[0]; f.Focus(); Pump(2500);
            f.DroppedDown = true; Pump(2500);
            if (!f.DroppedDown) c.Issues.Add($"{label}: list closed by itself");
            f.DroppedDown = false;
        });
    }

    private static void CsAllPages(DpiCtx c)
    {
        void Hub<T>(string label, string nav, string[] keys) where T : Control
        {
            c.Nav(nav); var hub = (T)c.Page; var select = typeof(T).GetMethod("SelectTab", DpF)!;
            foreach (var k in keys)
            {
                try { select.Invoke(hub, new object[] { k }); } catch (Exception ex) { c.Issues.Add($"{label} > {k}: {ex.Message}"); continue; }
                Pump(1200); CsPage(c, $"{label}>{k}", hub);
            }
        }
        Hub<OperationsHubView>("Operations", "btnNavOperations_Click", new[] { "Dispatch", "TripReports", "History", "Incidents", "SpecialTrips" });
        Hub<FinanceHubView>("Payments", "btnNavFinance_Click", new[] { "StatementOfAccount", "Billing", "Collections", "History" });
        Hub<ResourcesHubView>("Resources", "btnNavResources_Click", new[] { "Trucks", "Crew", "CrewHistory", "IncidentLog" });
        Hub<MasterDataHubView>("MasterData", "btnNavMasterData_Click", new[] { "Clients", "Routes", "Archive", "History" });
    }
    [Check] public static string ComboSteady_AllPages() => DpiGroup(1.0f, false, CsAllPages);
    [Check] public static string ComboSteady_AllPages_Small150() => DpiGroup(1.5f, true, CsAllPages);
    private static Action<DpiCtx> CsZ(float z, Action<DpiCtx> inner) => c => { UiZoom.Set(z); Pump(2500); inner(c); };
    [Check] public static string ComboSteady_Dispatch_Zoom125() => DpiGroup(1.0f, false, CsZ(1.25f, CsDispatch));
    [Check] public static string ComboSteady_Dispatch_Zoom90() => DpiGroup(1.0f, false, CsZ(0.9f, CsDispatch));
    [Check] public static string ComboSteady_Dispatch_Zoom150() => DpiGroup(1.0f, false, CsZ(1.5f, CsDispatch));
    [Check] public static string ComboSteady_Trucks_Zoom125() => DpiGroup(1.0f, false, CsZ(1.25f, CsTrucks));

    /// <summary>The real thing: the main window visible and maximized on the real screen at its real scale, nothing simulated.</summary>
    [Check]
    public static string ComboSteady_RealScreen() => RunOnSta(() =>
    {
        SignInAsAdmin();
        UiZoom.PersistToDisk = false;
        using var boxes = new BoxCloser(GetCurrentThreadId());
        var ctx = new DpiCtx();
        try
        {
            UiZoom.Set(1f); UiZoom.SetFitLimit(float.MaxValue);
            ctx.WorkArea = Screen.PrimaryScreen!.WorkingArea;
            var m = new MainFormD(SessionContext.ActiveUser!);
            m.StartPosition = FormStartPosition.Manual; m.Location = ctx.WorkArea.Location; m.WindowState = FormWindowState.Maximized; m.Show(); m.Activate();
            Pump(3000); ctx.Main = m;
            CsDispatch(ctx);
            CsTrucks(ctx);
            ctx.Issues.Add($"info: screen {ctx.WorkArea.Size} dpi {m.DeviceDpi} zoom {UiZoom.Effective}");
        }
        catch (Exception ex) { ctx.Issues.Add("check crashed: " + ex); }
        finally { ctx.CloseMain(); UiZoom.Set(1f); UiZoom.PersistToDisk = true; }
        var lines = ctx.Issues.Distinct().Take(30).ToList();
        return lines.Count == 0 ? "" : "\n     " + string.Join("\n     ", lines);
    });
}
