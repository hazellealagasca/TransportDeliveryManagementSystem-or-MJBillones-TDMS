using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 6: a service invoice made from a statement bills the statement's client automatically: the client box and its label are hidden,
/// the value is the statement's client by every route (Yes on "Make the service invoice now?", "Invoice ▸" from the creation page or the waiting list,
/// picking the statement on the form), no "Client must be ..." problem ever shows, and Issue works without touching the client.
/// </summary>
public static partial class Checks
{
    private static string IcaProbe(BillingView view, string client, string route)
    {
        var bad = new List<string>();
        var cb = FieldOf<ComboBox>(view, "cbClient")!;
        string lblName = "lblClient";
        var lbl = FieldOf<Label>(view, lblName);
        if (cb.Text.Trim() != client) bad.Add($"{route}: client value is '{cb.Text}', want '{client}'");
        if (cb.Visible) bad.Add($"{route}: the client combo is visible");
        if (lbl != null && lbl.Visible) bad.Add($"{route}: the client label is visible");
        var checks = (System.Collections.IEnumerable)typeof(BillingView).GetMethod("ComputeBillChecks", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(view, null)!;
        foreach (var c in checks)
        {
            string text = (string)c.GetType().GetProperty("Text")!.GetValue(c)!;
            if (text.StartsWith("Client must be")) bad.Add($"{route}: problem list says '{text}'");
        }
        return string.Join("; ", bad);
    }

    [Check]
    public static string InvoiceClient_AutoFromStatement_Hidden()
    {
        Fresh(); RunBackfill();
        MJdatabase.SaveClient(new ClientCompany { CompanyName = "BCS GROUP COMPANY", TIN = LockTin, Address = LockAddress, Accountant1 = "Acct, One", Accountant2 = "" });
        int a = Seed.Delivery(client: "BCS GROUP COMPANY"); Seed.TripReport(a);
        int soaId = SaveSoaFor("BCS GROUP COMPANY", (a, 6000m, 300m));
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var bad = new List<string>();
            var (hub, view, host) = IfcHub();
            using var _ = host;
            // 1) "Make the service invoice now?" Yes path
            hub.StartInvoiceForSoa(soaId); Pump(800);
            bad.Add(IcaProbe(view, "BCS GROUP COMPANY", "StartInvoiceForSoa"));
            view.DiscardAndCloseForm(); Pump(300);
            // 2) creation page, then "Invoice ▸" on the waiting statement
            FieldOf<Button>(view, "btnToggleForm")!.PerformClick(); Pump(300);
            view.StartForStatement(soaId); Pump(800);
            bad.Add(IcaProbe(view, "BCS GROUP COMPANY", "creation page + Invoice"));
            view.DiscardAndCloseForm(); Pump(300);
            // 3) picking the statement on the open form
            typeof(BillingView).GetMethod("OpenNewRecordForm", IwF)!.Invoke(view, null); Pump(500);
            FieldOf<ComboBox>(view, "cbSoa")!.SelectedIndex = 0; Pump(500);
            bad.Add(IcaProbe(view, "BCS GROUP COMPANY", "picked on the form"));
            host.Close();
            return string.Join("; ", bad.Where(s => s.Length > 0));
        });
    }

    [Check]
    public static string InvoiceClient_IssueWorks()
    {
        Fresh(); RunBackfill();
        MJdatabase.SaveClient(new ClientCompany { CompanyName = "BCS GROUP COMPANY", TIN = LockTin, Address = LockAddress, Accountant1 = "Acct, One", Accountant2 = "" });
        int a = Seed.Delivery(client: "BCS GROUP COMPANY"); Seed.TripReport(a);
        int soaId = SaveSoaFor("BCS GROUP COMPANY", (a, 6000m, 300m));
        string err = RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (hub, view, host) = IfcHub();
            using var _ = host;
            hub.StartInvoiceForSoa(soaId); Pump(800);
            FieldOf<TextBox>(view, "txtInvoiceNumber")!.Text = "8871"; Pump(300);
            typeof(BillingView).GetMethod("SaveInvoiceForSelectedSoa", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(view, null); Pump(800);
            host.Close();
            return "";
        });
        if (err.Length > 0) return err;
        var inv = MJdatabase.GetInvoices().FirstOrDefault(i => i.SoaId == soaId);
        if (inv == null) return "no invoice was saved for the statement";
        if (!string.Equals(inv.ClientName, "BCS GROUP COMPANY", StringComparison.OrdinalIgnoreCase)) return "saved invoice client is '" + inv.ClientName + "'";
        return "";
    }

    // Dec 6: no service invoice numbers on the Statement of Accounts tab (list, creation page).
    [Check]
    public static string SoaList_NoServiceInvoiceColumn()
    {
        Fresh(); RunBackfill();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int soaId = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        MJdatabase.SaveInvoiceForSoa(soaId, "SI-25414");
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            var grid = FieldOf<DataGridView>(view, "gridSoa")!;
            view.RefreshData(); Pump(600);
            foreach (DataGridViewColumn c in grid.Columns)
                if (c.Visible && c.HeaderText.Contains("invoice", StringComparison.OrdinalIgnoreCase)) bad.Add("column '" + c.HeaderText + "'");
            foreach (DataGridViewRow r in grid.Rows) foreach (DataGridViewCell cell in r.Cells)
                if ((cell.FormattedValue?.ToString() ?? "").Contains("25414")) bad.Add("a cell shows the invoice number");
            FieldOf<TextBox>(view, "txtGridSearch")!.Text = "25414"; Pump(400);
            if (grid.Rows.Count > 0) bad.Add("searching the invoice number still finds the statement");
            host.Close();
            return string.Join("; ", bad.Distinct());
        });
    }

    [Check]
    public static string SoaCreatePage_NoInvoiceNumbers()
    {
        Fresh(); RunBackfill(); LockClient();
        int d = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            P5Get<Button>(view, "btnToggleForm").PerformClick(); Pump(600);
            var g = ScGrid(P5Get<Control>(view, "soaReadyBanner"));
            foreach (DataGridViewColumn c in g.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible))
            {
                string h = c.HeaderText;
                if (h.Contains("invoice", StringComparison.OrdinalIgnoreCase) || h.Split(' ', '/', '#').Contains("SI")) bad.Add("column '" + h + "'");
            }
            host.Close();
            return string.Join("; ", bad);
        });
    }
}
