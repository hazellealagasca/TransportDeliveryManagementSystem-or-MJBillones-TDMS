using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 7: the Sign-off (Prepared by *, Received by 1 / 2) is on the Statement of Account's last step ("Check &amp; save") and no longer on the new
/// service invoice; the names are saved with the statement and print on it. The invoice pick list takes one statement at a time and a click on a row goes on.
/// </summary>
public static partial class Checks
{
    [Check]
    public static string SoaSignOff_OnStatement_NotOnInvoice()
    {
        int trip = SfReadyTrip();
        var bad = new List<string>();
        string r1 = RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (view, host) = LockOpen();
            using var _ = host;
            var b = new List<string>();
            var T = typeof(StatementOfAccountView);
            T.GetMethod("OpenNewStatement", SfF)!.Invoke(view, null); Pump(500);
            var names = (string[])T.GetField("SoaStepNames", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
            if (names[^1] != "Check & save") b.Add("last step is named " + names[^1]);
            view.GoToStep(1); Pump(200);
            var prep = FieldOf<TextBox>(view, "txtPreparedBy")!; var r1 = FieldOf<TextBox>(view, "txtReceivedBy1")!; var r2 = FieldOf<TextBox>(view, "txtReceivedBy2")!;
            if (prep.Visible) b.Add("Sign-off shows on step 1");
            T.GetMethod("SetClientQuietly", SfF)!.Invoke(view, new object[] { "CLIENT A" }); Pump(700);
            T.GetMethod("AutoFillClientDetails", SfF)!.Invoke(view, null);
            T.GetMethod("AddDeliveriesToStatement", SfF)!.Invoke(view, new object[] { new List<Delivery> { MJdatabase.GetDeliveryById(trip)! } }); Pump(500);
            var grid = FieldOf<DataGridView>(view, "gridItems")!;
            foreach (DataGridViewRow r in grid.Rows) { if (r.IsNewRow) continue; r.Cells["colDr"].Value = "123456"; r.Cells["colAmount"].Value = "6000.00"; r.Cells["colFuel"].Value = "300.00"; }
            Pump(500);
            view.GoToStep(3); Pump(300);
            if (!prep.Visible || !r1.Visible || !r2.Visible) b.Add("the Sign-off fields are not visible on the last step");
            if (!Descend(view).OfType<Label>().Any(l => l.Visible && l.Text.StartsWith("Prepared by") && l.Text.Contains('*'))) b.Add("Prepared by is not marked required");
            if (prep.Text != "Verify") b.Add($"Prepared by is '{prep.Text}', not the signed-in user");
            prep.Text = ""; Pump(200);
            T.GetMethod("BtnSaveSoa_Click", SfF)!.Invoke(view, new object?[] { null, EventArgs.Empty }); Pump(700);
            if (Long("SELECT COUNT(*) FROM StatementsOfAccount") != 0) b.Add("a statement was saved without Prepared by");
            prep.Text = "Maria Billing"; r1.Text = "Carla Accountant"; r2.Text = "Dino Accountant"; Pump(200);
            T.GetMethod("BtnSaveSoa_Click", SfF)!.Invoke(view, new object?[] { null, EventArgs.Empty }); Pump(900);
            if (Long("SELECT COUNT(*) FROM StatementsOfAccount") != 1) b.Add("the statement was not saved: " + string.Join(" | ", boxes.Boxes));
            return string.Join("; ", b);
        });
        if (r1.Length > 0) bad.Add(r1);
        int soaId = (int)Long("SELECT Id FROM StatementsOfAccount ORDER BY Id DESC LIMIT 1");
        var soa = soaId > 0 ? MJdatabase.GetStatementOfAccountById(soaId) : null;
        if (soa == null || soa.PreparedBy != "Maria Billing" || soa.ReceivedBy1 != "Carla Accountant" || soa.ReceivedBy2 != "Dino Accountant")
            bad.Add($"names on the statement: '{soa?.PreparedBy}' / '{soa?.ReceivedBy1}' / '{soa?.ReceivedBy2}'");
        if (soa != null)
        {
            var pd = PrintForms.StatementOfAccount(soa, MJdatabase.GetStatementOfAccountItems(soaId)); string html = PrintKit.Page(pd, pd.Defaults, false);
            foreach (var n in new[] { "Maria Billing", "Carla Accountant", "Dino Accountant" }) if (!html.Contains(n)) bad.Add("the statement print lacks " + n);
        }
        if (bad.Count > 0) return string.Join("; ", bad);
        // the new service invoice has no Sign-off and leaves the statement's names alone
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (hub, view, host) = IfcHub();
            var b = new List<string>();
            var T = typeof(BillingView);
            T.GetMethod("OpenNewRecordForm", IwF)!.Invoke(view, null); Pump(500);
            FieldOf<ComboBox>(view, "cbSoa")!.SelectedIndex = 0; Pump(400);
            FieldOf<TextBox>(view, "txtInvoiceNumber")!.Text = "8861"; Pump(300);
            view.GoToStep(1); Pump(200);
            if (!view.TryNextStep()) b.Add("Next refused on step 1");
            Pump(300);
            foreach (var n in new[] { "txtBillPreparedBy", "txtBillReceivedBy1", "txtBillReceivedBy2" }) if (FieldOf<TextBox>(view, n) is { Parent: not null, Visible: true }) b.Add(n + " is visible on the invoice");
            if (Descend(view).OfType<Label>().Any(l => l.Visible && (l.Text == "Sign-off" || l.Text.StartsWith("Prepared by")))) b.Add("a Sign-off heading or Prepared by caption is on the invoice");
            T.GetMethod("BtnSave_Click", IwF)!.Invoke(view, new object?[] { null, EventArgs.Empty }); Pump(900);
            if (Long("SELECT COUNT(*) FROM Invoices WHERE InvoiceNumber='8861'") != 1) b.Add("the invoice was not issued without a Prepared by: " + string.Join(" | ", boxes.Boxes));
            var after = MJdatabase.GetStatementOfAccountById(soaId)!;
            if (after.PreparedBy != "Maria Billing" || after.ReceivedBy1 != "Carla Accountant") b.Add($"the invoice changed the statement's names: '{after.PreparedBy}' / '{after.ReceivedBy1}'");
            host.Close();
            return string.Join("; ", b);
        });
    }

    [Check]
    public static string InvoicePick_SingleSelect_RowClickProceeds()
    {
        Fresh(); RunBackfill();
        MJdatabase.SaveClient(new ClientCompany { CompanyName = "CLIENT A", TIN = LockTin, Address = LockAddress });
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int b2 = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(b2);
        int s1 = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        int s2 = SaveSoaFor("CLIENT A", (b2, 5000m, 0m));
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (hub, view, host) = IfcHub();
            var bad = new List<string>();
            var panel = FieldOf<WaitingListPanel>(view, "billWaiting")!;
            panel.RefreshData(); Pump(300);
            var grid = Descend(panel).OfType<DataGridView>().First();
            var btn = Descend(panel).OfType<Button>().First(x => x.Text == "Create Service Invoice");
            var click = typeof(WaitingListPanel).GetMethod("Grid_CellClick", BindingFlags.Instance | BindingFlags.NonPublic)!;
            int pick = grid.Columns["colPick"]!.Index;
            if (grid.Rows.Count < 2) return "expected 2 waiting statements, found " + grid.Rows.Count;
            bool Ticked(int r) => grid.Rows[r].Cells[pick].Value is true;
            var form = FieldOf<Panel>(view, "pnlForm")!;
            if (btn.Enabled) bad.Add("the button is enabled with nothing ticked");
            click.Invoke(panel, new object[] { grid, new DataGridViewCellEventArgs(pick, 0) });
            if (!Ticked(0) || Ticked(1)) bad.Add("ticking the first row did not tick only it");
            if (!btn.Enabled) bad.Add("the button is still disabled with one ticked");
            click.Invoke(panel, new object[] { grid, new DataGridViewCellEventArgs(pick, 1) });
            if (Ticked(0) || !Ticked(1)) bad.Add("ticking the second row did not untick the first");
            if (form.Visible) bad.Add("a tick alone opened the invoice");
            click.Invoke(panel, new object[] { grid, new DataGridViewCellEventArgs(pick, 1) });
            if (Ticked(0) || Ticked(1) || btn.Enabled) bad.Add("ticking again did not clear the selection");
            // a click anywhere else on a row goes straight to that statement's invoice
            var row0 = (WaitingSoaRow)grid.Rows[0].Tag!;
            click.Invoke(panel, new object[] { grid, new DataGridViewCellEventArgs(2, 0) }); Pump(800);
            if (!form.Visible) bad.Add("a row click did not open the invoice form");
            var cb = FieldOf<ComboBox>(view, "cbSoa")!;
            if (!(cb.Text ?? "").Contains(row0.SoaNumber)) bad.Add($"the form is not on {row0.SoaNumber}: '{cb.Text}'");
            host.Close();
            return string.Join("; ", bad);
        });
    }
}
