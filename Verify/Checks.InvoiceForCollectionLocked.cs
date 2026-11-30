using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>Dec 1: a For Collection service invoice stays in the list and opens view-only (no Issue / Update, boxes locked) with a "Collect payment →" button that opens a new Collection Receipt for its statement. An invoice that is not For Collection still opens editable.</summary>
public static partial class Checks
{
    private static Invoice IfcInvoice(int id) => MJdatabase.GetInvoices().First(i => i.Id == id);

    private static (FinanceHubView hub, BillingView view, Form host) IfcHub()
    {
        var hub = new FinanceHubView("Billing");
        var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-5000, -5000), ClientSize = new System.Drawing.Size(1500, 900), FormBorderStyle = FormBorderStyle.None };
        hub.Dock = DockStyle.Fill; host.Controls.Add(hub); host.Show(); Pump(1000);
        var view = hub.OpenTab<BillingView>("Billing")!; Pump(600);
        return (hub, view, host);
    }

    [Check]
    public static string InvoiceForCollectionLocked_OpensViewOnly_AndCollectPaymentGoesToTheReceipt()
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
            var bad = new List<string>();
            var form = CpField<Control>(view, "pnlForm");
            var invoice = IfcInvoice(inv);
            if (!BillingView.IsForCollection(invoice)) bad.Add("setup: the Unpaid invoice is not read as For Collection");
            if (!CpListed(view).Any(i => i.Id == inv)) bad.Add("the For Collection invoice is not in the Service Invoices list");
            typeof(BillingView).GetMethod("BindInvoiceToForm", CpF)!.Invoke(view, new object[] { invoice });
            typeof(BillingView).GetMethod("OpenInvoiceFromList", CpF)!.Invoke(view, new object[] { invoice }); Pump(800);
            if (!form.Visible) bad.Add("the invoice did not open to be viewed");
            if (hub.CurrentTabKey != "Billing") bad.Add("left the Service Invoices tab on opening (on " + hub.CurrentTabKey + ")");
            view.GoToStep(2); Pump(300);
            if (!CpField<TextBox>(view, "txtInvoiceNumber").ReadOnly) bad.Add("the invoice number is editable");
            if (CpField<NumericUpDown>(view, "numTotalAmount").Enabled || CpField<NumericUpDown>(view, "numFuel").Enabled) bad.Add("the amounts are editable");
            if (CpField<Button>(view, "btnUpdate").Visible || CpField<Button>(view, "btnSave").Visible) bad.Add("Issue / Update is shown");
            if (!CpField<Label>(view, "lblFormHeader").Text.Contains("for collection")) bad.Add("header: " + CpField<Label>(view, "lblFormHeader").Text);
            var collect = CpField<Button>(view, "btnCollectNow");
            if (!collect.Visible) bad.Add("the Collection receipt button is not shown on step 2");
            if (!collect.Text.StartsWith("Collection receipt")) bad.Add("step 2 button reads '" + collect.Text + "'");
            // Dec 1: viewing is not an error: no failing line, a neutral "View only" strip, and no "Amounts & save" / save button on any page.
            var fcList = CpField<ValidationChecklist>(view, "billChecklist");
            if (fcList.Failed != 0) bad.Add("the checklist has a failing line: " + string.Join(" | ", fcList.Checks.Where(c => !c.Passed).Select(c => c.Text)));
            if (IwGet<Button>(view, "btnNext").Visible) bad.Add("the Next button is shown on step 2");
            view.GoToStep(1); Pump(300);
            var nextBtn = IwGet<Button>(view, "btnNext");
            if (!nextBtn.Visible) bad.Add("no Next button on step 1");
            if (nextBtn.Text.Contains("save", StringComparison.OrdinalIgnoreCase)) bad.Add("step 1 button reads '" + nextBtn.Text + "'");
            if (collect.Visible) bad.Add("Collection receipt shows on step 1");
            if (CpField<Button>(view, "btnSave").Visible || CpField<Button>(view, "btnUpdate").Visible) bad.Add("a save button shows on step 1");
            nextBtn.PerformClick(); Pump(300);
            if (view.CurrentWizardStep != 2) bad.Add("Next did not go to step 2 (on " + view.CurrentWizardStep + ")");
            if (CpField<Button>(view, "btnSave").Visible || CpField<Button>(view, "btnUpdate").Visible) bad.Add("a save button shows on step 2");
            var stripObj = CpField<object>(view, "billStrip");
            var stripStatus = stripObj.GetType().GetField("status", CpF)?.GetValue(stripObj) as string;
            if (stripStatus != "View only") bad.Add("the Checks figure reads '" + stripStatus + "' instead of View only");
            typeof(BillingView).GetMethod("BtnUpdate_Click", CpF)!.Invoke(view, new object?[] { null, EventArgs.Empty }); Pump(300);
            if (Convert.ToDecimal(Scalar("SELECT NetAmount FROM Invoices WHERE Id=@i", ("@i", inv)) ?? 0) != 6321.43m) bad.Add("Update changed the invoice");
            if (collect.Visible) { collect.PerformClick(); Pump(800); }
            if (hub.CurrentTabKey != "Collections") bad.Add("Collection receipt did not land on the Collections tab (on " + hub.CurrentTabKey + ")");
            // read the view that was prefilled, without selecting the tab again (that would reload it)
            var cached = (Dictionary<string, UserControl>)typeof(FinanceHubView).GetField("cachedViews", CpF)!.GetValue(hub)!;
            var coll = cached.TryGetValue("Collections", out var cv) ? cv as CollectionView : null;
            if (coll == null) bad.Add("no Collection Receipts tab");
            else if (CpField<ComboBox>(coll, "cbInvoice").SelectedIndex < 0) bad.Add("the new receipt has no statement prefilled");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string InvoiceForCollectionLocked_InvoiceNotForCollection_StillOpensEditable()
    {
        Fresh(); RunBackfill();
        int inv = Seed.Invoice(Seed.Delivery(), 0m, PayStatus.Draft); // an incomplete invoice (no amount): not For Collection
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var (hub, view, host) = IfcHub();
            var bad = new List<string>();
            var form = CpField<Control>(view, "pnlForm");
            var invoice = IfcInvoice(inv);
            if (BillingView.IsForCollection(invoice)) bad.Add("setup: an incomplete invoice reads For Collection");
            typeof(BillingView).GetMethod("BindInvoiceToForm", CpF)!.Invoke(view, new object[] { invoice });
            typeof(BillingView).GetMethod("OpenInvoiceFromList", CpF)!.Invoke(view, new object[] { invoice }); Pump(800);
            view.GoToStep(2); Pump(300);
            if (!form.Visible) bad.Add("the form did not open");
            if (CpField<TextBox>(view, "txtInvoiceNumber").ReadOnly) bad.Add("the invoice number is read-only");
            if (!CpField<Button>(view, "btnUpdate").Visible) bad.Add("Update is not shown");
            if (CpField<Button>(view, "btnCollectNow").Visible) bad.Add("Collect payment shows on an invoice that is not For Collection");
            if (hub.CurrentTabKey != "Billing") bad.Add("left the Service Invoices tab (on " + hub.CurrentTabKey + ")");
            host.Close();
            return string.Join("; ", bad);
        });
    }
}
