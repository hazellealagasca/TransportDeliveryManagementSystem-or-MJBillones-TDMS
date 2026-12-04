using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views
{
    /// <summary>
    /// Nov 8: a statement that can't be edited (paid in full, cancelled, or frozen) still opens, so its trips, figures and history can be seen.
    /// The same page opens read-only: every field and button that would change it is locked, nothing can be saved, and a history card lists
    /// what happened to it (saved, changed, each payment received, cancelled).
    /// </summary>
    public partial class StatementOfAccountView
    {
        private bool soaViewOnly;
        private Panel? soaHistoryCard;
        private DataGridView? gridSoaHistory;
        private Label? lblSoaViewOnly;
        private readonly List<Action> soaViewOnlyRestore = new List<Action>();

        /// <summary>The history card (hidden until a statement is opened view-only); built with the form's right-hand column.</summary>
        private void BuildSoaHistoryCard()
        {
            soaHistoryCard = new Panel { Dock = DockStyle.Top, Height = Dpi(360), Visible = false, BackColor = AppTheme.Surface, Padding = new Padding(Dpi(16), Dpi(12), Dpi(16), Dpi(12)) };
            var title = new Label { Dock = DockStyle.Top, Height = Dpi(26), Text = "STATEMENT HISTORY  ·  VIEW ONLY", Font = new Font("Segoe UI Semibold", 8.75F), ForeColor = AppTheme.TextMuted, UseMnemonic = false };
            lblSoaViewOnly = new Label { Dock = DockStyle.Top, Height = Dpi(64), Font = new Font("Segoe UI", 9.5F), ForeColor = AppTheme.TextSecondary, UseMnemonic = false };
            gridSoaHistory = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, BorderStyle = BorderStyle.None, BackgroundColor = AppTheme.Surface,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, EnableHeadersVisualStyles = false, Font = new Font("Segoe UI", 9.25F)
            };
            gridSoaHistory.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.SurfaceAlt;
            gridSoaHistory.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.TextPrimary;
            gridSoaHistory.DefaultCellStyle.BackColor = AppTheme.Surface;
            gridSoaHistory.DefaultCellStyle.ForeColor = AppTheme.TextPrimary;
            gridSoaHistory.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            // Dec 4: Date | SOA number | Trip reports (one per line) | Client | Amount | What happened. 12 pt cells; columns never narrower than their longest text
            gridSoaHistory.DefaultCellStyle.Font = new Font("Segoe UI", 12F);
            gridSoaHistory.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9.25F);
            gridSoaHistory.DefaultCellStyle.Padding = new Padding(Dpi(4), Dpi(4), Dpi(4), Dpi(4));
            gridSoaHistory.DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopLeft;
            gridSoaHistory.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            gridSoaHistory.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            gridSoaHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "hWhen", HeaderText = "Date", FillWeight = 20, MinimumWidth = Dpi(200) });
            gridSoaHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "hSoaNo", HeaderText = "SOA number", FillWeight = 16, MinimumWidth = Dpi(170) });
            gridSoaHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "hTrips", HeaderText = "Trip reports", FillWeight = 28, MinimumWidth = Dpi(330) });
            gridSoaHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "hClient", HeaderText = "Client", FillWeight = 20, MinimumWidth = Dpi(180) });
            gridSoaHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "hAmount", HeaderText = "Amount", FillWeight = 14, MinimumWidth = Dpi(140), DefaultCellStyle = { Alignment = DataGridViewContentAlignment.TopRight } });
            gridSoaHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "hWhat", HeaderText = "What happened", FillWeight = 18, MinimumWidth = Dpi(170), DefaultCellStyle = { Font = new Font("Segoe UI", 10F) } });
            gridSoaHistory.Columns["hClient"]!.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            gridSoaHistory.Columns["hTrips"]!.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            gridSoaHistory.Columns["hWhat"]!.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            soaHistoryCard.Controls.Add(gridSoaHistory);
            soaHistoryCard.Controls.Add(lblSoaViewOnly);
            soaHistoryCard.Controls.Add(title);
        }

        /// <summary>Fills the history card: when the statement was saved or changed, each payment received, and its cancellation.</summary>
        private void FillSoaHistory(StatementOfAccount soa, string why)
        {
            if (gridSoaHistory == null || lblSoaViewOnly == null) return;
            var rows = new List<(DateTime When, string What, string Amount)>();
            decimal paid = 0m;
            string trips = SoaHistoryTripReports(soa.Id);
            string money(decimal v) => "₱" + v.ToString("N2");
            bool hasSaved = false;
            try
            {
                foreach (var a in MJdatabase.GetAuditTrail(new[] { "StatementsOfAccount" }, null, 2000).Where(a => a.RecordId == soa.Id))
                {
                    bool add = string.Equals(a.ActionType, "ADD", StringComparison.OrdinalIgnoreCase), upd = string.Equals(a.ActionType, "UPDATE", StringComparison.OrdinalIgnoreCase);
                    string who = string.IsNullOrWhiteSpace(a.Username) ? "" : " by " + a.Username.Trim();
                    string note = (a.ReasonOrNotes ?? "").Trim();
                    string what;
                    if (add) { what = "Saved" + who; hasSaved = true; }
                    else if (upd) what = "Edited" + who;
                    else if (string.Equals(a.ActionType, "CANCEL", StringComparison.OrdinalIgnoreCase)) continue;   // the cancel row below carries who, when and why
                    else
                    {
                        string t = a.ActionType ?? "";
                        what = (t.Length > 0 ? char.ToUpper(t[0]) + t.Substring(1).ToLowerInvariant() : "Changed") + who;
                        if (note.Length > 0) what += "\nReason: " + (note.Length > 110 ? note.Substring(0, 110) + "…" : note);
                    }
                    decimal amt = soa.TotalAmount;
                    var m = System.Text.RegularExpressions.Regex.Match(note, @"PHP\s*([\d,]+(?:\.\d+)?)");
                    if (m.Success && decimal.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var parsed)) amt = parsed;
                    else if (string.Equals(a.FieldName, "TotalAmount", StringComparison.OrdinalIgnoreCase) && decimal.TryParse((a.NewValue ?? "").Replace(",", ""), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var nv)) amt = nv;
                    rows.Add((a.Timestamp, what, money(amt)));
                }
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
            try
            {
                var invIds = MJdatabase.GetInvoicesForSoa(soa.Id).Select(i => i.Id).ToHashSet();
                foreach (var g in MJdatabase.GetCollectionReceipts().Where(r => r.SoaId == soa.Id || invIds.Contains(r.InvoiceId)).GroupBy(r => r.ReceiptNumber))
                {
                    var first = g.OrderBy(r => r.Id).First();
                    decimal sum = g.Sum(r => r.AmountPaid);
                    paid += sum;
                    string by = (first.PaymentMethod ?? "").Trim() + (string.IsNullOrWhiteSpace(first.ReferenceNumber) ? "" : " · ref " + first.ReferenceNumber.Trim());
                    rows.Add((g.Min(r => r.PaymentDate), $"Payment received · receipt {g.Key}" + (by.Length > 0 ? "\n" + by : ""), money(sum)));
                }
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
            try
            {
                var ci = MJdatabase.GetSoaCancelInfo(soa.Id);
                if (ci.Any) rows.Add((ci.At ?? DateTime.MinValue, "Cancelled" + (ci.By.Length > 0 ? " by " + ci.By : "") + (ci.Reason.Length > 0 ? "\nReason: " + ci.Reason : ""), money(soa.TotalAmount)));
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
            if (!hasSaved) rows.Add((soa.IssueDate, "Statement dated", money(soa.TotalAmount)));
            gridSoaHistory.Rows.Clear();
            foreach (var r in rows.OrderBy(r => r.When))
                gridSoaHistory.Rows.Add(r.When == DateTime.MinValue ? "" : (r.When.TimeOfDay == TimeSpan.Zero ? Fmt.Date(r.When) : Fmt.DateTimeText(r.When)), soa.SoaNumber, trips, soa.ClientName, r.Amount, r.What);
            lblSoaViewOnly.Text = why + (paid > 0 ? $"\nTotal due ₱{soa.TotalAmount:N2}  ·  received ₱{paid:N2}" : "");
        }

        /// <summary>Every trip report number on the statement, one per line (same source as the form's Trip report # column: the line's own number, else the delivery's or special trip's report); a dash when none.</summary>
        private static string SoaHistoryTripReports(int soaId)
        {
            var nos = new List<string>();
            try
            {
                var byDelivery = MJdatabase.GetTripReportsByDelivery();
                var specials = MJdatabase.GetSpecialTripLinks();
                foreach (var it in MJdatabase.GetStatementOfAccountItems(soaId))
                {
                    string no = (it.TripReportNumber ?? "").Trim();
                    if (no.Length == 0 && it.DeliveryId > 0 && byDelivery.TryGetValue(it.DeliveryId, out var tr)) no = (tr.TripReportNumber ?? "").Trim();
                    if (no.Length == 0 && it.SpecialTripId > 0 && specials.TryGetValue(it.SpecialTripId, out var l) && l.HasReport) no = (l.TripReportNumber ?? "").Trim();
                    if (no.Length > 0 && !nos.Contains(no, StringComparer.OrdinalIgnoreCase)) nos.Add(no);
                }
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
            return nos.Count == 0 ? "—" : string.Join("\n", nos);
        }

        /// <summary>Locks the page: no field or button that changes the statement works, nothing can be saved. Everything is put back by <see cref="ExitSoaViewOnly"/>.</summary>
        private void EnterSoaViewOnly(StatementOfAccount soa, string why)
        {
            ExitSoaViewOnly();
            soaViewOnly = true;
            foreach (var card in new Control?[] { soaCardClient, soaCardPicker, soaCardLines, soaCardSign, soaNotesCard }) if (card != null) LockSoaControls(card);
            // Dec 3: the row buttons (Add row, Edit selected rows, Remove selected, Edit table, Open dispatch, Recalculate) are hidden on every statement, so nothing here shows or restores them
            gridItems.ReadOnly = true; gridItems.AllowUserToDeleteRows = false; gridItems.AllowUserToAddRows = false;
            soaViewOnlyRestore.Add(() => { gridItems.ReadOnly = false; gridItems.AllowUserToDeleteRows = true; });
            btnSaveSoa.Visible = false; btnDeleteSoa.Visible = false; btnClearForm.Visible = false;
            soaChecklist.Visible = false;
            if (pnlSoaAdjust != null) pnlSoaAdjust.Visible = false;
            wizard?.GoToStep(2);   // the trips and the figures first; the history is on step 3
            SyncSoaWizardButtons();
            lblFormHeader.Text = $"Statement  ·  {soa.SoaNumber}  ·  view only";
            FillSoaHistory(soa, why);
            if (soaHistoryCard != null) soaHistoryCard.Visible = true;
            try { UpdateSoaGuide(); } catch (Exception ex) { ErrLog.Swallowed(ex); }   // the strip, the totals block and the tape show the saved figures
        }

        private void ExitSoaViewOnly()
        {
            if (!soaViewOnly && soaViewOnlyRestore.Count == 0) return;
            foreach (var undo in soaViewOnlyRestore) { try { undo(); } catch (Exception ex) { ErrLog.Swallowed(ex); } }
            soaViewOnlyRestore.Clear();
            soaViewOnly = false;
            soaChecklist.Visible = true;
            if (soaHistoryCard != null) soaHistoryCard.Visible = false;
            SyncSoaWizardButtons();   // Save comes back on the last step
        }

        private void LockSoaControls(Control parent)
        {
            foreach (Control k in parent.Controls)
            {
                switch (k)
                {
                    case TextBox t:
                        if (!t.ReadOnly) { t.ReadOnly = true; soaViewOnlyRestore.Add(() => t.ReadOnly = false); }
                        break;
                    case DataGridView g:
                        if (!g.ReadOnly) { g.ReadOnly = true; soaViewOnlyRestore.Add(() => g.ReadOnly = false); }
                        break;
                    case ComboBox or DateTimePicker or CheckBox or Button or NumericUpDown:
                        if (k.Enabled) { k.Enabled = false; soaViewOnlyRestore.Add(() => k.Enabled = true); }
                        break;
                    default:
                        LockSoaControls(k);
                        break;
                }
            }
        }
    }
}
