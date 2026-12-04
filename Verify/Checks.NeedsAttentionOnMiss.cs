using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 5: "Needs attention" shows only after the person has tried to move on (Next, or Complete / Issue / Save) with something missing.
/// A new form shows no problem list, no "to fix" in the header strip or the bottom bar, and its main button is enabled.
/// The first failed try shows the list (and the counts), tints the missing fields, focuses the first one and saves nothing; the list then updates
/// live. Opening or closing the form hides it again. The receipt form shows TOTAL AMOUNT DUE once (in the totals table).
/// </summary>
public static partial class Checks
{
    private const BindingFlags NaF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    /// <summary>What a form shows about problems right now: "" when nothing does, else a list of what is showing.</summary>
    private static string NaShown(string tag, ValidationChecklist list, PaymentSummaryStrip strip, Label blocked, Button main)
    {
        var bad = new List<string>();
        if (list.Visible) bad.Add($"{tag}: the Needs attention list shows");
        if (strip.Revealed) bad.Add($"{tag}: the header strip shows its Validation cell");
        if (blocked.Visible) bad.Add($"{tag}: the bottom bar shows '{blocked.Text}'");
        if (!main.Enabled) bad.Add($"{tag}: the main button '{main.Text}' is disabled");
        return string.Join("; ", bad);
    }

    private static (CollectionView view, Form host, int soaId) NaReceipt()
    {
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int soaId = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        MJdatabase.SaveInvoiceForSoa(soaId, "SI-9811");
        var (view, host) = CwMakeView();
        typeof(CollectionView).GetMethod("LoadData", CwF)!.Invoke(view, null);
        typeof(CollectionView).GetMethod("OpenNewRecordForm", CwF)!.Invoke(view, null); Pump(400);
        return (view, host, soaId);
    }

    [Check]
    public static string NeedsAttention_HiddenAtStart_Receipt()
    {
        Fresh(); RunBackfill();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var (view, host, _) = NaReceipt();
            var bad = new List<string>();
            var list = FieldOf<ValidationChecklist>(view, "collChecklist")!; var strip = FieldOf<PaymentSummaryStrip>(view, "collStrip")!;
            var blocked = FieldOf<Label>(view, "lblCollBlocked")!; var save = FieldOf<Button>(view, "btnSave")!;
            var pick = FieldOf<ComboBox>(view, "cbInvoice")!;
            if (!FieldOf<Panel>(view, "pnlForm")!.Visible) bad.Add("the receipt form did not open");
            string r = NaShown("step 1", list, strip, blocked, save); if (r.Length > 0) bad.Add(r);
            if (pick.Items.Count == 0) bad.Add("no statement is waiting for payment (seed problem)"); else { pick.SelectedIndex = 0; Pump(500); }
            view.TryNextStep(); Pump(400);
            if (view.CurrentWizardStep != 2) bad.Add("Next did not reach step 2");
            Pump(500);
            r = NaShown("step 2", list, strip, blocked, save); if (r.Length > 0) bad.Add(r);
            if (!save.Visible) bad.Add("Complete / Issue Receipt is not shown on step 2");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string NeedsAttention_HiddenAtStart_Invoice()
    {
        Fresh(); RunBackfill();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var (view, host) = IwMakeView();
            var bad = new List<string>();
            typeof(BillingView).GetMethod("OpenNewRecordForm", IwF)!.Invoke(view, null); Pump(500);
            var list = FieldOf<ValidationChecklist>(view, "billChecklist")!; var strip = FieldOf<PaymentSummaryStrip>(view, "billStrip")!;
            var blocked = FieldOf<Label>(view, "lblBillBlocked")!; var save = FieldOf<Button>(view, "btnSave")!;
            string r = NaShown("step 1", list, strip, blocked, save); if (r.Length > 0) bad.Add(r);
            FieldOf<TextBox>(view, "txtInvoiceNumber")!.Text = "9812"; Pump(300);
            var cbSoa = FieldOf<ComboBox>(view, "cbSoa")!;
            if (cbSoa.Items.Count == 0) bad.Add("no statement is waiting for an invoice (seed problem)"); else { cbSoa.SelectedIndex = 0; Pump(500); }
            view.TryNextStep(); Pump(400);
            if (view.CurrentWizardStep != 2) bad.Add("Next did not reach step 2");
            r = NaShown("step 2", list, strip, blocked, save); if (r.Length > 0) bad.Add(r);
            if (!save.Visible) bad.Add("Issue invoice is not shown on step 2");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string NeedsAttention_HiddenAtStart_Statement()
    {
        Fresh(); RunBackfill(); LockClient();
        Seed.TripReport(Seed.Delivery(client: "CLIENT A"));
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var (view, host) = LockOpen();
            var bad = new List<string>();
            typeof(StatementOfAccountView).GetMethod("OpenNewStatement", SwF)!.Invoke(view, null); Pump(500);
            var list = FieldOf<ValidationChecklist>(view, "soaChecklist")!; var strip = FieldOf<PaymentSummaryStrip>(view, "soaStrip")!;
            var blocked = FieldOf<Label>(view, "lblSaveBlocked")!; var save = FieldOf<Button>(view, "btnSaveSoa")!;
            foreach (int s in new[] { 1, 2, 3 })
            {
                view.GoToStep(s); Pump(300);
                string r = NaShown("step " + s, list, strip, blocked, save); if (r.Length > 0) bad.Add(r);
            }
            if (!save.Visible) bad.Add("Save is not shown on step 3");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string NeedsAttention_ShownAfterFailedSave_Receipt()
    {
        Fresh(); RunBackfill();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var (view, host, _) = NaReceipt();
            var T = typeof(CollectionView);
            var bad = new List<string>();
            var list = FieldOf<ValidationChecklist>(view, "collChecklist")!; var strip = FieldOf<PaymentSummaryStrip>(view, "collStrip")!;
            var blocked = FieldOf<Label>(view, "lblCollBlocked")!; var save = FieldOf<Button>(view, "btnSave")!;
            var pick = FieldOf<ComboBox>(view, "cbInvoice")!; var no = FieldOf<TextBox>(view, "txtReceiptNo")!;
            pick.SelectedIndex = 0; Pump(500);
            view.TryNextStep(); Pump(400);
            long before = Long("SELECT COUNT(*) FROM CollectionReceipts");
            int boxN = boxes.Boxes.Count;
            no.Text = ""; Pump(400);
            save.PerformClick(); Pump(500);
            if (!list.Visible) bad.Add("the list did not show after a failed Complete");
            if (!list.Checks.Any(c => !c.Passed && c.Text.Contains("Collection Receipt No."))) bad.Add("the list has no Collection Receipt No. line: " + string.Join(" | ", list.Checks.Where(c => !c.Passed).Select(c => c.Text)));
            if (!strip.Revealed) bad.Add("the header did not show its to-fix count");
            if (!blocked.Visible || !blocked.Text.Contains("to fix")) bad.Add($"the bottom bar did not show its to-fix count (visible {blocked.Visible}, '{blocked.Text}')");
            if (!MissingInput.IsMarked(no)) bad.Add("the missing Receipt No. is not marked");
            if (!boxes.Boxes.Skip(boxN).Any(m => m.Contains("Collection Receipt No"))) bad.Add("no bubble for the missing number: " + string.Join(" | ", boxes.Boxes.Skip(boxN)));
            if (Long("SELECT COUNT(*) FROM CollectionReceipts") != before) bad.Add("a receipt was saved with the number missing");
            if (!save.Enabled) bad.Add("Complete is disabled after the failed try");
            // live from then on: typing a number takes its line off the list
            int failed = list.Failed;
            no.Text = "9821"; Pump(700);
            if (list.Failed >= failed) bad.Add($"the list did not update live ({failed} -> {list.Failed})");
            if (!list.Visible) bad.Add("the list hid again while fixing");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string NeedsAttention_ResetsOnReopen()
    {
        Fresh(); RunBackfill();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var (view, host, _) = NaReceipt();
            var T = typeof(CollectionView);
            var bad = new List<string>();
            var list = FieldOf<ValidationChecklist>(view, "collChecklist")!; var strip = FieldOf<PaymentSummaryStrip>(view, "collStrip")!;
            var blocked = FieldOf<Label>(view, "lblCollBlocked")!; var save = FieldOf<Button>(view, "btnSave")!;
            var pick = FieldOf<ComboBox>(view, "cbInvoice")!;
            pick.SelectedIndex = 0; Pump(500);
            view.TryNextStep(); Pump(400);
            save.PerformClick(); Pump(500);
            if (!list.Visible || !strip.Revealed) bad.Add("the failed Complete did not reveal the list (seed problem)");
            view.DiscardAndCloseForm(); Pump(300);
            if (list.Revealed || strip.Revealed) bad.Add("closing the form left the list revealed");
            T.GetMethod("OpenNewRecordForm", CwF)!.Invoke(view, null); Pump(500);
            string r = NaShown("reopened", list, strip, blocked, save); if (r.Length > 0) bad.Add(r);
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string ReceiptForm_TotalAmountDue_ShownOnce()
    {
        Fresh(); RunBackfill();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int soaId = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        MJdatabase.SaveInvoiceForSoa(soaId, "SI-9831");
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var (view, host) = CwMakeView();
            var bad = new List<string>();
            view.PrefillForSoa(soaId); Pump(600);
            var totals = FieldOf<Control>(view, "collTotals")!; var card = FieldOf<ReceiptDetailsCard>(view, "linkedCard")!;
            view.GoToStep(1); Pump(300);
            int shown = (totals.Visible ? 1 : 0) + (card.Visible && card.ShowsTotal ? 1 : 0);
            if (shown != 1) bad.Add($"TOTAL AMOUNT DUE shows {shown} times (totals table {totals.Visible}, card block {card.ShowsTotal})");
            if (!totals.Visible) bad.Add("the totals table is not shown for a statement");
            host.Close();
            return string.Join("; ", bad);
        });
    }
}
