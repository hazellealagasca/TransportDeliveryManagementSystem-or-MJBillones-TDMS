using System.Runtime.InteropServices;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;

namespace TDMS.Verify;

/// <summary>Dec 6: the dispatch details window is modal, has a slimmer bottom bar and a Cancel order button (no pay / with pay).</summary>
public static partial class Checks
{
    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr hWnd);

    private static IEnumerable<Control> DdAll(Control c) { foreach (Control x in c.Controls) { yield return x; foreach (var y in DdAll(x)) yield return y; } }

    [Check]
    public static string DispatchDetails_IsModal()
    {
        Fresh();
        MJdatabase.RunOneTimeMigrations();
        int a = Seed.Delivery("CLIENT A", "Scheduled"), b = Seed.Delivery("CLIENT A", "Scheduled");
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            // no VdBoxes here: it closes every modal window, which is the thing under test
            var bad = new List<string>();
            foreach (var old in Application.OpenForms.Cast<Form>().Where(x => x.GetType().Name == "DispatchDetailsDialog").ToList()) old.Close();   // one left open by an earlier check would be reused
            Pump(100);
            var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), Size = new Size(900, 700) };
            var grid = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = true };
            host.Controls.Add(grid); host.Show(); Pump(200);
            var list = MJdatabase.GetDeliveries().Where(d => d.Id == a || d.Id == b).OrderBy(d => d.Id).ToList();
            grid.DataSource = list; Pump(200);
            DispatchDetailsDialog.ShowModeless = false;
            int stage = 0; bool opened = false, wasDisabled = false, pagedOk = false, enabledAfter = false;
            var timer = new System.Windows.Forms.Timer { Interval = 40 };
            Form? dlg = null;
            int ticks = 0; string tickErr = ""; var swTick = System.Diagnostics.Stopwatch.StartNew();
            timer.Tick += (s, e) =>
            {
                ticks++;
                try {
                dlg ??= Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.GetType().Name == "DispatchDetailsDialog");
                if (dlg == null) return;
                if (stage == 0 || (stage == 1 && swTick.ElapsedMilliseconds > 1200))
                stage++;
                else return;
                if (stage == 1)
                {
                    opened = true; swTick.Restart();
                    wasDisabled = !IsWindowEnabled(host.Handle);
                    dlg.GetType().GetMethod("Navigate", DcF)!.Invoke(dlg, new object[] { 1 });
                }
                else if (stage == 2)
                {
                    pagedOk = dlg.Text == "Dispatch " + MJdatabase.GetDeliveryById(b)!.DispatchNumber;
                    var pk = dlg.GetType().GetMethod("ProcessCmdKey", DcF)!;
                    var msg = new Message();
                    pk.Invoke(dlg, new object[] { msg, Keys.Escape });   // ESC closes it
                }
                } catch (Exception tex) { tickErr = tex.ToString(); dlg?.Close(); }
            };
            timer.Start();
            var sw = System.Diagnostics.Stopwatch.StartNew(); string showErr = "";
            try { DispatchDetailsDialog.ShowFor(grid, list[0]); } catch (Exception sx) { showErr = sx.ToString(); }
            finally { timer.Stop(); timer.Dispose(); DispatchDetailsDialog.ShowModeless = true; }
            Pump(100);
            enabledAfter = IsWindowEnabled(host.Handle);
            if (!opened) bad.Add($"the window never opened (ms {sw.ElapsedMilliseconds}, showErr {showErr}, ticks {ticks}, err {tickErr}, forms {string.Join(",", Application.OpenForms.Cast<Form>().Select(x => x.GetType().Name))})");
            if (!wasDisabled) bad.Add("the main window behind it was still clickable");
            if (!pagedOk) bad.Add("Next did not page to the next order");
            if (!enabledAfter) bad.Add("the main window stayed disabled after the window closed");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string DispatchDetails_BottomBarButtons()
    {
        Fresh();
        MJdatabase.RunOneTimeMigrations();
        int open = Seed.Delivery("CLIENT A", "Scheduled"), done = Seed.Delivery("CLIENT A", "Completed");
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var bad = new List<string>();
            Form Open(int id) => ShowForAndGet(p => DispatchDetailsDialog.ShowFor(p, MJdatabase.GetDeliveries().First(d => d.Id == id)));
            var f = Open(open); Pump(500);
            var btns = DdAll(f).OfType<Button>().ToList();
            string[] texts = btns.Select(b => b.Text).ToArray();
            foreach (var gone in new[] { "Copy summary", "More", "Close" })
                if (texts.Any(t => t.Contains(gone, StringComparison.OrdinalIgnoreCase))) bad.Add($"the \"{gone}\" button is still there");
            foreach (var want in new[] { "Edit order", "Reschedule", "Cancel order" })
                if (!texts.Any(t => t.Contains(want))) bad.Add($"no \"{want}\" button (have: {string.Join(" | ", texts)})");
            var print = btns.FirstOrDefault(b => b.Text.Contains("Print"));
            var prev = btns.FirstOrDefault(b => b.Text.Contains("Previous"));
            var next = btns.FirstOrDefault(b => b.Text.Contains("Next"));
            if (print == null || prev == null || next == null) bad.Add("Print / Previous / Next missing");
            else
            {
                if (print.Parent != prev.Parent) bad.Add("Print is not in the header with Previous");
                else if (print.Parent!.Controls.GetChildIndex(print) >= print.Parent.Controls.GetChildIndex(prev) || print.Right > prev.Left) bad.Add("Print is not to the left of Previous");
                if (print.Height != prev.Height || print.Height != next.Height) bad.Add($"heights differ: Print {print.Height}, Previous {prev.Height}, Next {next.Height}");
                if (print.FlatStyle != prev.FlatStyle || !print.Font.Equals(prev.Font)) bad.Add("Print does not have the same style as Previous");
            }
            f.Close(); Pump(200);
            var f2 = Open(done); Pump(500);
            if (DdAll(f2).OfType<Button>().Any(b => b.Text.Contains("Cancel order"))) bad.Add("a completed order offers Cancel order");
            f2.Close(); Pump(200);
            return string.Join("; ", bad);
        });
    }

    private static StatementOfAccount SoaFor(string client, decimal sales, decimal fuel)
    {
        var t = SoaTotals.From(sales, fuel);
        return new StatementOfAccount { ClientName = client, PeriodCovered = "2026-12-01 to 2026-12-06", IssueDate = DateTime.Today, DeliveryType = "REF", TotalSalesVatInc = t.TotalSales, VatAmount = t.Vat, NetOfVat = t.NetOfVat, FuelSurchargeTotal = t.Fuel, WithholdingTax = t.Withholding, TotalAmount = t.Due, SoaType = SoaTypes.Normal };
    }

    private static DispatchStageInfo StageOfId(int id)
    {
        var d = MJdatabase.GetDeliveries().First(x => x.Id == id);
        return DispatchStage.BuildMap(new[] { d })[id];
    }

    [Check]
    public static string CancelWithPay_BilledOnSoa_WithFee()
    {
        Fresh(); RunBackfill();
        int id = Seed.Delivery("CLIENT A", "Scheduled");
        Exec("UPDATE Deliveries SET Status = 'Cancelled', CancellationReason = 'Client cancelled the delivery' WHERE Id = @i", ("@i", id));   // what the cancel window saves
        MJdatabase.SetDeliveryCancelCharge(id, true, 1500m);
        var bad = new List<string>();
        if (MJdatabase.HasTripReport(id)) bad.Add("the test order has a trip report");
        var w = MJdatabase.GetTripReportsWaitingForStatement().FirstOrDefault(c => c.DeliveryId == id);
        if (w == null) return "a cancelled-with-pay order is not in the Statement of Account waiting list";
        if (w.Kind != "Cancelled (with pay)" || w.Fee != 1500m) bad.Add($"waiting row is \"{w.Kind}\" fee {w.Fee}");
        var st = StageOfId(id);
        if (st.Kind != DispatchStageKind.ForSoa || st.Label != DispatchStage.LabelSoa) bad.Add($"stage before the statement: {st.Kind} / {st.Label}");

        var soa = SoaFor("CLIENT A", 1500m, 0m);
        int soaId = MJdatabase.SaveStatementOfAccount(soa, new List<StatementOfAccountItem> { SoaLine(id, 1500m, 0m) });
        if (MJdatabase.GetTripReportsWaitingForStatement().Any(c => c.DeliveryId == id)) bad.Add("still in the waiting list after the statement was saved");
        var line = MJdatabase.GetStatementLineForTrip(id);
        if (line == null || line.Freight != 1500m) bad.Add("the statement line amount is not the fee: " + (line == null ? "no line" : line.Freight.ToString()));
        var st2 = StageOfId(id);
        if (st2.Kind != DispatchStageKind.ForInvoice) bad.Add("stage on the statement: " + st2.Kind);

        var inv = InvoiceWithNumber(id, "SI-9601", 1500m); inv.FuelSurcharge = 0m;
        try { MJdatabase.SaveInvoice(inv); MJdatabase.ApplyStatementToNewInvoice(inv.Id, id); }
        catch (Exception ex) { bad.Add("the service invoice was refused: " + ex.Message); }
        decimal invTotal = Convert.ToDecimal(Scalar("SELECT COALESCE(SUM(TotalAmount),0) FROM Invoices WHERE DeliveryId=@d AND Status<>'Cancelled'", ("@d", id)) ?? 0);
        if (invTotal != 1500m) bad.Add($"invoice total {invTotal}, expected 1500");
        var st3 = StageOfId(id);
        if (st3.Kind != DispatchStageKind.ForCollection) bad.Add("stage after the invoice: " + st3.Kind);
        var pay = MJdatabase.GetPayTargets().FirstOrDefault(p => p.SoaId == soaId);
        if (pay == null) bad.Add("the statement is not collectable");
        decimal soaDue = Convert.ToDecimal(Scalar("SELECT COALESCE(TotalAmount,0) FROM StatementsOfAccount WHERE Id=@s", ("@s", soaId)) ?? 0);
        if (soaDue != SoaTotals.From(1500m, 0m).Due) bad.Add($"statement total {soaDue}, expected {SoaTotals.From(1500m, 0m).Due}");
        return string.Join("; ", bad);
    }

    [Check]
    public static string CancelNoPay_NeverBilled()
    {
        Fresh(); RunBackfill();
        int id = Seed.Delivery("CLIENT A", "Scheduled");
        Exec("UPDATE Deliveries SET Status = 'Cancelled', CancellationReason = 'Client cancelled the delivery' WHERE Id = @i", ("@i", id));   // what the cancel window saves
        MJdatabase.SetDeliveryCancelCharge(id, false, 0m);
        var bad = new List<string>();
        if (MJdatabase.GetTripReportsWaitingForStatement().Any(c => c.DeliveryId == id)) bad.Add("a no-pay cancelled order is in the Statement of Account waiting list");
        if (MJdatabase.GetTripsWaitingForInvoice().Any(r => r.DeliveryId == id)) bad.Add("a no-pay cancelled order is in the invoice waiting list");
        var st = StageOfId(id);
        if (st.Kind != DispatchStageKind.Cancelled) bad.Add("stage is " + st.Kind + ", expected Cancelled");
        var inv = InvoiceWithNumber(id, "SI-9602", 1500m);
        if (!Refused(() => MJdatabase.SaveInvoice(inv), out _)) bad.Add("a service invoice was saved for a no-pay cancelled order");
        return string.Join("; ", bad);
    }
}
