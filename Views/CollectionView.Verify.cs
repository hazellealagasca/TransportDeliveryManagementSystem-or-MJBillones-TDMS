using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views
{
    /// <summary>
    /// Nov 10: the receipt form shows what the billing carried over (statement / invoice, client, invoices, trip reports) and the person must
    /// tick that the overall amount was checked before "Complete / Issue Receipt" is allowed. The checked amount is sent with the save, so the
    /// receipt is only issued for exactly the amount that was verified.
    /// </summary>
    public partial class CollectionView
    {
        private ReceiptDetailsCard linkedCard = null!;
        /// <summary>The overall amount the person is asked to verify (the picked statement's or invoice's total due); 0 when none is picked.</summary>
        private decimal verifyAmount;

        /// <summary>Dec 4: the amount computation of a picked statement, drawn by the statement form's own totals table (SoaSheetTotalsPanel; its grid is only a placeholder, never shown).</summary>
        private SoaSheetTotalsPanel collTotals = null!;
        private decimal[] collTotalsValues = new decimal[6];
        private void BuildCollTotals()
        {
            collTotals = new SoaSheetTotalsPanel(new DataGridView(), () => collTotalsValues) { Name = "collTotals", Dock = DockStyle.Top, Visible = false };
            pnlFormBody.Controls.Add(collTotals);
        }
        /// <summary>Shows the totals table for a statement that follows the current rule (the card keeps the other cases); returns true when it is shown.</summary>
        private bool ShowCollTotals(PayTarget? t)
        {
            bool on = false;
            if (t != null && t.IsSoa)
            {
                var r = SoaTotals.From(t.Gross - t.Fuel, t.Fuel);
                if (SoaTotals.IsNewRule(r.TotalSales, r.Withholding, t.Net))
                {
                    collTotalsValues = new[] { r.TotalSales, r.Vat, r.NetOfVat, r.Withholding, t.Net, r.Fuel };
                    on = true;
                }
            }
            if (collTotals != null) { collTotals.Visible = on; if (on) collTotals.Relayout(); }
            return on;
        }

        private void BuildVerifyBox()
        {
            BuildCollTotals();
            // the old grey text box becomes a details card; the label stays (hidden) because it still carries the plain text of each state
            lblLinkedInvoiceInfo.Visible = false;
            pnlLinkedInvoice.BorderStyle = BorderStyle.None;
            pnlLinkedInvoice.Padding = Padding.Empty;
            pnlLinkedInvoice.Margin = new Padding(0, 0, 0, Dpi(8));
            linkedCard = new ReceiptDetailsCard { Dock = DockStyle.Fill };
            pnlLinkedInvoice.Controls.Add(linkedCard);
            linkedCard.BringToFront();
            pnlLinkedInvoice.Height = Dpi(60);
            pnlLinkedInvoice.Resize += (s, e) => FitCollectionBoxes();
        }

        /// <summary>One plain line for the states with no statement picked (nothing chosen, or a saved receipt is open).</summary>
        private void SetLinkedInfo(string labelText, string cardText)
        {
            lblLinkedInvoiceInfo.Text = labelText;
            if (linkedCard != null) linkedCard.HideTotal = false;
            linkedCard?.ShowMessage(cardText); ShowCollTotals(null);
            FitCollectionBoxes();
        }

        /// <summary>Adds the special-trip reference under the details card (and to the plain label text).</summary>
        private void AddLinkedNote(string note)
        {
            lblLinkedInvoiceInfo.Text += $"  ·  {note}";
            linkedCard?.SetNote(note);
            FitCollectionBoxes();
        }

        /// <summary>Makes the details box and the "I checked the overall amount" line as tall as their text needs, so nothing is cut off.</summary>
        private void FitCollectionBoxes()
        {
            try
            {
                if (linkedCard != null)
                {
                    int w = pnlLinkedInvoice.ClientSize.Width;
                    if (w > 0) pnlLinkedInvoice.Height = linkedCard.MeasureHeight(w);
                }
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
        }

        /// <summary>Dec 4: remembers the linked amount (no tick box any more); the receipt is issued for exactly this amount.</summary>
        private void ShowVerifyFor(PayTarget? t)
        {
            verifyAmount = t?.Net ?? 0m;
            FitCollectionBoxes();
        }

        /// <summary>The trip report numbers behind a statement / invoice (for the carried-over details).</summary>
        private static string TripReportsOf(PayTarget t, int max = 6)
        {
            try
            {
                var reports = t.IsSoa ? null : MJdatabase.GetTripReportsByDelivery();
                var nos = t.IsSoa
                    ? MJdatabase.GetStatementOfAccountItems(t.SoaId).Select(i => i.TripReportNumber)
                    : t.Invoices.Select(i => reports != null && reports.TryGetValue(i.DeliveryId, out var tr) ? tr.TripReportNumber : "");
                var list = nos.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
                return list.Count == 0 ? "" : string.Join(", ", list.Take(max)) + (list.Count > max ? ", …" : "");
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); return ""; }
        }
    }
}
