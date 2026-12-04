using System.Reflection;
using System.Runtime.CompilerServices;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 3: (1) no Clear form / Reset form button on the Trip report, Statement of Account, Service invoice and Collection receipt forms;
/// (2) every non-final wizard step says "Next →" (the last step keeps its save label);
/// (3) after an invoice is issued the app asks "Invoice issued. Make the collection receipt now?" (Yes / Later).
/// </summary>
public static partial class Checks
{
    /// <summary>Every check run answers the "Invoice issued" question with Later unless a check sets its own answer (the window would otherwise wait for a click).</summary>
    [ModuleInitializer]
    internal static void InstallInvoiceIssuedAutoAnswer()
    {
        ChoiceDialog.AutoAnswer = (title, heading, buttons) => (title == "Invoice issued" || title == "Statement saved") ? buttons.Length - 1 : null;
    }

    /// <summary>A retired button may still exist as an object; it counts only when it sits on a screen and shows.</summary>
    private static bool ClearShown(Button b) => b.Parent != null && b.Visible;

    private static string ClearLike(Control root, string tag)
    {
        var hits = VisibleButtonsIn(root).Where(b => b.Text.Contains("Clear", StringComparison.OrdinalIgnoreCase) || b.Text.Contains("Reset", StringComparison.OrdinalIgnoreCase)).Select(b => $"'{b.Text}' ({b.Name})").ToList();
        return hits.Count == 0 ? "" : $"{tag}: {string.Join(", ", hits)}";
    }

    private static string NextAndSaveOf(Control view, Button save, int steps, Action<int> go, string tag, params Button[] otherLastStep)
    {
        var bad = new List<string>();
        var next = view.Controls.Find("btnNext", true).OfType<Button>().First();
        for (int s = 1; s <= steps; s++)
        {
            go(s); Pump(250);
            if (s < steps)
            {
                if (!next.Visible || next.Text != "Next →") bad.Add($"{tag} step {s}: forward button reads '{next.Text}' (visible {next.Visible})");
                if (save.Visible) bad.Add($"{tag} step {s}: the save button is already shown");
            }
            else
            {
                if (next.Visible) bad.Add($"{tag} last step: Next is still shown");
                if (!save.Visible || save.Text.Length == 0 || save.Text.Contains("Next")) bad.Add($"{tag} last step: save button '{save.Text}' (visible {save.Visible})");
            }
        }
        return string.Join("; ", bad);
    }

    // ------------------------------------------------------------------ 1. no Clear form / Reset form

    [Check]
    public static string NoClearForm_TripReport()
    {
        Fresh();
        int id = P4DeliveryWithStores();
        string no = NumberOf(id);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new P4Boxes();
            var (view, host) = TwMakeView();
            typeof(TripReportView).GetMethod("OpenNewTripReport", NonPub)!.Invoke(view, null); Pump(500);
            PickMain(view, no);
            var form = FieldOf<Control>(view, "pnlForm") ?? view;
            var bad = new List<string>();
            foreach (int s in new[] { 1, 2 }) { view.GoToStep(s); Pump(250); string r = ClearLike(form, "trip report step " + s); if (r.Length > 0) bad.Add(r); }
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string NoClearForm_StatementOfAccount()
    {
        Fresh(); RunBackfill(); LockClient();
        Seed.TripReport(Seed.Delivery(client: "CLIENT A"));
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var (view, host) = LockOpen();
            typeof(StatementOfAccountView).GetMethod("OpenNewStatement", SwF)!.Invoke(view, null); Pump(500);
            var bad = new List<string>();
            foreach (int s in new[] { 1, 2, 3 }) { view.GoToStep(s); Pump(250); string r = ClearLike(view, "statement step " + s); if (r.Length > 0) bad.Add(r); }
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string NoClearForm_ServiceInvoice()
    {
        Fresh(); RunBackfill();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var (view, host) = IwMakeView();
            typeof(BillingView).GetMethod("OpenNewRecordForm", IwF)!.Invoke(view, null); Pump(500);
            var bad = new List<string>();
            foreach (int s in new[] { 1, 2 }) { view.GoToStep(s); Pump(250); string r = ClearLike(view, "invoice step " + s); if (r.Length > 0) bad.Add(r); }
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string NoClearForm_CollectionReceipt()
    {
        Fresh(); RunBackfill();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int soaId = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        MJdatabase.SaveInvoiceForSoa(soaId, "SI-9611");
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var (view, host) = CwMakeView();
            typeof(CollectionView).GetMethod("LoadData", CwF)!.Invoke(view, null);
            typeof(CollectionView).GetMethod("OpenNewRecordForm", CwF)!.Invoke(view, null); Pump(400);
            var bad = new List<string>();
            foreach (int s in new[] { 1, 2 }) { view.GoToStep(s); Pump(250); string r = ClearLike(view, "receipt step " + s); if (r.Length > 0) bad.Add(r); }
            host.Close();
            return string.Join("; ", bad);
        });
    }

    // ------------------------------------------------------------------ 2. "Next →" on every non-final step

    [Check]
    public static string WizardNext_StatementOfAccount()
    {
        Fresh(); RunBackfill(); LockClient();
        Seed.TripReport(Seed.Delivery(client: "CLIENT A"));
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var (view, host) = LockOpen();
            typeof(StatementOfAccountView).GetMethod("OpenNewStatement", SwF)!.Invoke(view, null); Pump(500);
            string r = NextAndSaveOf(view, FieldOf<Button>(view, "btnSaveSoa")!, 3, view.GoToStep, "statement");
            host.Close();
            return r;
        });
    }

    [Check]
    public static string WizardNext_ServiceInvoice()
    {
        Fresh(); RunBackfill();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var (view, host) = IwMakeView();
            typeof(BillingView).GetMethod("OpenNewRecordForm", IwF)!.Invoke(view, null); Pump(500);
            string r = NextAndSaveOf(view, FieldOf<Button>(view, "btnSave")!, 2, view.GoToStep, "invoice");
            host.Close();
            return r;
        });
    }

    [Check]
    public static string WizardNext_ServiceInvoice_ViewOnly_SaysNext()
    {
        Fresh(); RunBackfill();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int soaId = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        int inv = Seed.Invoice(0, 6321.43m, PayStatus.Unpaid, client: "CLIENT A", soaId: soaId);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (hub, view, host) = IfcHub();
            var invoice = IfcInvoice(inv);
            typeof(BillingView).GetMethod("BindInvoiceToForm", CpF)!.Invoke(view, new object[] { invoice });
            typeof(BillingView).GetMethod("OpenInvoiceFromList", CpF)!.Invoke(view, new object[] { invoice }); Pump(800);
            view.GoToStep(1); Pump(300);
            var next = view.Controls.Find("btnNext", true).OfType<Button>().First();
            var bad = new List<string>();
            if (!next.Visible || next.Text != "Next →") bad.Add($"view-only invoice step 1 reads '{next.Text}'");
            view.GoToStep(2); Pump(300);
            var collect = FieldOf<Button>(view, "btnCollectNow")!;
            if (!collect.Visible || !collect.Text.StartsWith("Collection receipt")) bad.Add($"view-only last step: Collection receipt button '{collect.Text}' (visible {collect.Visible})");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string WizardNext_CollectionReceipt()
    {
        Fresh(); RunBackfill();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int soaId = SaveSoaFor("CLIENT A", (a, 6000m, 300m));
        MJdatabase.SaveInvoiceForSoa(soaId, "SI-9621");
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var (view, host) = CwMakeView();
            typeof(CollectionView).GetMethod("LoadData", CwF)!.Invoke(view, null);
            typeof(CollectionView).GetMethod("OpenNewRecordForm", CwF)!.Invoke(view, null); Pump(400);
            string r = NextAndSaveOf(view, FieldOf<Button>(view, "btnSave")!, 2, view.GoToStep, "receipt");
            host.Close();
            return r;
        });
    }

    [Check]
    public static string WizardNext_TripReport()
    {
        Fresh();
        int id = P4DeliveryWithStores();
        string no = NumberOf(id);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new P4Boxes();
            var (view, host) = TwMakeView();
            typeof(TripReportView).GetMethod("OpenNewTripReport", NonPub)!.Invoke(view, null); Pump(500);
            PickMain(view, no);
            string r = NextAndSaveOf(view, FieldOf<Button>(view, "btnSave")!, 2, view.GoToStep, "trip report");
            host.Close();
            return r;
        });
    }

    // ------------------------------------------------------------------ 3. invoice issued: offer the collection receipt

    private static (int soaId, string no) IssuePrep(string no)
    {
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        return (SaveSoaFor("CLIENT A", (a, 6000m, 300m)), no);
    }

    /// <summary>Issues the statement's invoice through the Issue button; returns what the question looked like (null when it was never asked).</summary>
    private static string? IssueThroughTheForm(BillingView view, string number, int answer)
    {
        string? asked = null;
        var before = ChoiceDialog.AutoAnswer;
        ChoiceDialog.AutoAnswer = (title, heading, buttons) =>
        {
            if (title != "Invoice issued") return before?.Invoke(title, heading, buttons);
            asked = $"{heading} | {string.Join("/", buttons)}";
            return answer;
        };
        try
        {
            var T = typeof(BillingView);
            T.GetMethod("OpenNewRecordForm", IwF)!.Invoke(view, null); Pump(500);
            var cbSoa = FieldOf<ComboBox>(view, "cbSoa")!;
            cbSoa.SelectedIndex = 0; Pump(300);
            FieldOf<TextBox>(view, "txtInvoiceNumber")!.Text = number; Pump(400);
            T.GetMethod("BtnSave_Click", IwF)!.Invoke(view, new object?[] { null, EventArgs.Empty }); Pump(900);
        }
        finally { ChoiceDialog.AutoAnswer = before; }
        return asked;
    }

    [Check]
    public static string InvoiceIssued_AsksForReceipt_YesOpensReceiptWithInvoicePicked()
    {
        Fresh(); RunBackfill();
        var (soaId, _) = IssuePrep("8851");
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (hub, view, host) = IfcHub();
            var bad = new List<string>();
            string? asked = IssueThroughTheForm(view, "8851", 0);
            if (asked != "Invoice issued. Make the collection receipt now? | Yes/Later") bad.Add("the question was: " + (asked ?? "never asked"));
            long invId = Long("SELECT Id FROM Invoices WHERE InvoiceNumber='8851'");
            if (invId == 0) bad.Add("the invoice was not issued");
            if (hub.CurrentTabKey != "Collections") bad.Add("Yes did not open the Collection Receipts tab (on " + hub.CurrentTabKey + ")");
            var coll = FindFirst<CollectionView>(hub);
            if (coll == null) { host.Close(); return "no Collection Receipts tab"; }
            Pump(300);
            if (!FieldOf<Panel>(coll, "pnlForm")!.Visible) bad.Add("the new receipt form is not open");
            var cb = FieldOf<ComboBox>(coll, "cbInvoice")!;
            var targets = FieldOf<List<PayTarget>>(coll, "payTargets")!;
            if (cb.SelectedIndex < 0 || cb.SelectedIndex >= targets.Count) bad.Add($"no invoice picked in the dropdown (items {cb.Items.Count}, targets {targets.Count}, boxes: {string.Join(" / ", boxes.Boxes)})");
            else
            {
                var t = targets[cb.SelectedIndex];
                if (t.Invoices.Count != 1 || t.Invoices[0].Id != invId) bad.Add("the picked entry is not the invoice alone");
                if (FieldOf<Label>(coll, "lblFormHeader")!.Text != "New collection receipt") bad.Add("form header: " + FieldOf<Label>(coll, "lblFormHeader")!.Text);
            }
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string InvoiceIssued_AsksForReceipt_LaterStays()
    {
        Fresh(); RunBackfill();
        IssuePrep("8852");
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (hub, view, host) = IfcHub();
            var bad = new List<string>();
            string? asked = IssueThroughTheForm(view, "8852", 1);
            if (asked == null) bad.Add("the question was never asked");
            if (Long("SELECT COUNT(*) FROM Invoices WHERE InvoiceNumber='8852'") != 1) bad.Add("the invoice was not issued");
            if (hub.CurrentTabKey != "Billing") bad.Add("Later left the Billing tab (on " + hub.CurrentTabKey + ")");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string InvoiceIssued_YesPicksTheInvoiceAlone_NotItsWholeStatement()
    {
        Fresh(); RunBackfill();
        int d1 = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d1);
        int soa = SoaWithInvoice(d1, "SI-9801", 1000m, out int invA);
        int d2 = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d2);
        var second = InvoiceWithNumber(d2, "SI-9802", 500m); MJdatabase.SaveInvoice(second);
        Exec("UPDATE Invoices SET SoaId=@s WHERE Id=@i", ("@s", soa), ("@i", second.Id));
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (hub, view, host) = IfcHub();
            var bad = new List<string>();
            hub.StartReceiptForInvoice(invA); Pump(600);
            var coll = FindFirst<CollectionView>(hub)!;
            var cb = FieldOf<ComboBox>(coll, "cbInvoice")!;
            var targets = FieldOf<List<PayTarget>>(coll, "payTargets")!;
            if (hub.CurrentTabKey != "Collections") bad.Add("did not switch to Collection Receipts");
            if (cb.SelectedIndex < 0 || cb.SelectedIndex >= targets.Count) bad.Add($"nothing picked (items {cb.Items.Count}, targets {targets.Count}, boxes: {string.Join(" / ", boxes.Boxes)})");
            else
            {
                var t = targets[cb.SelectedIndex];
                if (t.Invoices.Count != 1 || t.Invoices[0].Id != invA) bad.Add($"picked entry holds {t.Invoices.Count} invoice(s), not just SI-9801");
                if (t.Net != 1000m) bad.Add("picked amount PHP " + t.Net);
            }
            host.Close();
            return string.Join("; ", bad);
        });
    }
}
