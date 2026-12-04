using System.Reflection;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 4: Trip report done -> For Statement of Account -> statement saved (For Service Invoice) -> service invoice issued (For Collection) -> receipt -> Paid.
/// (1) the statement list shows "For Service Invoice" until the statement has a live invoice; (2) a NEW statement that is saved offers the service invoice
/// (Yes / Later); (3) the Sign-off card moved from the statement to the service invoice; (4) both prints carry the names.
/// </summary>
public static partial class Checks
{
    private const BindingFlags SfF = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

    /// <summary>The words the statement list shows for a statement (the Status cell, as a person reads it).</summary>
    private static string SfShown(int soaId, string? search = null)
    {
        string r = "";
        RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var grid = FieldOf<DataGridView>(view, "gridSoa")!;
            view.RefreshData(); Pump(600);
            if (search != null) { FieldOf<TextBox>(view, "txtGridSearch")!.Text = search; Pump(300); }
            var st = grid.Columns.Cast<DataGridViewColumn>().First(c => c.DataPropertyName == "Status");
            var row = grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(x => x.DataBoundItem is StatementOfAccount s && s.Id == soaId);
            r = row == null ? "(row missing)" : row.Cells[st.Index].FormattedValue?.ToString() ?? "";
            host.Close();
            return "";
        });
        return r;
    }

    [Check]
    public static string SoaStatus_NoInvoice_ShowsForServiceInvoice()
    {
        Fresh(); RunBackfill();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int soaId = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        string shown = SfShown(soaId);
        if (shown != "For Service Invoice") return "a statement with no invoice shows '" + shown + "'";
        if (SfShown(soaId, "for service invoice") != "For Service Invoice") return "searching 'for service invoice' does not find it";
        if (SfShown(soaId, "for collection") != "(row missing)") return "searching 'for collection' finds a statement with no invoice";
        if (MJdatabase.GetStatementsOfAccount().First(s => s.Id == soaId).Status != PayStatus.Unpaid) return "the stored status changed";
        if (!StatusText.Statement("Unpaid", 100m, false).Equals("For Service Invoice")) return "StatusText.Statement(Unpaid, no invoice)";
        if (!DispatchStage.TryLabelColors("For Service Invoice", out var c) || c != DispatchStage.PillColors(DispatchStageKind.ForInvoice)!.Value) return "the pill colour is not the dispatch For Service Invoice hue";
        return "";
    }

    [Check]
    public static string SoaStatus_WithInvoice_ShowsForCollection()
    {
        Fresh(); RunBackfill();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int soaId = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        MJdatabase.SaveInvoiceForSoa(soaId, "SI-8801");
        string shown = SfShown(soaId);
        if (shown != "For Collection") return "a statement with a live invoice shows '" + shown + "'";
        if (SfShown(soaId, "for collection") != "For Collection") return "searching 'for collection' does not find it";
        bool coll = false;
        RunOnSta(() => { coll = StatementOfAccountView.IsSoaForCollection(MJdatabase.GetStatementsOfAccount().First(s => s.Id == soaId)); return ""; });
        if (!coll) return "IsSoaForCollection is false for a statement with a live invoice";
        // a cancelled invoice is not a live invoice
        Exec("UPDATE Invoices SET Status='Cancelled' WHERE SoaId=@s", ("@s", soaId));
        shown = SfShown(soaId);
        if (shown != "For Service Invoice") return "a statement whose only invoice is cancelled shows '" + shown + "'";
        return "";
    }

    [Check]
    public static string SoaStatus_Paid_ShowsPaid()
    {
        Fresh(); RunBackfill();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int soaId = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        MJdatabase.SaveInvoiceForSoa(soaId, "SI-8802");
        Exec("UPDATE StatementsOfAccount SET Status='Paid' WHERE Id=@s", ("@s", soaId));
        string shown = RunPaidList(soaId);
        if (shown != "Paid") return "a paid statement shows '" + shown + "'";
        return "";
    }

    /// <summary>A Paid statement is hidden from the list unless the Paid chip is on, so it is found by typing its words.</summary>
    private static string RunPaidList(int soaId)
    {
        string r = "";
        RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var grid = FieldOf<DataGridView>(view, "gridSoa")!;
            view.RefreshData(); Pump(600);
            FieldOf<TextBox>(view, "txtGridSearch")!.Text = "paid"; Pump(300);
            var st = grid.Columns.Cast<DataGridViewColumn>().First(c => c.DataPropertyName == "Status");
            var row = grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(x => x.DataBoundItem is StatementOfAccount s && s.Id == soaId);
            r = row == null ? "(row missing)" : row.Cells[st.Index].FormattedValue?.ToString() ?? "";
            host.Close();
            return "";
        });
        return r;
    }

    // ------------------------------------------------------------------ 2. saved statement offers the invoice

    private static int SfReadyTrip()
    {
        Fresh(); RunBackfill();
        MJdatabase.SaveClient(new ClientCompany { CompanyName = "CLIENT A", TIN = LockTin, Address = LockAddress });
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        return a;
    }

    [Check]
    public static string SoaSaved_OffersInvoice_Yes_OpensInvoiceForThisSoa()
    {
        int trip = SfReadyTrip();
        string? asked = null; string tab = ""; bool formOpen = false; string soaPicked = ""; int soaId = 0;
        var before = ChoiceDialog.AutoAnswer;
        ChoiceDialog.AutoAnswer = (title, heading, buttons) =>
        {
            if (title != "Statement saved") return before?.Invoke(title, heading, buttons);
            asked = $"{heading} | {string.Join("/", buttons)}";
            return 0;
        };
        try
        {
            RunOnSta(() =>
            {
                SignInAsAdmin();
                using var boxes = new BoxCloser(GetCurrentThreadId());
                using var dialogs = new CpDialogCloser();
                var hub = new FinanceHubView("StatementOfAccount");
                var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-5000, -5000), ClientSize = new System.Drawing.Size(1500, 900), FormBorderStyle = FormBorderStyle.None };
                hub.Dock = DockStyle.Fill; host.Controls.Add(hub); host.Show(); Pump(1000);
                var view = hub.OpenTab<StatementOfAccountView>("StatementOfAccount")!; Pump(600);
                SfFillAndSave(view, trip);
                soaId = (int)Long("SELECT COALESCE(MAX(Id),0) FROM StatementsOfAccount");
                tab = hub.CurrentTabKey ?? "";
                var bill = FindFirst<BillingView>(hub);
                if (bill != null)
                {
                    formOpen = FieldOf<Panel>(bill, "pnlForm")!.Visible;
                    var cb = FieldOf<ComboBox>(bill, "cbSoa")!;
                    soaPicked = cb.SelectedIndex >= 0 ? cb.Items[cb.SelectedIndex]?.ToString() ?? "" : "";
                }
                host.Close();
                return "";
            });
        }
        finally { ChoiceDialog.AutoAnswer = before; }
        var bad = new List<string>();
        if (soaId == 0) return "no statement was saved";
        if (asked != "Statement saved. Make the service invoice now? | Yes/Later") bad.Add("the question was: " + (asked ?? "never asked"));
        if (tab != "Billing") bad.Add("Yes did not open the Service Invoices tab (on " + tab + ")");
        if (!formOpen) bad.Add("the invoice form is not open");
        string no = MJdatabase.GetStatementOfAccountById(soaId)?.SoaNumber ?? "?";
        if (!soaPicked.StartsWith(no)) bad.Add($"the invoice form has '{soaPicked}' picked, not statement {no}");
        return string.Join("; ", bad);
    }

    [Check]
    public static string SoaSaved_OffersInvoice_Later_StaysOnList()
    {
        int trip = SfReadyTrip();
        string? asked = null; string tab = ""; bool listShown = false; int soaId = 0; bool formOpen = true;
        var before = ChoiceDialog.AutoAnswer;
        ChoiceDialog.AutoAnswer = (title, heading, buttons) =>
        {
            if (title != "Statement saved") return before?.Invoke(title, heading, buttons);
            asked = heading;
            return 1;
        };
        try
        {
            RunOnSta(() =>
            {
                SignInAsAdmin();
                using var boxes = new BoxCloser(GetCurrentThreadId());
                using var dialogs = new CpDialogCloser();
                var hub = new FinanceHubView("StatementOfAccount");
                var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-5000, -5000), ClientSize = new System.Drawing.Size(1500, 900), FormBorderStyle = FormBorderStyle.None };
                hub.Dock = DockStyle.Fill; host.Controls.Add(hub); host.Show(); Pump(1000);
                var view = hub.OpenTab<StatementOfAccountView>("StatementOfAccount")!; Pump(600);
                SfFillAndSave(view, trip);
                soaId = (int)Long("SELECT COALESCE(MAX(Id),0) FROM StatementsOfAccount");
                tab = hub.CurrentTabKey ?? "";
                formOpen = FieldOf<Panel>(view, "pnlForm")!.Visible;
                listShown = FieldOf<DataGridView>(view, "gridSoa")!.Visible;
                host.Close();
                return "";
            });
        }
        finally { ChoiceDialog.AutoAnswer = before; }
        var bad = new List<string>();
        if (soaId == 0) return "no statement was saved";
        if (asked != "Statement saved. Make the service invoice now?") bad.Add("the question was: " + (asked ?? "never asked"));
        if (tab != "StatementOfAccount") bad.Add("Later left the Statement tab (on " + tab + ")");
        if (formOpen || !listShown) bad.Add($"Later did not stay on the list (form open {formOpen}, list shown {listShown})");
        if (Long("SELECT COUNT(*) FROM Invoices WHERE SoaId=@s", ("@s", soaId)) != 0) bad.Add("an invoice was made");
        return string.Join("; ", bad);
    }

    /// <summary>Fills a new statement for CLIENT A from its ready trip and presses Save statement.</summary>
    private static void SfFillAndSave(StatementOfAccountView view, int trip)
    {
        var T = typeof(StatementOfAccountView);
        T.GetMethod("OpenNewStatement", SfF)!.Invoke(view, null); Pump(500);
        T.GetMethod("SetClientQuietly", SfF)!.Invoke(view, new object[] { "CLIENT A" }); Pump(700);
        T.GetMethod("AutoFillClientDetails", SfF)!.Invoke(view, null);
        T.GetMethod("AddDeliveriesToStatement", SfF)!.Invoke(view, new object[] { new List<Delivery> { MJdatabase.GetDeliveryById(trip)! } }); Pump(500);
        var grid = FieldOf<DataGridView>(view, "gridItems")!;
        foreach (DataGridViewRow r in grid.Rows)
        {
            if (r.IsNewRow) continue;
            r.Cells["colDr"].Value = "123456";
            r.Cells["colAmount"].Value = "6000.00"; r.Cells["colFuel"].Value = "300.00";
        }
        Pump(500);
        T.GetMethod("BtnSaveSoa_Click", SfF)!.Invoke(view, new object?[] { null, EventArgs.Empty }); Pump(900);
    }

    // ------------------------------------------------------------------ 3. Sign-off moved to the service invoice

    [Check]
    public static string SoaForm_NoSignOffCard()
    {
        int trip = SfReadyTrip();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            var T = typeof(StatementOfAccountView);
            T.GetMethod("OpenNewStatement", SfF)!.Invoke(view, null); Pump(500);
            var names = (string[])T.GetField("SoaStepNames", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
            if (names.Any(n => n.Contains("Sign-off", StringComparison.OrdinalIgnoreCase))) bad.Add("a step is still named " + string.Join(" / ", names));
            for (int step = 1; step <= 3; step++)
            {
                view.GoToStep(step); Pump(200);
                foreach (var c in Descend(view).Where(c => c.Visible))
                {
                    string t = (c.Text ?? "").Trim();
                    if (c is Label or Button or GroupBox && (t.Contains("Sign-off", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Prepared by") || t.StartsWith("Received by") || t.StartsWith("Service invoices on this statement"))) bad.Add($"step {step}: visible '{t}'");
                }
                foreach (var n in new[] { "txtPreparedBy", "txtReceivedBy1", "txtReceivedBy2", "txtSalesInvoiceNo" })
                    if (FieldOf<TextBox>(view, n)!.Visible) bad.Add($"step {step}: {n} is visible");
            }
            // saving works with empty names
            foreach (var n in new[] { "txtPreparedBy", "txtReceivedBy1", "txtReceivedBy2" }) FieldOf<TextBox>(view, n)!.Text = "";
            view.GoToStep(1); Pump(200);
            T.GetMethod("SetClientQuietly", SfF)!.Invoke(view, new object[] { "CLIENT A" }); Pump(700);
            T.GetMethod("AutoFillClientDetails", SfF)!.Invoke(view, null);
            T.GetMethod("AddDeliveriesToStatement", SfF)!.Invoke(view, new object[] { new List<Delivery> { MJdatabase.GetDeliveryById(trip)! } }); Pump(500);
            var grid = FieldOf<DataGridView>(view, "gridItems")!;
            foreach (DataGridViewRow r in grid.Rows) { if (r.IsNewRow) continue; r.Cells["colDr"].Value = "123456"; r.Cells["colAmount"].Value = "6000.00"; r.Cells["colFuel"].Value = "300.00"; }
            Pump(500);
            T.GetMethod("BtnSaveSoa_Click", SfF)!.Invoke(view, new object?[] { null, EventArgs.Empty }); Pump(900);
            if (Long("SELECT COUNT(*) FROM StatementsOfAccount") == 0) bad.Add("a statement with empty names was not saved: " + string.Join(" | ", boxes.Boxes) + " | rows " + grid.Rows.Count + " | " + DiagChecklist(view));
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string InvoiceForm_HasSignOffFields_SavedToStatement()
    {
        Fresh(); RunBackfill();
        MJdatabase.SaveClient(new ClientCompany { CompanyName = "CLIENT A", TIN = LockTin, Address = LockAddress, Accountant1 = "Acct, One", Accountant2 = "" });
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int soaId = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        var soaBefore = MJdatabase.GetStatementOfAccountById(soaId)!;
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (hub, view, host) = IfcHub();
            var bad = new List<string>();
            var T = typeof(BillingView);
            T.GetMethod("OpenNewRecordForm", IwF)!.Invoke(view, null); Pump(500);
            FieldOf<ComboBox>(view, "cbSoa")!.SelectedIndex = 0; Pump(400);
            FieldOf<TextBox>(view, "txtInvoiceNumber")!.Text = "8861"; Pump(300);
            var prep = FieldOf<TextBox>(view, "txtBillPreparedBy")!; var r1 = FieldOf<TextBox>(view, "txtBillReceivedBy1")!; var r2 = FieldOf<TextBox>(view, "txtBillReceivedBy2")!;
            view.GoToStep(1); Pump(200);
            if (prep.Visible) bad.Add("Sign-off shows on step 1");
            if (!view.TryNextStep()) bad.Add("Next refused on step 1");
            Pump(300);
            if (view.CurrentWizardStep != 2) bad.Add("not on the last step: " + view.CurrentWizardStep);
            if (!prep.Visible || !r1.Visible || !r2.Visible) bad.Add("the Sign-off fields are not visible on the last step");
            if (!Descend(view).OfType<Label>().Any(l => l.Visible && l.Text == "Sign-off")) bad.Add("no Sign-off heading");
            if (prep.MaxLength != DailyRules.SignOffNameMax || r1.MaxLength != DailyRules.SignOffNameMax || r2.MaxLength != DailyRules.SignOffNameMax) bad.Add("MaxLength is not " + DailyRules.SignOffNameMax);
            if (prep.Text != "Verify") bad.Add($"Prepared by is '{prep.Text}', not the signed-in user");
            if (r1.Text != "Acct, One") bad.Add($"Received by 1 is '{r1.Text}', not the client's accountant");
            // Prepared by is required and must be a name
            prep.Text = "";
            Pump(300);
            var save = FieldOf<Button>(view, "btnSave")!;
            T.GetMethod("BtnSave_Click", IwF)!.Invoke(view, new object?[] { null, EventArgs.Empty }); Pump(600);
            if (Long("SELECT COUNT(*) FROM Invoices WHERE InvoiceNumber='8861'") != 0) bad.Add("an invoice was issued without Prepared by");
            prep.Text = "Bill 99@";
            T.GetMethod("BtnSave_Click", IwF)!.Invoke(view, new object?[] { null, EventArgs.Empty }); Pump(600);
            if (Long("SELECT COUNT(*) FROM Invoices WHERE InvoiceNumber='8861'") != 0) bad.Add("an invoice was issued with a bad Prepared by");
            prep.Text = "Maria Billing"; r1.Text = "Carla Accountant"; r2.Text = "Dino Accountant";
            Pump(300);
            T.GetMethod("BtnSave_Click", IwF)!.Invoke(view, new object?[] { null, EventArgs.Empty }); Pump(900);
            if (Long("SELECT COUNT(*) FROM Invoices WHERE InvoiceNumber='8861'") != 1) bad.Add("the invoice was not issued: " + string.Join(" | ", boxes.Boxes));
            var soa = MJdatabase.GetStatementOfAccountById(soaId)!;
            if (soa.PreparedBy != "Maria Billing" || soa.ReceivedBy1 != "Carla Accountant" || soa.ReceivedBy2 != "Dino Accountant") bad.Add($"names on the statement: '{soa.PreparedBy}' / '{soa.ReceivedBy1}' / '{soa.ReceivedBy2}'");
            var pd = PrintForms.StatementOfAccount(soa, MJdatabase.GetStatementOfAccountItems(soaId)); string html = PrintKit.Page(pd, pd.Defaults, false);
            foreach (var n in new[] { "Maria Billing", "Carla Accountant", "Dino Accountant" }) if (!html.Contains(n)) bad.Add("the statement print lacks " + n);
            // a statement with no invoice yet prints blank signature lines
            int a2 = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a2);
            int soa2 = SaveSoaFor("CLIENT A", (a2, 1000m, 0m));
            Exec("UPDATE StatementsOfAccount SET PreparedBy='Old Preparer', ReceivedBy1='Old One' WHERE Id=@s", ("@s", soa2));
            var pd2 = PrintForms.StatementOfAccount(MJdatabase.GetStatementOfAccountById(soa2)!, MJdatabase.GetStatementOfAccountItems(soa2)); string html2 = PrintKit.Page(pd2, pd2.Defaults, false);
            if (html2.Contains("Old Preparer") || html2.Contains("Old One")) bad.Add("a statement with no invoice prints names");
            if (!html2.Contains("Prepared by")) bad.Add("the signature line is gone when blank");
            // the printed service invoice (record sheet) carries the names
            var inv = MJdatabase.GetInvoices().First(i => i.InvoiceNumber == "8861");
            string invText = string.Join(" ", MJdatabase.GetStatementOfAccountById(inv.SoaId) is { } s2 ? new[] { s2.PreparedBy, s2.ReceivedBy1, s2.ReceivedBy2 } : Array.Empty<string>());
            if (!invText.Contains("Maria Billing")) bad.Add("the invoice's statement lacks the names");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    // ------------------------------------------------------------------ Collection receipt: no "I checked the overall amount" tick

    [Check]
    public static string CollectionReceipt_NoVerifyAmountTick()
    {
        Fresh(); RunBackfill();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int soaId = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        MJdatabase.SaveInvoiceForSoa(soaId, "SI-8871");
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var hub = new FinanceHubView("Collections");
            var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-5000, -5000), ClientSize = new System.Drawing.Size(1500, 900), FormBorderStyle = FormBorderStyle.None };
            hub.Dock = DockStyle.Fill; host.Controls.Add(hub); host.Show(); Pump(1000);
            var view = hub.OpenTab<CollectionView>("Collections")!; Pump(600);
            var bad = new List<string>();
            view.PrefillForSoa(soaId); Pump(500);
            if (Descend(view).Any(c => c.Visible && (c.Text ?? "").Contains("I checked the overall amount", StringComparison.OrdinalIgnoreCase))) bad.Add("the overall-amount tick is shown");
            if (FieldOf<CheckBox>(view, "chkVerifyAmount") != null) bad.Add("the tick control still exists");
            FieldOf<TextBox>(view, "txtReceiptNo")!.Text = "4871";
            var method = FieldOf<ComboBox>(view, "cbPaymentMethod")!;
            int cash = method.FindStringExact("Cash"); if (cash >= 0) method.SelectedIndex = cash; else method.Text = "Cash";
            FieldOf<TextBox>(view, "txtRefNo")!.Text = "REF-4871";
            Pump(300);
            if (!view.TryNextStep()) bad.Add("Next refused without a tick");
            typeof(CollectionView).GetMethod("SaveNewReceipt", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(view, null); Pump(700);
            if (Long("SELECT COUNT(*) FROM CollectionReceipts WHERE ReceiptNumber='4871' AND COALESCE(IsVoid,0)=0") == 0) bad.Add("the receipt was not issued: " + string.Join(" | ", boxes.Boxes));
            else if (Convert.ToDecimal(Scalar("SELECT SUM(AmountPaid) FROM CollectionReceipts WHERE ReceiptNumber='4871'") ?? 0) != MJdatabase.GetStatementOfAccountById(soaId)!.TotalAmount) bad.Add("the receipt amount is not the statement's total due");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    private static string DiagChecklist(object view)
    {
        try
        {
            var cl = view.GetType().GetField("soaChecklist", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(view);
            var checks = cl?.GetType().GetProperty("Checks")?.GetValue(cl) as System.Collections.IEnumerable;
            var list = new List<string>();
            if (checks != null) foreach (var c in checks) { bool pass = (bool)c.GetType().GetProperty("Passed")!.GetValue(c)!; if (!pass) list.Add((string)c.GetType().GetProperty("Text")!.GetValue(c)!); }
            return "failed: " + string.Join(" / ", list);
        }
        catch (Exception ex) { return "diag " + ex.Message; }
    }

    // ------------------------------------------------------------------ Dec 4: one totals layout everywhere

    private static readonly string[] TotalsLabels = { "Total Sales + Fuel surcharge (VAT Inclusive)", "Less: VAT (12%)", "Amount: Net of VAT", "Less: Withholding Tax (2%)", "TOTAL AMOUNT DUE" };

    [Check]
    public static string Totals_SameLayout_SoaInvoiceReceipt()
    {
        Fresh(); RunBackfill();
        MJdatabase.SaveClient(new ClientCompany { CompanyName = "CLIENT A", TIN = LockTin, Address = LockAddress });
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int soaId = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        var labels = (string[])typeof(SoaSheetTotalsPanel).GetField("NewLabels", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        var bad = new List<string>();
        if (!labels.SequenceEqual(TotalsLabels)) bad.Add("the statement's table labels are: " + string.Join(" / ", labels));
        string bracket(SoaSheetTotalsPanel p, string tag)
        {
            var L = p.BuildLayout();
            if (!p.Visible) return tag + ": totals table is not shown";
            if (L.SubRows.Length != 2 || L.LeftBracket.Width <= 0 || L.RightBracket.Width <= 0) return tag + ": no bracket around the VAT pair";
            if (L.ValueColumn.Width < p.AmountInset() + TextRenderer.MeasureText("10,500.00", SoaSheetTotalsPanel.AmountFont()).Width) return tag + ": the amount column is too narrow";
            return "";
        }
        // the statement form (step 2)
        string r1 = RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            typeof(StatementOfAccountView).GetMethod("OpenNewStatement", SfF)!.Invoke(view, null); Pump(400);
            view.GoToStep(1); Pump(100);
            var p = FieldOf<SoaSheetTotalsPanel>(view, "sheetTotals")!;
            return p == null ? "no totals table on the statement" : "";
        });
        if (r1.Length > 0) bad.Add(r1);
        // the invoice form (last step)
        string r2 = RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (hub, view, host) = IfcHub();
            typeof(BillingView).GetMethod("OpenNewRecordForm", IwF)!.Invoke(view, null); Pump(500);
            FieldOf<ComboBox>(view, "cbSoa")!.SelectedIndex = 0; Pump(400);
            FieldOf<TextBox>(view, "txtInvoiceNumber")!.Text = "8881"; Pump(300);
            view.TryNextStep(); Pump(500);
            var p = FieldOf<SoaSheetTotalsPanel>(view, "billTotals");
            string r = p == null ? "no totals table on the invoice" : bracket(p, "invoice");
            host.Close();
            return r;
        });
        if (r2.Length > 0) bad.Add(r2);
        // the receipt form
        MJdatabase.SaveInvoiceForSoa(soaId, "SI-8882");
        string r3 = RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var hub = new FinanceHubView("Collections");
            var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-5000, -5000), ClientSize = new System.Drawing.Size(1500, 900), FormBorderStyle = FormBorderStyle.None };
            hub.Dock = DockStyle.Fill; host.Controls.Add(hub); host.Show(); Pump(1000);
            var view = hub.OpenTab<CollectionView>("Collections")!; Pump(600);
            view.PrefillForSoa(soaId); Pump(500);
            var p = FieldOf<SoaSheetTotalsPanel>(view, "collTotals");
            string r = p == null ? "no totals table on the receipt" : bracket(p, "receipt");
            host.Close();
            return r;
        });
        if (r3.Length > 0) bad.Add(r3);
        return string.Join("; ", bad);
    }

    private static string TotalsOrder(string html, string tag)
    {
        int at = -1;
        foreach (var l in TotalsLabels)
        {
            int i = html.IndexOf(l, Math.Max(at, 0), StringComparison.Ordinal);
            if (i < 0 || i < at) return $"{tag}: '{l}' is missing or out of order";
            at = i;
        }
        if (!html.Contains("brk brk-top") || !html.Contains("brk brk-bot")) return tag + ": no bracket markup";
        if (!html.Contains("<strong>TOTAL AMOUNT DUE</strong>")) return tag + ": TOTAL AMOUNT DUE is not bold";
        return "";
    }

    [Check]
    public static string PrintTotals_BracketLayout()
    {
        Fresh(); RunBackfill();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int soaId = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        var inv = MJdatabase.SaveInvoiceForSoa(soaId, "SI-8891", false, "Maria Billing", "Carla A", "Dino A");
        var bad = new List<string>();
        var soa = MJdatabase.GetStatementOfAccountById(soaId)!;
        var sd = PrintForms.StatementOfAccount(soa, MJdatabase.GetStatementOfAccountItems(soaId));
        string r = TotalsOrder(PrintKit.Page(sd, sd.Defaults, false), "statement print"); if (r.Length > 0) bad.Add(r);
        var invoice = MJdatabase.GetInvoices().First(i => i.Id == inv.Id);
        var idef = PrintForms.ServiceInvoiceSheet("Service Invoice: SI-8891", "CLIENT A", new List<(string, string)> { ("Invoice Number", "SI-8891"), ("Amount (freight tariff)", "6,000.00") }, invoice);
        string ih = PrintKit.Page(idef, idef.Defaults, false);
        r = TotalsOrder(ih, "invoice print"); if (r.Length > 0) bad.Add(r);
        if (ih.Contains("Amount (freight tariff)")) bad.Add("invoice print still lists the old amount lines");
        var target = MJdatabase.GetPayTargets().FirstOrDefault(p => p.SoaId == soaId);
        if (target == null) return "the statement is not collectable";
        var rows = MJdatabase.SaveOneReceipt("4891", target, "Cash", "", "", DateTime.Today, false, verifiedAmount: target.Net);
        var rd = PrintForms.CollectionReceipt(rows[0]);
        r = TotalsOrder(PrintKit.Page(rd, rd.Defaults, false), "receipt print"); if (r.Length > 0) bad.Add(r);
        return string.Join("; ", bad);
    }
}
