using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 5: (1) a cancelled statement gives its trips back (For Statement of Account again, in the waiting list, can go on a new statement);
/// (2) a saved statement is locked: no Edit statement button / menu item, double-click opens it read-only; (3) the "Show notes / remarks on the print"
/// tick box on the statement, service invoice, collection receipt and trip report: saved with the record, and the print follows it.
/// </summary>
public static partial class Checks
{
    private const BindingFlags LnF = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
    private const string LnNote = "TEST-NOTE-123";

    /// <summary>Two ready trips of CLIENT A on one statement that also has its service invoice.</summary>
    private static (int Soa, int A, int B) LnStatementWithInvoice()
    {
        Fresh(); RunBackfill(); LockClient();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int b = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(b);
        int soa = SaveSoaFor("CLIENT A", (a, 6000m, 300m), (b, 4000m, 200m));
        MJdatabase.SaveInvoiceForSoa(soa, "SI-7701");
        return (soa, a, b);
    }

    private static Dictionary<int, DispatchStageInfo> LnStages(params int[] trips)
        => DispatchStage.BuildMap(trips.Select(t => MJdatabase.GetDeliveryById(t)!).ToList());

    // ------------------------------------------------------------------ 1. a cancelled statement gives its trips back

    [Check]
    public static string CancelledSoa_TripsBackToForStatement()
    {
        var (soa, a, b) = LnStatementWithInvoice();
        var bad = new List<string>();
        var before = LnStages(a, b);
        foreach (int t in new[] { a, b }) if (before[t].Label == DispatchStage.LabelSoa) bad.Add($"setup: trip {t} was already For Statement of Account before the cancel");
        MJdatabase.CancelStatementOfAccount(soa, "Wrong period was picked");
        var after = LnStages(a, b);
        foreach (int t in new[] { a, b }) if (after[t].Label != DispatchStage.LabelSoa) bad.Add($"trip {t} shows '{after[t].Label}', not 'For Statement of Account'");
        // Order History builds its stages from the chains it already loaded
        var dels = new[] { a, b }.Select(t => MJdatabase.GetDeliveryById(t)!).ToList();
        var oh = DispatchStage.BuildMap(dels, MJdatabase.GetOrderChainsByDelivery());
        foreach (int t in new[] { a, b }) if (oh[t].Label != DispatchStage.LabelSoa) bad.Add($"Order History shows trip {t} as '{oh[t].Label}'");
        var waiting = MJdatabase.GetTripReportsWaitingForStatement().Select(c => c.DeliveryId).ToHashSet();
        foreach (int t in new[] { a, b }) if (!waiting.Contains(t)) bad.Add($"trip {t} is not in GetTripReportsWaitingForStatement");

        // the trips of a statement whose trips each had their own service invoice (freed, unpaid, by the cancel) come back too
        var (soa2, ids) = RealStatement(10000m, 20000m);
        var trips2 = Exec0Deliveries(soa2);
        MJdatabase.CancelStatementOfAccount(soa2, "Wrong client was picked");
        var after2 = LnStages(trips2.ToArray());
        foreach (int t in trips2) if (after2[t].Label != DispatchStage.LabelSoa) bad.Add($"(own invoices) trip {t} shows '{after2[t].Label}'");
        var waiting2 = MJdatabase.GetTripReportsWaitingForStatement().Select(c => c.DeliveryId).ToHashSet();
        foreach (int t in trips2) if (!waiting2.Contains(t)) bad.Add($"(own invoices) trip {t} is not in the waiting list");

        // the creation page lists them, and the cancelled statement stays in the list as Cancelled
        string shown = SfShown(soa, MJdatabase.GetStatementOfAccountById(soa)!.SoaNumber);   // a cancelled statement is shown by the Cancelled chip, and searching always finds it
        if (shown != "Cancelled") bad.Add("the statement list shows '" + shown + "', not 'Cancelled'");
        var onPage = new List<string>(); int expect = 0;
        RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            P5Get<Button>(view, "btnToggleForm").PerformClick(); Pump(700);
            var g = ScGrid(P5Get<Control>(view, "soaReadyBanner"));
            var nos = g.Rows.Cast<DataGridViewRow>().Select(r => r.Cells[1].Value as string ?? "").ToHashSet();
            var reports = MJdatabase.GetTripReportsByDelivery();
            foreach (int t in new[] { a, b }) { expect++; string no = reports[t].TripReportNumber; if (!nos.Contains(no)) onPage.Add(no); }
            host.Close();
            return "";
        });
        if (onPage.Count > 0) bad.Add("not on the creation page: " + string.Join(", ", onPage));
        return string.Join("; ", bad);
    }

    private static List<int> Exec0Deliveries(int soaId) => MJdatabase.GetStatementOfAccountItems(soaId).Where(i => i.DeliveryId > 0).Select(i => i.DeliveryId).Distinct().ToList();

    [Check]
    public static string CancelledSoa_TripsCanBeOnANewStatement()
    {
        var (soa, a, b) = LnStatementWithInvoice();
        MJdatabase.CancelStatementOfAccount(soa, "Wrong period was picked");
        var before = ChoiceDialog.AutoAnswer;
        ChoiceDialog.AutoAnswer = (title, heading, buttons) => title == "Statement saved" ? 1 : before?.Invoke(title, heading, buttons);
        var bad = new List<string>();
        try
        {
            RunOnSta(() =>
            {
                SignInAsAdmin();
                using var boxes = new BoxCloser(GetCurrentThreadId());
                using var dialogs = new CpDialogCloser();
                var (view, host) = LockOpen();
                using var _ = host;
                P5Get<Button>(view, "btnToggleForm").PerformClick(); Pump(700);
                var ready = P5Get<Control>(view, "soaReadyBanner");
                var g = ScGrid(ready);
                for (int i = 0; i < g.Rows.Count; i++) if ((g.Rows[i].Cells[3].Value as string) == "CLIENT A") ScTick(g, i);
                var go = ScGo(ready);
                if (!go.Enabled) { bad.Add("Statement ▸ is greyed with the cancelled statement's trips ticked"); host.Close(); return ""; }
                go.PerformClick(); Pump(900);
                var grid = FieldOf<DataGridView>(view, "gridItems")!;
                var lines = grid.Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow).ToList();
                if (lines.Count < 2) bad.Add($"the new statement has {lines.Count} line(s), expected the 2 trips");
                int n = 0;
                foreach (var r in lines) { r.Cells["colDr"].Value = (123400 + ++n).ToString(); r.Cells["colAmount"].Value = "5000.00"; r.Cells["colFuel"].Value = "250.00"; }
                Pump(500);
                typeof(StatementOfAccountView).GetMethod("BtnSaveSoa_Click", LnF)!.Invoke(view, new object?[] { null, EventArgs.Empty }); Pump(900);
                host.Close();
                return "";
            });
        }
        finally { ChoiceDialog.AutoAnswer = before; }
        long newSoa = Long("SELECT COALESCE(MAX(Id),0) FROM StatementsOfAccount WHERE Id <> @c AND LOWER(Status) <> 'cancelled'", ("@c", soa));
        if (newSoa == 0) return string.Join("; ", bad) + "; no new statement was saved";
        var onNew = MJdatabase.GetStatementOfAccountItems((int)newSoa).Select(i => i.DeliveryId).ToHashSet();
        if (!onNew.Contains(a) || !onNew.Contains(b)) bad.Add("the new statement does not hold both trips (" + string.Join(",", onNew) + ")");
        var after = LnStages(a, b);
        foreach (int t in new[] { a, b }) if (after[t].Label == DispatchStage.LabelSoa) bad.Add($"trip {t} is still For Statement of Account after the new statement");
        if (MJdatabase.GetTripReportsWaitingForStatement().Any(c => c.DeliveryId == a || c.DeliveryId == b)) bad.Add("the trips are still in the waiting list after the new statement was saved");
        return string.Join("; ", bad);
    }

    // ------------------------------------------------------------------ 2. a saved statement is locked

    [Check]
    public static string SoaList_NoEditButton_NoEditMenu()
    {
        var (soa, _, _) = LnStatementWithInvoice();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            view.RefreshData(); Pump(500);
            var flow = FieldOf<FlowLayoutPanel>(view, "pnlGridActionsFlow")!;
            foreach (var b in Descend(flow).OfType<Button>())
                if (b.Visible && (b.Text.Contains("Edit", StringComparison.OrdinalIgnoreCase))) bad.Add("a visible button says '" + b.Text + "'");
            foreach (var b in Descend(view).OfType<Button>())
                if (b.Visible && b.Text.Contains("Edit statement", StringComparison.OrdinalIgnoreCase)) bad.Add("a visible button says '" + b.Text + "'");
            if (!Descend(flow).OfType<Button>().Any(b => b.Text.Contains("Cancel statement"))) bad.Add("Cancel statement is gone from the row");
            var s = MJdatabase.GetStatementOfAccountById(soa)!;
            var fill = (Action<ContextMenuStrip, StatementOfAccount>)typeof(StatementOfAccountView).GetField("soaRowMenuFill", LnF)!.GetValue(view)!;
            using var menu = new ContextMenuStrip();
            fill(menu, s);
            var items = menu.Items.OfType<ToolStripItem>().Select(i => i.Text ?? "").ToList();
            if (items.Any(t => t.Contains("Edit", StringComparison.OrdinalIgnoreCase))) bad.Add("the row menu has an Edit item: " + string.Join(" | ", items.Where(t => t.Contains("Edit", StringComparison.OrdinalIgnoreCase))));
            if (!items.Any(t => t.StartsWith("Open statement"))) bad.Add("the row menu has no Open item: " + string.Join(" | ", items));
            if (!items.Any(t => t.StartsWith("Print official"))) bad.Add("the row menu lost Print official statement");
            if (!items.Any(t => t.StartsWith("Cancel statement"))) bad.Add("the row menu lost Cancel statement");
            // the source has no editing path left
            string src = File.ReadAllText(Path.Combine(RepoRoot(), "Views", "StatementOfAccountView.cs"));
            if (src.Contains("OpenEditStatement") || src.Contains("\"Edit statement\"") || System.Text.RegularExpressions.Regex.IsMatch(src, @"btnEditSoa\b")) bad.Add("the source still has the Edit statement path");
            host.Close();
            return string.Join("; ", bad);
        });
    }


    [Check]
    public static string SoaDoubleClick_OpensReadOnly()
    {
        var (soa, _, _) = LnStatementWithInvoice();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            view.RefreshData(); Pump(500);
            var grid = FieldOf<DataGridView>(view, "gridSoa")!;
            var row = grid.Rows.Cast<DataGridViewRow>().First(r => r.DataBoundItem is StatementOfAccount s && s.Id == soa);
            grid.CurrentCell = row.Cells[0]; Pump(200);
            typeof(DataGridView).GetMethod("OnCellDoubleClick", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(grid, new object[] { new DataGridViewCellEventArgs(0, row.Index) });
            Pump(900);
            var form = FieldOf<Panel>(view, "pnlForm")!;
            if (!form.Visible) { host.Close(); return "double-click did not open the statement"; }
            if (!(bool)typeof(StatementOfAccountView).GetField("soaViewOnly", LnF)!.GetValue(view)!) bad.Add("not in view-only mode");
            if (FieldOf<Button>(view, "btnSaveSoa")!.Visible) bad.Add("Save is shown");
            foreach (int step in new[] { 1, 2, 3 })
            {
                view.GoToStep(step); Pump(250);
                foreach (var c in Descend(form).Where(c => c.Visible))
                {
                    string nm = c.Name.Length > 0 ? c.Name : c.GetType().Name;
                    switch (c)
                    {
                        case TextBox t when !t.ReadOnly && t.Enabled && t.Parent is not DataGridView: bad.Add($"step {step}: text box {nm} can be typed in"); break;
                        case ComboBox cb when cb.Enabled: bad.Add($"step {step}: combo {nm} is enabled"); break;
                        case DateTimePicker dp when dp.Enabled: bad.Add($"step {step}: date {nm} is enabled"); break;
                        case CheckBox ck when ck.Enabled: bad.Add($"step {step}: tick box {nm} ('{ck.Text}') is enabled"); break;
                        case NumericUpDown nu when !nu.ReadOnly && nu.Enabled: bad.Add($"step {step}: number {nm} can be typed in"); break;
                        case DataGridView dg when dg.Name != "gridSoaHistory" && !dg.ReadOnly && dg.Name != "gridPicker": bad.Add($"step {step}: grid {nm} is not read only"); break;
                    }
                }
            }
            string lockText = FieldOf<Label>(view, "lblSoaViewOnly")!.Text;
            if (!lockText.StartsWith("This statement is saved and locked. To correct it, cancel it (its trips go back to For Statement of Account) and make a new one."))
                bad.Add("lock text: '" + lockText + "'");
            view.GoToStep(3); Pump(250);
            if (!FieldOf<Label>(view, "lblSoaViewOnly")!.Visible && !Descend(form).OfType<Label>().Any(l => l.Visible && l.Text.StartsWith("This statement is saved and locked"))) bad.Add("the lock text is not shown on step 3");
            var print = FieldOf<Button>(view, "btnPrintDrawer")!;
            if (!print.Enabled) bad.Add("Print is disabled");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    // ------------------------------------------------------------------ 3. "Show notes / remarks on the print"

    private static void LnTickLooksRight(CheckBox tick, TextBox notes, string form, List<string> bad)
    {
        if (!tick.Visible) { bad.Add($"{form}: the tick box is not visible"); return; }
        if (!notes.Visible) bad.Add($"{form}: the notes box is not visible");
        if (tick.Text != "Show notes / remarks on the print") bad.Add($"{form}: tick text '{tick.Text}'");
        if (tick.Checked) bad.Add($"{form}: the tick is on by default");
        if (tick.Font.SizeInPoints < 11.9f) bad.Add($"{form}: tick font {tick.Font.SizeInPoints:0.##} pt");
        int need = TextRenderer.MeasureText(tick.Text, tick.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width;
        if (tick.Width < need + 16) bad.Add($"{form}: the tick text is clipped (width {tick.Width}, text {need})");
        if (tick.Height < tick.Font.Height) bad.Add($"{form}: the tick box is too short ({tick.Height})");
        // right beside or under the notes box: same container, below it and close
        var pt = tick.PointToScreen(Point.Empty); var pn = notes.PointToScreen(Point.Empty);
        int gap = pt.Y - (pn.Y + notes.Height);
        if (gap < -2 || gap > 60) bad.Add($"{form}: the tick is not under the notes box (gap {gap})");
    }

    [Check]
    public static string NotesOnPrint_TickBox_OnFourForms()
    {
        var (soa, _, _) = LnStatementWithInvoice();
        var bad = new List<string>();
        // statement form
        RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            typeof(StatementOfAccountView).GetMethod("OpenNewStatement", LnF)!.Invoke(view, null); Pump(500);
            view.GoToStep(3); Pump(300);
            var box = FieldOf<NotesOnPrintKit.Block>(view, "soaNotesBox");
            if (box == null) bad.Add("statement: no notes box");
            else LnTickLooksRight(box.Tick, box.Text, "statement", bad);
            host.Close();
            return "";
        });
        // service invoice form
        RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (hub, view, host) = IfcHub();
            using var _ = host;
            typeof(BillingView).GetMethod("OpenNewRecordForm", LnF)!.Invoke(view, null); Pump(500);
            view.GoToStep(2); Pump(300);
            var box = FieldOf<NotesOnPrintKit.Block>(view, "billNotes");
            if (box == null) bad.Add("invoice: no notes box");
            else LnTickLooksRight(box.Tick, box.Text, "service invoice", bad);
            host.Close();
            return "";
        });
        // collection receipt form
        RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var (view, host) = CwMakeView();
            using var _ = host;
            typeof(CollectionView).GetMethod("LoadData", LnF)!.Invoke(view, null);
            typeof(CollectionView).GetMethod("OpenNewRecordForm", LnF)!.Invoke(view, null); Pump(400);
            view.GoToStep(2); Pump(300);
            var tick = FieldOf<CheckBox>(view, "chkReceiptNotesOnPrint"); var notes = FieldOf<TextBox>(view, "txtNotes");
            if (tick == null || notes == null) bad.Add("receipt: no notes box or tick");
            else LnTickLooksRight(tick, notes, "collection receipt", bad);
            host.Close();
            return "";
        });
        // trip report form
        Fresh();
        int id = P4DeliveryWithStores();
        string no = NumberOf(id);
        RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new P4Boxes();
            var (view, host) = TwMakeView();
            typeof(TripReportView).GetMethod("OpenNewTripReport", NonPub)!.Invoke(view, null); Pump(500);
            PickMain(view, no); Pump(300);
            view.GoToStep(1); Pump(300);
            var tick = FieldOf<CheckBox>(view, "chkTripRemarksOnPrint"); var notes = FieldOf<TextBox>(view, "txtRemarks");
            if (tick == null || notes == null) bad.Add("trip report: no remarks box or tick");
            else
            {
                LnTickLooksRight(tick, notes, "trip report", bad);
                var card = TwPanel(view, "pnlStep1Stores");
                bool inCard = false; for (Control? p = notes; p != null; p = p.Parent) if (p == card) inCard = true;
                if (!inCard) bad.Add("trip report: the Remarks box is not in the stores card on step 1");
            }
            host.Close();
            return "";
        });
        return string.Join("; ", bad);
    }

    private static string LnPrint(PrintFormDef def) => def.Body(def.Defaults);

    private static void LnCheckPrint(string what, string htmlOn, string htmlOff, List<string> bad)
    {
        if (!htmlOn.Contains(LnNote)) bad.Add($"{what}: the print with the tick ON does not show the note");
        if (!htmlOn.Contains("Notes / Remarks")) bad.Add($"{what}: the print with the tick ON has no Notes / Remarks heading");
        if (htmlOff.Contains(LnNote)) bad.Add($"{what}: the print with the tick OFF still shows the note");
        if (htmlOff.Contains("Notes / Remarks")) bad.Add($"{what}: the print with the tick OFF still has a Notes / Remarks heading");
    }

    [Check]
    public static string NotesOnPrint_FlagSaved_AndPrintFollowsIt()
    {
        Fresh(); RunBackfill(); LockClient();
        SignInAsAdmin();
        var bad = new List<string>();

        // ---- statement + service invoice: two statements, one with the tick on, one off
        int[] soas = new int[2]; int[] invs = new int[2];
        for (int k = 0; k < 2; k++)
        {
            bool on = k == 0;
            int d = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d);
            var t = SoaTotals.From(6000m, 300m);
            var soa = new StatementOfAccount { ClientName = "CLIENT A", PeriodCovered = "2026-11-01 to 2026-11-09", IssueDate = DateTime.Today, DeliveryType = "REF", TotalSalesVatInc = t.TotalSales, VatAmount = t.Vat, NetOfVat = t.NetOfVat, FuelSurchargeTotal = t.Fuel, WithholdingTax = t.Withholding, TotalAmount = t.Due, SoaType = SoaTypes.Normal, Notes = LnNote, ShowNotesOnPrint = on };
            soas[k] = MJdatabase.SaveStatementOfAccount(soa, new List<StatementOfAccountItem> { SoaLine(d, 6000m, 300m) });
            var saved = MJdatabase.GetNotesOnPrint("StatementsOfAccount", soas[k]);
            if (saved.Show != on || saved.Notes != LnNote) bad.Add($"statement {k}: saved ({saved.Notes}, {saved.Show}) not ({LnNote}, {on})");
            var inv = MJdatabase.SaveInvoiceForSoa(soas[k], "SI-77" + (10 + k), notes: LnNote, showNotesOnPrint: on);
            invs[k] = inv.Id;
            var si = MJdatabase.GetNotesOnPrint("Invoices", inv.Id);
            if (si.Show != on || si.Notes != LnNote) bad.Add($"invoice {k}: saved ({si.Notes}, {si.Show}) not ({LnNote}, {on})");
        }
        string SoaHtml(int id) => LnPrint(PrintForms.StatementOfAccount(MJdatabase.GetStatementOfAccountById(id)!, MJdatabase.GetStatementOfAccountItems(id)));
        LnCheckPrint("statement", SoaHtml(soas[0]), SoaHtml(soas[1]), bad);
        string InvHtml(int id) { var i = MJdatabase.GetInvoices().First(x => x.Id == id); return LnPrint(PrintForms.ServiceInvoiceSheet("Service invoice", "", new[] { ("Invoice no.", i.InvoiceNumber), ("Client", i.ClientName) }, i)); }
        LnCheckPrint("service invoice", InvHtml(invs[0]), InvHtml(invs[1]), bad);

        // ---- collection receipt: the same statements are paid, one receipt each
        var rc = new CollectionReceipt[2];
        for (int k = 0; k < 2; k++)
        {
            var rows = MJdatabase.SaveOneReceipt("98" + (10 + k), TargetFor(soas[k]), "Cash", "", LnNote, showNotesOnPrint: k == 0);
            rc[k] = MJdatabase.GetReceiptRows("98" + (10 + k)).First();
            var sv = MJdatabase.GetNotesOnPrint("CollectionReceipts", rc[k].Id);
            if (sv.Show != (k == 0) || sv.Notes != LnNote) bad.Add($"receipt {k}: saved ({sv.Notes}, {sv.Show})");
        }
        string RcHtml(int k) => LnPrint(PrintForms.CollectionReceipt(MJdatabase.GetReceiptRows("98" + (10 + k)).First()));
        LnCheckPrint("collection receipt", RcHtml(0), RcHtml(1), bad);

        // ---- trip report: two reports
        var trips = new int[2];
        for (int k = 0; k < 2; k++)
        {
            int d = Seed.Delivery(client: "CLIENT B"); Seed.TripReport(d); trips[k] = d;
            var tr = MJdatabase.GetTripReports().First(x => x.DeliveryId == d);
            tr.Remarks = LnNote; tr.ShowNotesOnPrint = k == 0;
            MJdatabase.SaveTripReport(tr);
            var sv = MJdatabase.GetNotesOnPrint("TripReports", tr.Id);
            if (sv.Show != (k == 0) || sv.Notes != LnNote) bad.Add($"trip report {k}: saved ({sv.Notes}, {sv.Show})");
        }
        string TrHtml(int d)
        {
            var del = MJdatabase.GetDeliveryById(d)!; var tr = MJdatabase.GetTripReports().First(x => x.DeliveryId == d);
            return LnPrint(PrintForms.TripReport(del, tr, MJdatabase.GetOrBuildTripStopsForDelivery(del)));
        }
        LnCheckPrint("trip report", TrHtml(trips[0]), TrHtml(trips[1]), bad);

        // ---- a later save that does not mention the tick leaves it as it was
        var again = MJdatabase.GetTripReports().First(x => x.DeliveryId == trips[0]);
        again.ShowNotesOnPrint = null; MJdatabase.SaveTripReport(again);
        if (!MJdatabase.GetNotesOnPrint("TripReports", again.Id).Show) bad.Add("a save with no tick value switched the saved tick off");
        return string.Join("; ", bad);
    }
}
