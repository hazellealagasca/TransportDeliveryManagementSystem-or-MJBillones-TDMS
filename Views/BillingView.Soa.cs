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
    /// Nov 10: New invoice starts from a Statement of Account. Pick the statement and the client, trips and every amount come from it
    /// (freight, fuel, withholding, total due, by the one formula in SoaTotals); only the Service Invoice No. is typed. One invoice bills
    /// the whole statement. "Bill one trip directly" keeps the old trip form. Settings → Features → "New invoice bills a Statement of Account".
    /// </summary>
    public partial class BillingView
    {
        private Label lblSoa = null!;
        private ComboBox cbSoa = null!;
        private CheckBox chkDirectTrip = null!;
        private List<SoaToInvoice> soaChoices = new List<SoaToInvoice>();

        private bool SoaFeatureOn => Features.On(Features.InvoiceFromSoa);
        /// <summary>True while the New invoice form is billing a statement (not a saved invoice, not "one trip directly").</summary>
        private bool SoaModeOn => cbSoa != null && SoaFeatureOn && selectedInvoice == null && !chkDirectTrip.Checked;

        private void BuildSoaPicker()
        {
            lblSoa = new Label { AutoSize = true, Dock = DockStyle.Top, Font = lblDel.Font, ForeColor = lblDel.ForeColor, Padding = lblDel.Padding, Text = "Statement of Account *:", UseMnemonic = false };
            cbSoa = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, Font = cbDelivery.Font, Margin = cbDelivery.Margin, FormattingEnabled = true };
            chkDirectTrip = new CheckBox { AutoSize = true, Dock = DockStyle.Top, Font = new Font("Segoe UI", 9F), ForeColor = lblDel.ForeColor, Text = "Bill one trip directly instead (no Statement of Account)", Padding = new Padding(0, 4, 0, 4), UseVisualStyleBackColor = true };
            pnlFormBody.Controls.Add(chkDirectTrip);
            pnlFormBody.Controls.Add(cbSoa);
            pnlFormBody.Controls.Add(lblSoa);
            cbSoa.SelectedIndexChanged += (s, e) => OnSoaPicked();
            // Nov 18: once a statement is shown the box is disabled (no click, wheel or Tab); owner-drawn so the text stays dark and readable.
            cbSoa.DrawMode = DrawMode.OwnerDrawFixed;
            cbSoa.DrawItem += (s, e) => DrawLockedCombo(cbSoa, e);
            cbClient.DrawMode = DrawMode.OwnerDrawFixed;
            cbClient.DrawItem += (s, e) => DrawLockedCombo(cbClient, e);            chkDirectTrip.CheckedChanged += (s, e) => { SwitchInvoiceSource(); ScheduleBillGuide(); };
        }

        /// <summary>
        /// The "Bill one trip directly" box was ticked or unticked: drop everything the other route filled in (client, trips text, amounts,
        /// header) so nothing stale stays editable, then show the right picker. Layout is suspended so the swap doesn't flicker.
        /// </summary>
        private void SwitchInvoiceSource()
        {
            if (cbSoa == null) return;
            if (isBindingForm) { ApplyInvoiceSource(); return; } // Clear form / programmatic reset does its own clearing
            pnlFormBody.SuspendLayout();
            bool was = isBindingForm; isBindingForm = true;
            try
            {
                if (selectedInvoice == null)
                {
                    cbSoa.SelectedIndex = -1;
                    cbDelivery.SelectedIndex = -1; cbDelivery.Enabled = true;
                    cbClient.SelectedIndex = -1; cbClient.Text = "";
                    txtLoadingSchedule.Text = "";
                    numTotalAmount.SetSafe(0); numFuel.SetSafe(0);
                    lblTariffMatch.Visible = false;
                    lblFormHeader.Text = "Generate Service Invoice";
                    RecalculateNet(this, EventArgs.Empty);
                }
                ApplyInvoiceSource();
            }
            finally { isBindingForm = was; pnlFormBody.ResumeLayout(true); }
        }

        /// <summary>Statements that can be billed with one invoice now (re-read from the database).</summary>
        private void ReloadSoaChoices()
        {
            if (cbSoa == null) return;
            try { soaChoices = SoaFeatureOn ? MJdatabase.GetSoasWaitingForOwnInvoice() : new List<SoaToInvoice>(); }
            catch (Exception ex) { ErrLog.Swallowed(ex); soaChoices = new List<SoaToInvoice>(); }
            bool was = isBindingForm; isBindingForm = true;
            try
            {
                cbSoa.Items.Clear();
                foreach (var s in soaChoices) cbSoa.Items.Add(s.Label);
                cbSoa.SelectedIndex = -1;
            }
            finally { isBindingForm = was; }
            ApplySoaLock();
        }

        private SoaToInvoice? SelectedSoa() => cbSoa != null && cbSoa.SelectedIndex >= 0 && cbSoa.SelectedIndex < soaChoices.Count ? soaChoices[cbSoa.SelectedIndex] : null;

        /// <summary>Shows the Statement of Account box (default) or the Completed Delivery Trip box (direct route / saved invoice).</summary>
        private void ApplyInvoiceSource()
        {
            if (cbSoa == null) return;
            bool newForm = SoaFeatureOn && selectedInvoice == null;
            bool soa = SoaModeOn;
            chkDirectTrip.Visible = false;   // Nov 10: an order is billed only through its Statement of Account (no direct trip invoice)
            lblSoa.Visible = cbSoa.Visible = soa;
            lblDel.Visible = cbDelivery.Visible = false; // Nov 24: "Completed Delivery Trip *" is hidden: an invoice is made from a statement of account (a trip, when one is opened for a direct invoice, is still picked in code and shown on the card)
            bool ownSoa = selectedInvoice != null && selectedInvoice.SoaId > 0 && selectedInvoice.DeliveryId <= 0 && string.IsNullOrWhiteSpace(selectedInvoice.DispatchNumber);
            lblLoadingSchedule.Text = soa ? "Trips on the statement:" : ownSoa ? "Statement of Account:" : "Completed trip report:";
            txtLoadingSchedule.PlaceholderText = soa ? "The trips of the picked statement..." : "The completed trip report of the picked trip...";
            if (soa)
            {
                // The trip box has no say while a statement is being billed.
                bool was = isBindingForm; isBindingForm = true;
                try { cbDelivery.SelectedIndex = -1; } finally { isBindingForm = was; }
                if (SelectedSoa() == null) { numTotalAmount.Enabled = false; numFuel.Enabled = false; }
            }
            else if (selectedInvoice == null && cbDelivery.SelectedIndex < 0) { numTotalAmount.Enabled = false; numFuel.Enabled = false; lblTariffMatch.Visible = false; } // no trip picked yet: nothing to bill, amounts stay locked until one is
            SetBillSignVisible(soa || ownSoa); // Dec 4: the Sign-off section belongs to an invoice that bills a statement
            ApplySoaLock();
        }

        /// <summary>Owner-draw for a combo: when it is disabled (locked) the shown text is dark on a soft read-only background with no blue highlight.</summary>
        private static void DrawLockedCombo(ComboBox cb, DrawItemEventArgs e)
        {
            if (e.Index < 0) { using var b0 = new SolidBrush(cb.Enabled ? AppTheme.InputBack : AppTheme.SurfaceAlt); e.Graphics.FillRectangle(b0, e.Bounds); return; }
            bool locked = !cb.Enabled && (e.State & DrawItemState.ComboBoxEdit) != 0;
            Color back = locked ? AppTheme.SurfaceAlt : (e.State & DrawItemState.Selected) != 0 ? SystemColors.Highlight : cb.BackColor;
            Color fore = locked ? AppTheme.TextPrimary : (e.State & DrawItemState.Selected) != 0 ? SystemColors.HighlightText : cb.ForeColor;
            using (var br = new SolidBrush(back)) e.Graphics.FillRectangle(br, e.Bounds);
            TextRenderer.DrawText(e.Graphics, cb.Items[e.Index]?.ToString() ?? "", e.Font ?? cb.Font, e.Bounds, fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        /// <summary>Locks / frees the client box. Locked = disabled (so checks and code that read Enabled still work) and a drop-down list, so the owner-draw above paints it readable.</summary>
        private void SetClientLocked(bool locked)
        {
            string txt = cbClient.Text;
            if (locked)
            {
                if (txt.Length > 0 && !cbClient.Items.Contains(txt)) cbClient.Items.Add(txt);
                if (cbClient.DropDownStyle != ComboBoxStyle.DropDownList) cbClient.DropDownStyle = ComboBoxStyle.DropDownList;
                if (txt.Length > 0 && cbClient.Text != txt) cbClient.SelectedItem = txt;
            }
            else if (cbClient.DropDownStyle != ComboBoxStyle.DropDown)
            {
                cbClient.DropDownStyle = ComboBoxStyle.DropDown;
                if (cbClient.Text != txt) cbClient.Text = txt;
            }
            cbClient.Enabled = !locked;
            cbClient.TabStop = !locked;
        }

        /// <summary>Nov 18: locked while a statement is shown (new invoice with a statement picked, or a saved statement invoice); open when nothing is chosen.</summary>
        private void ApplySoaLock()
        {
            if (cbSoa == null) return;
            bool savedSoa = selectedInvoice != null && selectedInvoice.SoaId > 0;
            bool shown = SoaModeOn ? SelectedSoa() != null : savedSoa;
            cbSoa.Enabled = !shown;
            cbSoa.TabStop = !shown;
            // Dec 6: the billed client is always the statement's client, set here whatever route opened the form; its box and label are hidden (the client shows in "The statement being billed" and the header).
            var pickedSoa = SoaModeOn ? SelectedSoa() : null;
            if (pickedSoa != null && !string.Equals(cbClient.Text.Trim(), pickedSoa.ClientName, StringComparison.OrdinalIgnoreCase))
            {
                bool was = isBindingForm; isBindingForm = true;
                try { if (!cbClient.Items.Contains(pickedSoa.ClientName)) cbClient.Items.Add(pickedSoa.ClientName); cbClient.Text = pickedSoa.ClientName; cbClient.SelectedItem = pickedSoa.ClientName; }
                finally { isBindingForm = was; }
            }
            SetClientLocked(shown); // the client comes from the statement and must match it
            bool hideClient = SoaModeOn || savedSoa;
            lblClient.Visible = cbClient.Visible = !hideClient;
            // Dec 7: an invoice made from a statement repeats the amounts in the summary strip and the totals table, so the two spin boxes
            // (Amount / freight tariff, Fuel surcharge) are hidden; their values still feed the totals, save and print. The old non-statement form keeps them.
            bool hideAmounts = SoaModeOn || savedSoa;
            tblAmounts.Visible = !hideAmounts;
            pnlAmountsSpacer.Visible = !hideAmounts;
        }

        /// <summary>A statement was picked: client, trips and every amount are filled from it and locked.</summary>
        private void OnSoaPicked()
        {
            if (isBindingForm) return;
            var s = SelectedSoa();
            if (s == null) { ScheduleBillGuide(); return; }
            var t = s.Totals;
            lblFormHeader.Text = $"New service invoice · {s.SoaNumber}";
            if (!cbClient.Items.Contains(s.ClientName)) cbClient.Items.Add(s.ClientName);
            cbClient.SelectedItem = s.ClientName; cbClient.Text = s.ClientName;
            txtLoadingSchedule.Text = $"{s.Trips} trip{(s.Trips == 1 ? "" : "s")}" + (s.TripReports.Length > 0 ? " · " + s.TripReports : "");
            decimal freightOnly = t.TotalSales - t.Fuel; // TotalSales now includes the fuel surcharge; the form has the two typed apart
            if (freightOnly > numTotalAmount.Maximum) numTotalAmount.Maximum = freightOnly * 2;
            if (t.Fuel > numFuel.Maximum) numFuel.Maximum = t.Fuel * 2;
            numTotalAmount.SetSafe(freightOnly);
            numFuel.SetSafe(t.Fuel);
            numTotalAmount.Enabled = false; numFuel.Enabled = false;
            lblTariffMatch.Text = $"🔒 From {s.SoaNumber}: total sales PHP {t.TotalSales:N2} (freight PHP {freightOnly:N2} + fuel surcharge PHP {t.Fuel:N2}, VAT inclusive) − withholding tax PHP {t.Withholding:N2} = total amount due PHP {t.Due:N2}. Nothing is typed here except the Service Invoice No.";
            lblTariffMatch.Visible = true;
            RecalculateNet(this, EventArgs.Empty);
            PrefillBillSign(s);
            ApplySoaLock();
            ScheduleBillGuide();
        }

        /// <summary>"Issue Invoice" on a statement: opens New invoice on that statement when it can be billed whole; false when it can't (the caller uses the per-trip form).</summary>
        private bool OpenInvoiceForSoa(int soaId)
        {
            if (!SoaFeatureOn || MJdatabase.WhySoaCannotBeInvoiced(soaId) != null) return false;
            OpenNewRecordForm();
            chkDirectTrip.Checked = false;
            ReloadSoaChoices();
            int idx = soaChoices.FindIndex(x => x.SoaId == soaId);
            if (idx < 0) return false;
            cbSoa.SelectedIndex = idx;
            UpdateBillGuide();
            return true;
        }


        // ------------------------------------------------------------------ Dec 4: Sign-off on the invoice (moved from the Statement of Account)
        private Label lblBillSignHeader = null!, lblBillPrepared = null!, lblBillReceived1 = null!, lblBillReceived2 = null!;
        private TextBox txtBillPreparedBy = null!, txtBillReceivedBy1 = null!, txtBillReceivedBy2 = null!;
        private Panel[] billSignSpacers = Array.Empty<Panel>();
        /// <summary>The statement whose saved names were last shown, so a name already saved on it is never refused.</summary>
        private string billSignSavedPrepared = "";

        /// <summary>Builds the Sign-off controls (same labels, MaxLength and name rule the statement had); the form kit puts them on the last step.</summary>
        private Control[] BuildBillSignOff()
        {
            Label L(string text, string name) => new Label { Name = name, AutoSize = true, Dock = DockStyle.Top, Font = lblClient.Font, ForeColor = lblClient.ForeColor, Padding = lblClient.Padding, Text = text, UseMnemonic = false };
            TextBox T(string name) => new TextBox { Name = name, Dock = DockStyle.Top, Font = txtInvoiceNumber.Font, MaxLength = DailyRules.SignOffNameMax, Margin = txtInvoiceNumber.Margin };
            lblBillSignHeader = new Label { Name = "lblBillSignHeader", AutoSize = false, Dock = DockStyle.Top, Font = UITheme.CardHeaderFont, ForeColor = AppTheme.TextPrimary, Padding = new Padding(0, Dpi(10), 0, Dpi(2)), Text = "Sign-off", UseMnemonic = false };
            // Dec 5: AutoSize + Dock.Top left this heading too short (bottom of the letters cut); its height now comes from the measured text and is re-set whenever the font or padding changes (zoom / theme)
            void FitSignHeader() { var h = lblBillSignHeader; h.Height = TextRenderer.MeasureText(h.Text, h.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Height + h.Padding.Vertical + 2; }
            FitSignHeader(); lblBillSignHeader.FontChanged += (s, e) => FitSignHeader(); lblBillSignHeader.PaddingChanged += (s, e) => FitSignHeader();
            lblBillPrepared = L("Prepared by (billing officer) *:", "lblBillPrepared"); txtBillPreparedBy = T("txtBillPreparedBy");
            lblBillReceived1 = L("Received by 1 (client accountant):", "lblBillReceived1"); txtBillReceivedBy1 = T("txtBillReceivedBy1");
            lblBillReceived2 = L("Received by 2 (client accountant):", "lblBillReceived2"); txtBillReceivedBy2 = T("txtBillReceivedBy2");
            billSignSpacers = new[] { new Panel { Dock = DockStyle.Top, Height = Dpi(8) }, new Panel { Dock = DockStyle.Top, Height = Dpi(8) }, new Panel { Dock = DockStyle.Top, Height = Dpi(8) } };
            foreach (var t in new[] { txtBillPreparedBy, txtBillReceivedBy1, txtBillReceivedBy2 }) t.TextChanged += (s, e) => ScheduleBillGuide();
            return new Control[] { lblBillSignHeader, lblBillPrepared, txtBillPreparedBy, billSignSpacers[0], lblBillReceived1, txtBillReceivedBy1, billSignSpacers[1], lblBillReceived2, txtBillReceivedBy2, billSignSpacers[2] };
        }

        private void SetBillSignVisible(bool on)
        {
            if (txtBillPreparedBy == null) return;
            foreach (Control c in new Control[] { lblBillSignHeader, lblBillPrepared, txtBillPreparedBy, lblBillReceived1, txtBillReceivedBy1, lblBillReceived2, txtBillReceivedBy2 }) c.Visible = on;
            foreach (var p in billSignSpacers) p.Visible = on;
        }

        private void ResetBillSign()
        {
            if (txtBillPreparedBy == null) return;
            txtBillPreparedBy.Text = txtBillReceivedBy1.Text = txtBillReceivedBy2.Text = "";
            txtBillPreparedBy.ReadOnly = txtBillReceivedBy1.ReadOnly = txtBillReceivedBy2.ReadOnly = false;
            billSignSavedPrepared = "";
        }

        /// <summary>Shows the names saved on a statement (a saved invoice: read only).</summary>
        private void LoadBillSignFrom(StatementOfAccount soa, bool readOnly)
        {
            if (txtBillPreparedBy == null) return;
            txtBillPreparedBy.Text = soa.PreparedBy ?? ""; txtBillReceivedBy1.Text = soa.ReceivedBy1 ?? ""; txtBillReceivedBy2.Text = soa.ReceivedBy2 ?? "";
            txtBillPreparedBy.ReadOnly = txtBillReceivedBy1.ReadOnly = txtBillReceivedBy2.ReadOnly = readOnly;
            billSignSavedPrepared = DailyRules.Tidy(soa.PreparedBy);
        }

        /// <summary>A statement was picked for a new invoice: Prepared by = the signed-in user; Received by = the client's accountants, else what the statement holds. Typed text is not overwritten by a re-pick of the same statement.</summary>
        private void PrefillBillSign(SoaToInvoice s)
        {
            if (txtBillPreparedBy == null) return;
            try
            {
                var soa = MJdatabase.GetStatementOfAccountById(s.SoaId);
                var cl = MJdatabase.GetClientByCompanyName(s.ClientName);
                string me = DailyRules.Tidy(PrintKit.CurrentUserName);
                txtBillPreparedBy.Text = me.Length > 0 && DailyRules.SignOffNameOk(me) ? me : DailyRules.Tidy(soa?.PreparedBy);
                txtBillReceivedBy1.Text = DailyRules.Tidy(cl?.Accountant1).Length > 0 ? DailyRules.Tidy(cl?.Accountant1) : DailyRules.Tidy(soa?.ReceivedBy1);
                txtBillReceivedBy2.Text = DailyRules.Tidy(cl?.Accountant2).Length > 0 ? DailyRules.Tidy(cl?.Accountant2) : DailyRules.Tidy(soa?.ReceivedBy2);
                billSignSavedPrepared = DailyRules.Tidy(soa?.PreparedBy);
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
        }

        /// <summary>Prepared by is required (as it was on the statement) and must be a name; a name already saved on the statement is never refused.</summary>
        private bool BillPreparedByOk(out string why)
        {
            string t = DailyRules.Tidy(txtBillPreparedBy?.Text);
            why = "";
            if (t.Length == 0) { why = "Please type who prepared this invoice (Prepared by)."; return false; }
            if (t == billSignSavedPrepared || DailyRules.SignOffNameOk(t)) return true;
            why = "Prepared by must be a name: letters, spaces, period, hyphen or apostrophe (up to 100 characters).";
            return false;
        }
        /// <summary>The checklist lines of a statement invoice.</summary>
        private void AddSoaChecks(List<PaymentCheck> checks, string client)
        {
            var s = SelectedSoa();
            if (s == null)
            {
                checks.Add(new PaymentCheck(soaChoices.Count == 0 ? "No Statement of Account is waiting for an invoice (save a statement first)" : "Pick a Statement of Account to invoice (Statement of Account is required)", false));
                return;
            }
            string? why = null;
            try { why = MJdatabase.WhySoaCannotBeInvoiced(s.SoaId); } catch (Exception ex) { ErrLog.Swallowed(ex); }
            checks.Add(new PaymentCheck(why ?? $"{s.SoaNumber} is saved and not billed yet: one invoice bills its {s.Trips} trip{(s.Trips == 1 ? "" : "s")}", why == null));
            bool clientOk = string.Equals(s.ClientName, client, StringComparison.OrdinalIgnoreCase);
            checks.Add(new PaymentCheck(clientOk ? $"Client is the statement's client ({s.ClientName})" : $"Client must be {s.ClientName} (the statement's client)", clientOk));
            checks.Add(new PaymentCheck($"Amounts come from the statement: total amount due PHP {s.Totals.Due:N2}", true));
            bool prepOk = BillPreparedByOk(out string prepWhy);
            checks.Add(new PaymentCheck(prepOk ? "Prepared by is filled" : prepWhy, prepOk));
        }

        /// <summary>Dec 4: the totals table of the statement being billed: the same table as the statement form's step 2 (the grid is only a placeholder).</summary>
        private SoaSheetTotalsPanel billTotals = null!;
        private decimal[] BillTotalsValues()
        {
            var s = SelectedSoa();
            if (s == null) return new decimal[6];
            var t = s.Totals;
            return new[] { t.TotalSales, t.Vat, t.NetOfVat, t.Withholding, t.Due, t.Fuel };
        }

        /// <summary>The statement card on the left and its computation on the right.</summary>
        private void UpdateBillSoa()
        {
            if (billTape == null || billNetTape == null) return;
            { bool showTotals = SelectedSoa() != null && SoaModeOn; if (billTotals != null) { billTotals.Visible = showTotals; if (showTotals) billTotals.Relayout(); } billNetTape.Visible = !showTotals; } // Dec 4: a picked statement shows the statement form's totals table instead of the tape
            var s = SelectedSoa();
            if (s == null) { billTape.Set("The statement being billed", Array.Empty<(string, string)>(), "", "", ""); return; }
            billTape.Set("The statement being billed", new List<(string, string)> { ("Statement", s.SoaNumber), ("Client", s.ClientName), ("Trips", s.Trips.ToString("N0")), ("Trip reports", s.TripReports.Length > 0 ? s.TripReports : "—") },
                "Total amount due", "₱" + s.Totals.Due.ToString("N2"), "");  // Nov 25: no caption under the total
            var t = s.Totals;
            var rows = new List<(string, string)> { ("Total Sales + Fuel surcharge (VAT Inclusive)", "₱" + t.TotalSales.ToString("N2")), ("Less: VAT (12%)", "₱" + t.Vat.ToString("N2")), ("Amount: Net of VAT", "₱" + t.NetOfVat.ToString("N2")),
                ("Less: Withholding Tax (2%)", "₱" + t.Withholding.ToString("N2")) };
            rows.Add(("Payment due", $"{Fmt.Date(DateTime.Today.AddDays(15))} · 15 days"));
            billNetTape.Set("What this invoice bills", rows, "Total amount due", "₱" + t.Due.ToString("N2"), "");
        }

        /// <summary>Issue invoice for the picked statement: one invoice, the statement's figures, the typed SI No.</summary>
        private void SaveInvoiceForSelectedSoa()
        {
            try
            {
                var s = SelectedSoa();
                if (s == null) { ShowStepFor(cbSoa); MessageBox.Show(FindForm(), "Pick a Statement of Account to invoice.", "Statement of Account", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                string invNum = txtInvoiceNumber.Text.Trim();
                var siWhy = MJdatabase.CheckSiNumber(invNum, 0);
                if (siWhy != null) { ShowStepFor(txtInvoiceNumber); MessageBox.Show(FindForm(), siWhy, "Service Invoice No.", MessageBoxButtons.OK, MessageBoxIcon.Warning); FocusStep(txtInvoiceNumber); return; }
                if (!BillPreparedByOk(out string signWhy)) { ShowStepFor(txtBillPreparedBy); MissingInput.Show(txtBillPreparedBy, signWhy, FindForm(), goTo: FocusStep); return; }
                var inv = MJdatabase.SaveInvoiceForSoa(s.SoaId, invNum, billNumberGuard.CrossTypeConfirmed, txtBillPreparedBy.Text, txtBillReceivedBy1.Text, txtBillReceivedBy2.Text, DailyRules.CollapseSpaces(billNotes.Text.Text), billNotes.Tick.Checked);
                BillAfterSave(inv.Id, inv.InvoiceNumber);
                QuietBox.Show($"Service Invoice {inv.InvoiceNumber} was issued for statement {s.SoaNumber}: total amount due PHP {inv.NetAmount:N2}, 15-day credit terms.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                ClearFields();
                LoadData();
                SetFormVisibility(false);
                OfferReceiptAfterIssue(inv.Id, inv.InvoiceNumber);
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(FindForm(), ex.Message, "Can't issue this invoice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ReloadSoaChoices();
            }
            catch (Exception ex)
            {
                ErrLog.Error("BillingView.SoaInvoice", ex);
                MessageBox.Show(FindForm(), $"Failed to save service invoice: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { BillSaveFinished(); }
        }
    }
}

