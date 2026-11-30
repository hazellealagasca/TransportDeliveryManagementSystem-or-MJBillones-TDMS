using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>Dec 1: a For Collection statement opened view-only shows "Collection receipt →" on the last step, right of Print SOA; it opens a new receipt for the statement. Paid or cancelled statements show no such button.</summary>
public static partial class Checks
{
    private static (FinanceHubView hub, StatementOfAccountView view, Form host) ScbHub()
    {
        var hub = new FinanceHubView("StatementOfAccount");
        var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-5000, -5000), ClientSize = new System.Drawing.Size(1500, 900), FormBorderStyle = FormBorderStyle.None };
        hub.Dock = DockStyle.Fill; host.Controls.Add(hub); host.Show(); Pump(1000);
        var view = hub.OpenTab<StatementOfAccountView>("StatementOfAccount")!; Pump(600);
        return (hub, view, host);
    }

    private static void ScbOpen(StatementOfAccountView view, int soaId)
    {
        typeof(StatementOfAccountView).GetMethod("OpenEditStatement", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.Invoke(view, new object[] { MJdatabase.GetStatementOfAccountById(soaId)! });
        Pump(900);
    }

    [Check]
    public static string SoaCollectButton_ForCollectionStatement_ShowsOnLastStep_RightOfPrint_OpensReceipt()
    {
        Fresh(); RunBackfill();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int soaId = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        Seed.Invoice(0, 6321.43m, PayStatus.Unpaid, client: "CLIENT A", soaId: soaId);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (hub, view, host) = ScbHub();
            var bad = new List<string>();
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            T Field<T>(string n) where T : class => (T)typeof(StatementOfAccountView).GetField(n, F)!.GetValue(view)!;
            if (!StatementOfAccountView.IsSoaForCollection(MJdatabase.GetStatementOfAccountById(soaId)!)) bad.Add("setup: the statement is not read as For Collection");
            ScbOpen(view, soaId);
            if (!(bool)typeof(StatementOfAccountView).GetField("soaViewOnly", F)!.GetValue(view)!) bad.Add("setup: the statement did not open view-only");
            var collect = Field<Button>("btnCollectSoa");
            var print = Field<Button>("btnPrintDrawer");
            view.GoToStep(2); Pump(300);
            if (collect.Visible) bad.Add("Collection receipt shows on step 2");
            view.GoToStep(3); Pump(400);
            if (!collect.Visible) bad.Add("Collection receipt is not shown on the last step");
            if (collect.Text != "Collection receipt →") bad.Add("button reads '" + collect.Text + "'");
            if (!print.Visible) bad.Add("Print SOA is not shown");
            if (collect.Parent != print.Parent) bad.Add("Print SOA and Collection receipt are not in the same bar");
            else if (collect.Right <= print.Right || collect.Left < print.Right) bad.Add($"Collection receipt is not right of Print SOA (print {print.Left}-{print.Right}, collect {collect.Left}-{collect.Right})");
            if (collect.Height != print.Height) bad.Add($"height {collect.Height} differs from Print SOA {print.Height}");
            if (collect.Visible) { collect.PerformClick(); Pump(800); }
            if (hub.CurrentTabKey != "Collections") bad.Add("Collection receipt did not land on the Collections tab (on " + hub.CurrentTabKey + ")");
            var cached = (Dictionary<string, UserControl>)typeof(FinanceHubView).GetField("cachedViews", F)!.GetValue(hub)!;
            var coll = cached.TryGetValue("Collections", out var cv) ? cv as CollectionView : null;
            if (coll == null) bad.Add("no Collection Receipts tab");
            else if (CpField<ComboBox>(coll, "cbInvoice").SelectedIndex < 0) bad.Add("the new receipt has no statement prefilled");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string SoaCollectButton_PaidOrCancelledStatement_HasNoCollectionReceipt()
    {
        Fresh(); RunBackfill();
        int d = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d);
        int paidSoa = SoaWithInvoice(d, "SI-9701", 1000m, out int invId);
        Exec("UPDATE StatementsOfAccount SET Status='Paid' WHERE Id=@i", ("@i", paidSoa));
        Exec("UPDATE Invoices SET Status='Paid' WHERE Id=@i", ("@i", invId));
        Seed.Receipt(invId, 1000m, "7101", paidSoa);
        int d2 = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d2);
        int cancelledSoa = SoaWithInvoice(d2, "SI-9702", 500m, out _);
        Exec("UPDATE StatementsOfAccount SET Status='Cancelled' WHERE Id=@i", ("@i", cancelledSoa));
        int noInvSoa = Seed.Soa(status: "Unpaid", total: 300m); // no service invoice on it
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (hub, view, host) = ScbHub();
            var bad = new List<string>();
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var collect = (Button)typeof(StatementOfAccountView).GetField("btnCollectSoa", F)!.GetValue(view)!;
            foreach (var (id, label) in new[] { (paidSoa, "paid"), (cancelledSoa, "cancelled"), (noInvSoa, "no invoices") })
            {
                if (StatementOfAccountView.IsSoaForCollection(MJdatabase.GetStatementOfAccountById(id)!)) bad.Add(label + ": read as For Collection");
                ScbOpen(view, id);
                view.GoToStep(3); Pump(400);
                if (collect.Visible) bad.Add(label + ": Collection receipt is shown");
                typeof(StatementOfAccountView).GetMethod("SetFormVisibility", F)!.Invoke(view, new object[] { false });
            }
            host.Close();
            return string.Join("; ", bad);
        });
    }
}
