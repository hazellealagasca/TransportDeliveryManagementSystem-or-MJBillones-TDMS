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
    public partial class CollectionView : UserControl, IRefreshable, IUnsavedForm
    {
        private CollectionReceipt? selectedCollection = null;
        private List<Invoice> unpaidInvoices = new List<Invoice>();
        private List<CollectionReceipt> allReceipts = new List<CollectionReceipt>();
        private string currentSortColumn = ""; // Nov 25: no header sort until a column header is clicked (the Sort chip decides the order)
        private bool isSortAscending = true;
        private Button btnToggleForm = null!;
        private Button btnCloseForm = null!;
        private float currentFormWidth = 400F;

        public CollectionView()
        {
            InitializeComponent();
            PageKit.SummaryUnderTitle(pnlSummary, lblSummary, pnlGridHeaderBar, lblGridHeader); // totals line under the title, not cut off at the bottom
            lblSummary.Visible = false; // Nov 26: no "N issued receipts · collected · read-only" line under the title
            Pal.RemapTree(this);
            gridCollections.BringToFront();
            SetupGridColumns();
            InitListChips();
            SetupContextMenu();
            gridCollections.ColumnHeaderMouseClick += (s, e) => {
                if (e.ColumnIndex < 0 || e.ColumnIndex >= gridCollections.Columns.Count) return;
                string col = gridCollections.Columns[e.ColumnIndex].DataPropertyName;
                if (string.IsNullOrEmpty(col)) return;
                if (currentSortColumn == col) isSortAscending = !isSortAscending;
                else { currentSortColumn = col; isSortAscending = true; }
                FilterGridData(); // Nov 25: ApplyListChips orders by this column and the sort glyph is shown
            };
            LoadData();

            btnPrint.Visible = false;

            var menuActions = new ContextMenuStrip();
            menuActions.Items.Add("📊 Export collections to CSV", null, (s, e) => DataExportHelper.ExportToCsv(gridCollections, "Collection_Receipts", "Collections and Payment Receipts"));
            DataExportHelper.BindExportEnabled(gridCollections, menuActions.Items[menuActions.Items.Count - 1]);
            menuActions.Items.Add("🖨️ Print collections register", null, (s, e) => BtnPrint_Click(this, EventArgs.Empty));
            var btnActions = UIThemeHelper.CreateActionsDropdown(menuActions);
            pnlGridActionsFlow.Controls.Add(btnActions);

            // Nov 24: the reference # is only checked (the checklist and Save refuse one already used); typing it no longer searches or opens a saved receipt.

            currentFormWidth = UIThemeHelper.GetAdaptiveDrawerWidth(this, 400F, 460F);
            InitializeFormToggle();
            SetButtonStates(false);
            UIThemeHelper.ApplyTheme(this);
                    InitFullPageForm();
            numAmountPaid.Enabled = false; // Nov 6: always the full amount due (no partial payments)
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && pnlForm.Visible && EscapeGuard.AllowClose(this))
            {
                SetFormVisibility(false);
                return true;
            }
            if (keyData == Keys.Escape && !pnlForm.Visible && collPage == CollPage.Create) { ShowCollListPage(); return true; } // Nov 28: Esc on the creation page = Back
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void InitializeFormToggle()
        {
            btnToggleForm = new Button
            {
                Text = "📝 + New / form ▾",
                Size = new Size(150, 30),
                BackColor = Pal.C(30, 41, 59),
                ForeColor = Pal.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 4, 8, 4)
            };
            btnToggleForm.FlatAppearance.BorderSize = 0;
            btnToggleForm.Click += (s, e) => { if (pnlForm.Visible) { if (FormGuard.ConfirmDiscard(this)) SetFormVisibility(false); } else if (keep.Kept) OpenNewRecordForm(); else ShowCollCreatePage(); }; // Nov 28: opens the creation page (a kept draft resumes straight away)
            pnlGridActionsFlow.Controls.Add(btnToggleForm);
            pnlGridActionsFlow.Controls.SetChildIndex(btnToggleForm, 0);

            btnCloseForm = new Button
            {
                Text = "✕ Close",
                Dock = DockStyle.Right,
                Width = 72,
                Height = 30,
                BackColor = Pal.C(241, 245, 249),
                ForeColor = Pal.C(71, 85, 105),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI", FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCloseForm.FlatAppearance.BorderSize = 0;
            btnCloseForm.Click += (s, e) => { if (FormGuard.ConfirmDiscard(this)) SetFormVisibility(false); };
            pnlFormHeaderBar.Controls.Add(btnCloseForm);

            SetFormVisibility(false);
        }


        // ------------------------------------------------------------------ Full-page form (same tab, back button, section cards)
        private FullPageFormKit? formKit;
        /// <summary>Dec 5: "Show notes / remarks on the print", right under the receipt's notes box.</summary>
        private CheckBox chkReceiptNotesOnPrint = null!;
        /// <summary>Dec 7: this receipt's own files (check, deposit slip, 2307), on the last step above Save.</summary>
        private AttachmentPanel collAttach = null!;
        private void InitFullPageForm()
        {
            collAttach = new AttachmentPanel("Check / deposit slip / 2307") { AllowPending = true, Name = "collAttachments" };
            collAttach.SetOwner("Receipt", 0, "");
            BuildVerifyBox();
            chkReceiptNotesOnPrint = NotesOnPrintKit.MakeTick("chkReceiptNotesOnPrint");
            formKit =new FullPageFormKit(this, tblMasterContent, pnlForm, pnlGridCard, pnlFormHeaderBar, lblFormHeader, btnCloseForm, pnlFormBody, pnlFormActionsBar, "Back to receipts");
            formKit.Build(new[]
            {
                new FullPageFormKit.Section("Collection Receipt", "", lblInv, cbInvoice, pnlLinkedInvoice, collTotals),
                new FullPageFormKit.Section("Payment", "Receipt no., the full amount due, method and reference.", BuildReceiptNoField()[0], txtReceiptNo, receiptNumberGuard.Message, receiptNumberGuard.Tick, tblPaymentRow, BuildCollCapLabel(), BuildPaymentDateField()[0], dtpPaymentDate, lblRef, txtRefNo, lblNotes, txtNotes, chkReceiptNotesOnPrint, collAttach.InHost("Attachments: check, deposit slip or 2307 for this receipt"))
            });
            InitCollGuide();
            btnSave.Text = "✔ Complete / Issue Receipt"; // Nov 10: enabled only after the overall amount is ticked as checked
            if (btnToggleForm != null)
            {
                btnToggleForm.Text = "＋ New Collection Receipt"; btnToggleForm.Size = new Size(Dpi(220), Dpi(32));
                UIThemeHelper.SetButtonRole(btnToggleForm, "primary");
            }
            gridCollections.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0 || gridCollections.Rows[e.RowIndex].DataBoundItem is not CollectionReceipt dc) return;
                gridCollections.ClearSelection();
                gridCollections.Rows[e.RowIndex].Selected = true;
                Forms.CollectionReceiptDetailsDialog.ShowFor(this, dc); // Nov 25: an issued receipt is only viewed in its own window (details + print), never edited
            };
            // Nov 25: Enter on a selected receipt opens its details window too
            gridCollections.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter || gridCollections.CurrentRow?.DataBoundItem is not CollectionReceipt er) return;
                e.Handled = true; e.SuppressKeyPress = true;
                Forms.CollectionReceiptDetailsDialog.ShowFor(this, er);
            };
            ApplyCollGuideLayout();
            BuildCollWizard(); // the receipt is a 2-step form (What is being paid → Payment & save), like New Dispatch Order
            SetButtonStates(false);
            SetFormVisibility(false);
        }
        private void OpenNewRecordForm()
        {
            if (keep.Kept) { keep.Resume(this, SetFormVisibility); return; } // a kept draft comes back as it was left, never blank
            ClearFields();
            lblFormHeader.Text = "New collection receipt";
            SetFormVisibility(true);
        }
        // Nov 6: unsaved-typing tracking for the add / edit form (see FormGuard).
        private FormDirtyTracker? formDirty;
        private readonly KeptDraftState keep = new KeptDraftState();
        public bool FormIsOpenAndDirty => pnlForm.Visible && (formDirty?.IsDirty ?? false);
        public void DiscardAndCloseForm() => SetFormVisibility(false);
        public bool HasKeptDraft => keep.Kept;
        public void KeepAndCloseForm()
        {
            // Nov 9: "Keep for later": hide the form but leave the typing in the fields; it reopens when the person returns.
            keep.Keeping = true;
            try { SetFormVisibility(false); } finally { keep.Keeping = false; }
            keep.MarkKept(this, btnToggleForm, () => keep.Resume(this, SetFormVisibility));
        }
        private void SetFormVisibility(bool visible)
        {
            // Nov 6: a form is blank whenever it is opened or left.
            if (!visible && collFormOpen) collPage = CollPage.List; // Nov 28: a closed form (saved, discarded or Back) lands on the list page
            collFormOpen = visible;
            if (visible && tblMasterContent != null) tblMasterContent.Visible = true; // the creation page hides the table that holds the form
            if (!visible && pnlForm.Visible && IsHandleCreated && !keep.Keeping) ClearFields();
            if (visible && !keep.Resuming) wizard?.GoToStep(1); // a form opens on its first step (a kept draft comes back on the step it was left on)
            if (visible) formDirty ??= new FormDirtyTracker(pnlForm);
            if (!keep.Keeping && !(visible && keep.Resuming)) formDirty?.Reset();
            if (visible) keep.Restored(btnToggleForm);
            if (formKit != null) formKit.Show(visible);
            else pnlForm.Visible = visible;
            OnCollFormShown(visible);
            ApplyCollPage();
            MainForm.Instance?.NotifyDrawerToggled(visible);
        }

        public void RefreshData()
        {
            LoadData();
        }

        private void SetupGridColumns()
        {
            gridCollections.AutoGenerateColumns = false;
            gridCollections.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridCollections.ScrollBars = ScrollBars.Both;
            gridCollections.AllowUserToResizeColumns = true;
            gridCollections.ShowCellToolTips = false;
            gridCollections.Columns.Clear();
            gridCollections.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ReceiptNumber", HeaderText = "Receipt #", FillWeight = 13, MinimumWidth = 100, ReadOnly = true });
            gridCollections.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "InvoiceNumber", HeaderText = "Invoice #", FillWeight = 13, MinimumWidth = 100, ReadOnly = true });
            gridCollections.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ClientName", HeaderText = "Client", FillWeight = 16, MinimumWidth = 120, ReadOnly = true }); // Nov 25
            gridCollections.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PaymentDate", HeaderText = "Date", DefaultCellStyle = { Format = "MM/dd/yyyy" }, FillWeight = 11, MinimumWidth = 85, ReadOnly = true });
            gridCollections.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "AmountPaid", HeaderText = "Amount Paid", DefaultCellStyle = { Format = "N2" }, FillWeight = 14, MinimumWidth = 100, ReadOnly = true });
            gridCollections.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PaymentMethod", HeaderText = "Method", FillWeight = 12, MinimumWidth = 85, ReadOnly = true });
            gridCollections.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ReferenceNumber", HeaderText = "Reference #", FillWeight = 14, MinimumWidth = 100, ReadOnly = true });
            gridCollections.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Notes", HeaderText = "Notes", FillWeight = 16, MinimumWidth = 120, ReadOnly = true });
        }

        private void CbInvoice_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (cbInvoice.SelectedIndex >= 0 && cbInvoice.SelectedIndex < unpaidInvoices.Count)
            {
                var t = payTargets[cbInvoice.SelectedIndex]; // Nov 6: a statement or a lone invoice, always the full amount
                cbInvoice.Enabled = false; // Nov 8: once the statement is picked it can't be swapped (Clear form frees it)
                ShowTargetInfo(t);
                if (!t.IsSoa) { var real = MJdatabase.GetInvoices().FirstOrDefault(i => i.Id == t.Invoices[0].Id); if (real != null) PrefillFromSpecialTrip(real); }
            }
            else
            {
                SetLinkedInfo("📄 Linked invoice: (none selected)", "Pick a statement or invoice above");
            }
        }

        private void GridCollections_SelectionChanged(object? sender, EventArgs e)
        {
            // Nov 25: selecting an issued receipt only selects it; it is never loaded into the entry form (double-click opens its details window)
        }

        private void BindCollectionToForm(CollectionReceipt cr)
        {
            // Setting the boxes below fires their change events, so the receipt is held in cr and selectedCollection is set again at the end.
            {
                selectedCollection = cr;
                editTargetInvoice = EditInvoiceFor(cr);
                if (txtReceiptNo != null) txtReceiptNo.Text = cr.ReceiptNumber;
                SetPaymentDate(cr.PaymentDate);
                lblFormHeader.Text = $"Receipt #{cr.ReceiptNumber}";
                SetLinkedInfo(!string.IsNullOrEmpty(cr.InvoiceNumber)
                    ? $"📄 Linked invoice: {cr.InvoiceNumber}"
                    : "📄 Linked invoice: (none)",
                    !string.IsNullOrEmpty(cr.InvoiceNumber) ? $"Linked invoice: {cr.InvoiceNumber}" : "Linked invoice: (none)");
                cbInvoice.Enabled = false; // a saved receipt keeps its statement
                var _amt = cr.AmountPaid;
                if (_amt > numAmountPaid.Maximum) numAmountPaid.Maximum = _amt * 2;
                numAmountPaid.SetSafe(Math.Max(numAmountPaid.Minimum, Math.Min(numAmountPaid.Maximum, _amt)));
                if (!string.IsNullOrWhiteSpace(cr.PaymentMethod) && !cbPaymentMethod.Items.Contains(cr.PaymentMethod)) cbPaymentMethod.Items.Add(cr.PaymentMethod);   // an older receipt keeps the method it was saved with
                cbPaymentMethod.Text = cr.PaymentMethod;
                txtRefNo.Text = cr.ReferenceNumber;
                txtNotes.Text = cr.Notes;
                collAttach?.SetOwner("Receipt", ReceiptFilesOwnerId(cr), cr.ReceiptNumber);   // Dec 7
                chkReceiptNotesOnPrint.Checked = MJdatabase.GetNotesOnPrint("CollectionReceipts", cr.Id).Show;   // Dec 5: the saved print tick
            }
            selectedCollection = cr;
            SetButtonStates(true);
        }

        private void LoadData()
        {
            try
            {
                // Nov 10: the payment method is one of these four (the list is fixed).
                cbPaymentMethod.Items.Clear();
                foreach (var m in new[] { "Check", "Cash", "Bank Transfer", "GCash" }) cbPaymentMethod.Items.Add(m);

                LoadPayTargets(); // Nov 6: statements and lone invoices with nothing paid yet

                allReceipts = GroupReceipts(MJdatabase.GetCollectionReceipts()); // one row per receipt number
                FillReceiptClients(allReceipts); // Nov 25: the client of each receipt (display only)
                RebuildClientChip();
                FilterGridData();
                if (!pnlForm.Visible) RefreshCollReady();
                var receipts = allReceipts; // Nov 25: the list shows every issued (completed) receipt, read-only

                decimal totalPaid = receipts.Sum(c => c.AmountPaid);
                lblSummary.Text = receipts.Count == 0
                    ? "No receipts issued yet. Statements and invoices waiting for payment are listed above."
                    : $"{receipts.Count:N0} issued receipt{(receipts.Count == 1 ? "" : "s")} · ₱{totalPaid:N2} collected · read-only. Double-click one to see its details or print it.";
            }
            catch (Exception ex)
            { ErrLog.Error("CollectionView", ex); 
                MessageBox.Show($"Failed to load collection records: {ex.Message}", "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnSave_Click(object? sender, EventArgs e)
        {
            if (!CollGateBeforeSave()) return;
            try { SaveNewReceipt(); } // Nov 6: one receipt for the statement or invoice, full amount, typed receipt no.
            catch (Exception ex)
            { ErrLog.Error("CollectionView", ex);
                MessageBox.Show($"Failed to record collection receipt: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { CollSaveFinished(); }
        }

        /// <summary>Nov 24: a receipt is only ever issued (Status Completed, full amount). An issued receipt can't be edited. Nov 25: no longer used to filter the list (it shows the completed receipts, read-only); kept for other code and tests.</summary>
        internal static bool IsOpenReceipt(CollectionReceipt r) => !string.Equals(r.Status, "Completed", StringComparison.OrdinalIgnoreCase);

        private void BtnUpdate_Click(object? sender, EventArgs e)
        {
            if (selectedCollection != null) // Nov 24: no Update for an issued receipt
            {
                QuietBox.Show($"Receipt {selectedCollection.ReceiptNumber} is issued. An issued receipt can't be edited.", "Receipt is issued", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!CollGateBeforeSave()) return;
            try { UpdateSelectedReceipt(); } // Nov 6: receipt no., method, reference and notes; the amount never changes
            catch (Exception ex)
            { ErrLog.Error("CollectionView", ex);
                MessageBox.Show($"Failed to update collection receipt: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { CollSaveFinished(); }
        }

        private void BtnDelete_Click(object? sender, EventArgs e)
        {
            try
            {
                var sel = selectedCollection;
            if (sel == null)
                {
                    MessageBox.Show("Please select a collection receipt to delete.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var res = MessageBox.Show($"Are you sure you want to delete Collection Receipt {sel.ReceiptNumber}?\n\n" + MJdatabase.DeletePolicyNote("CollectionReceipts"), "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (res == DialogResult.Yes)
                {
                    var grp = MJdatabase.GetReceiptRows(sel.ReceiptNumber); // a statement's receipt has one row per invoice
                    if (grp.Count == 0) grp.Add(sel);
                    bool deleted = true;
                    foreach (var row in grp) deleted &= MJdatabase.DeleteRecord("CollectionReceipts", row.Id);
                    if (deleted)
                    {
                        QuietBox.Show(MJdatabase.LastDeleteSummary, "Done", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        ClearFields();
                        LoadData();
                    }
                    else
                    {
                        MessageBox.Show("Failed to delete Collection Receipt. It may be locked or referenced by other financial records.", "Delete Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
            catch (Exception ex)
            { ErrLog.Error("CollectionView", ex); 
                MessageBox.Show($"Delete operation error: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnClear_Click(object? sender, EventArgs e)
        {
            gridCollections.ClearSelection();
            ClearFields();
        }

        private void FilterGridData()
        {
            string q = txtGridSearch.Text.Trim().ToLowerInvariant();
            var listable = allReceipts.ToList(); // Nov 25: the completed (issued) receipts, preview only
            var filtered = string.IsNullOrEmpty(q)
                ? listable
                : listable.Where(r =>
                    (!string.IsNullOrEmpty(r.ReceiptNumber) && r.ReceiptNumber.ToLower().Contains(q)) ||
                    (!string.IsNullOrEmpty(r.InvoiceNumber) && r.InvoiceNumber.ToLower().Contains(q)) ||
                    (!string.IsNullOrEmpty(r.ClientName) && r.ClientName.ToLower().Contains(q)) ||
                    (!string.IsNullOrEmpty(r.PaymentMethod) && r.PaymentMethod.ToLower().Contains(q)) ||
                    (!string.IsNullOrEmpty(r.ReferenceNumber) && r.ReferenceNumber.ToLower().Contains(q)) ||
                    (!string.IsNullOrEmpty(r.Notes) && r.Notes.ToLower().Contains(q))
                ).ToList();

            filtered = ApplyListChips(filtered);
            gridCollections.DataSource = null;
            gridCollections.DataSource = filtered;
            UpdateCollectionSummary(filtered.ToList());
            completedTitleText = filtered.Count == listable.Count
                ? $"Completed Collection receipts ({listable.Count})"
                : $"Completed Collection receipts ({filtered.Count} of {listable.Count})";
            UpdateCollTitles();
            ShowHeaderSortGlyph();
            // Nov 25: nothing is selected until a receipt is clicked; selecting never touches the entry form (selectedCollection stays null)
            gridCollections.ClearSelection();
        }

        private string completedTitleText = "Completed Collection receipts";
        private int collWaitingCount;
        /// <summary>Nov 28: list page title = the completed receipts; the creation page title counts what waits for a receipt.</summary>
        private void UpdateCollTitles()
        {
            lblGridHeader.Text = completedTitleText;
            if (lblCollCreateTitle != null) lblCollCreateTitle.Text = $"For Collection Receipt ({collWaitingCount:N0})";
        }

        private void TxtGridSearch_TextChanged(object? sender, EventArgs e)
        {
            FilterGridData();
        }

        private void BtnClearSearch_Click(object? sender, EventArgs e)
        {
            txtGridSearch.Text = "";
            txtGridSearch.Focus();
        }

        private void BtnPrint_Click(object? sender, EventArgs e)
        {
            PrintHelper.PrintGridReport("Official Collection Receipts Log Statement", gridCollections, "Official collection receipt log including amounts paid, payment channels, and bank/check references.");
        }

        private void BtnPrintSlip_Click(object? sender, EventArgs e)
        {
            var picked = gridCollections.SelectedRows.Count > 0 ? gridCollections.SelectedRows[0].DataBoundItem as CollectionReceipt : null; // Nov 25: the list's clicked row
            if (picked == null)
            {
                QuietBox.Show("Please select a collection receipt from the list first, then click Print Slip.", "Select a Receipt", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            PrintHelper.PrintOfficialCollectionReceipt(picked);
        }

        private void ClearFields()
        {
            MissingInput.ClearAll(this); // Nov 25: a fresh form never shows a stale red box
            selectedCollection = null;
            wizard?.GoToStep(1);
            lblFormHeader.Text = "New collection receipt";
            SetLinkedInfo("📄 Linked invoice: (none selected)", "Pick a statement or invoice above");
            ShowVerifyFor(null);
            cbPaymentMethod.SelectedIndex = -1; cbPaymentMethod.Text = ""; // Nov 6: blank until picked
            editTargetInvoice = null;
            if (txtReceiptNo != null) txtReceiptNo.Text = "";
            receiptNumberGuard?.Reset();
            SetPaymentDate(DateTime.Today); // a new receipt is dated today unless the person picks the earlier day the money came in
            cbInvoice.Enabled = true;
            if (cbInvoice.SelectedIndex >= 0) { cbInvoice.SelectedIndex = -1; cbInvoice.Text = ""; }
            txtRefNo.Text = "";
            txtNotes.Text = "";
            if (collAttach != null) { collAttach.ClearPending(); collAttach.SetOwner("Receipt", 0, ""); }   // Dec 7
            if (chkReceiptNotesOnPrint != null) chkReceiptNotesOnPrint.Checked = false;   // Dec 5: off by default
            if (cbInvoice.SelectedIndex >= 0)
            {
                CbInvoice_SelectedIndexChanged(cbInvoice, EventArgs.Empty);
            }
            else
            {
                numAmountPaid.SetSafe(numAmountPaid.Minimum); // no invoice picked yet: don't keep the last receipt's amount
            }
            SetButtonStates(false);
        }

        private void SetButtonStates(bool isEditing)
        {
            // Nov 24: an issued receipt is read-only: no Update button ever (Update is gone), and no Save while one is shown. Typing a used reference never opens a receipt.
            bool exists = selectedCollection != null;

            saveVisWanted = !exists; updateVisWanted = false;
            btnSave.Enabled = !exists;
            btnUpdate.Enabled = false;
            if (wizard == null) { btnSave.Visible = !exists; btnUpdate.Visible = false; }
            else { btnUpdate.Visible = false; wizard.Refresh(); wizardHeader?.Invalidate(); } // the step form shows Save on the last step only; a saved receipt makes every step clickable
            ApplyButtonVisualState(btnSave, !exists, Pal.C(13, 110, 253), Pal.White);
            ApplyButtonVisualState(btnUpdate, false, Pal.C(25, 135, 84), Pal.White);
            ApplyIssuedReceiptLock(exists);
            collGuideKey = int.MinValue;
            ScheduleCollGuide(); // the checklist decides whether Save / Update can be clicked
        }

        private bool receiptLockApplied;
        /// <summary>Nov 24: a saved (issued) receipt shown in the form is read-only; the boxes are freed again for a new receipt.</summary>
        private void ApplyIssuedReceiptLock(bool locked)
        {
            if (locked == receiptLockApplied) return;
            receiptLockApplied = locked;
            if (txtReceiptNo != null) txtReceiptNo.ReadOnly = locked;
            txtRefNo.ReadOnly = locked; txtNotes.ReadOnly = locked; chkReceiptNotesOnPrint.Enabled = !locked;
            cbPaymentMethod.Enabled = !locked;
            try { dtpPaymentDate.Enabled = !locked; } catch (Exception ex) { ErrLog.Swallowed(ex); }
            if (locked) lblFormHeader.Text += " · issued (read only)";
        }

        private void ApplyButtonVisualState(Button btn, bool enabled, Color enabledBack, Color enabledFore)
        {
            if (enabled)
            {
                btn.BackColor = enabledBack;
                btn.ForeColor = enabledFore;
                btn.Cursor = Cursors.Hand;
            }
            else
            {
                btn.BackColor = Pal.C(226, 232, 240);
                btn.ForeColor = Pal.C(148, 163, 184);
                btn.Cursor = Cursors.Default;
            }
        }

        private void SetupContextMenu()
        {
            RowMenu.Attach(gridCollections, (m, rows) =>
            {
                var crs = rows.Select(r => r.DataBoundItem).OfType<CollectionReceipt>().ToList();
                if (crs.Count == 0) return;
                if (crs.Count > 1)
                {
                    m.Items.AddRange(RowMenu.Header($"💵  {crs.Count} receipts", $"{RowMenu.Money(crs.Sum(c => c.AmountPaid))} collected"));
                    m.Items.Add(RowMenu.Item("Print the selected receipts (table)", () => PrintHelper.PrintSelectedOrAllGridReport("Collection Receipts", gridCollections, "Selected collection receipts.")));
                    m.Items.Add(RowMenu.Item("Copy receipt numbers", () => RowMenu.Copy(this, string.Join(", ", crs.Select(c => c.ReceiptNumber)), "Receipt numbers copied")));
                    m.Items.Add(RowMenu.Sep());
                    m.Items.Add(RowMenu.ExportSub(gridCollections, "Collection_Receipts", "Collection Receipts", () => BtnPrint_Click(this, EventArgs.Empty)));
                    return;
                }
                var cr = crs[0];
                m.Items.AddRange(RowMenu.Header($"💵  Receipt {cr.ReceiptNumber}",
                    $"{RowMenu.Money(cr.AmountPaid)} · {cr.PaymentMethod}{(string.IsNullOrWhiteSpace(cr.ReferenceNumber) ? "" : " #" + cr.ReferenceNumber)} · {Fmt.Date(cr.PaymentDate)} · invoice {cr.InvoiceNumber}"));
                m.Items.Add(RowMenu.Item("Open details", () => Forms.CollectionReceiptDetailsDialog.ShowFor(this, cr)));
                m.Items.Add(RowMenu.Good("Print official receipt (OR)", () => PrintHelper.PrintOfficialCollectionReceipt(cr)));
                m.Items.Add(RowMenu.Sep());
                m.Items.Add(RowMenu.Item($"Show invoice {cr.InvoiceNumber}", () => FinanceHubView.Of(this)?.ShowInvoices(cr.InvoiceNumber), "", !string.IsNullOrWhiteSpace(cr.InvoiceNumber)));
                m.Items.Add(RowMenu.Item("Other payments for this invoice", () => RowMenu.Search(txtGridSearch, cr.InvoiceNumber), "", !string.IsNullOrWhiteSpace(cr.InvoiceNumber)));
                m.Items.Add(RowMenu.CopySub(this, ("Receipt number", cr.ReceiptNumber), ("Invoice number", cr.InvoiceNumber), ("Reference / check #", cr.ReferenceNumber),
                    ("Amount", cr.AmountPaid.ToString("N2")),
                    ("Summary", $"OR {cr.ReceiptNumber}: {RowMenu.Money(cr.AmountPaid)} by {cr.PaymentMethod} on {Fmt.Date(cr.PaymentDate)} for invoice {cr.InvoiceNumber}")));
                m.Items.Add(RowMenu.ExportSub(gridCollections, "Collection_Receipts", "Collection Receipts", () => BtnPrint_Click(this, EventArgs.Empty)));
                // Nov 25: no Void / delete from the list: an issued receipt is preview only
            }, allowMultiSelect: true);
        }
        public void FilterByText(string text)
        {
            if (pnlForm.Visible) SetFormVisibility(false);
            RowMenu.Search(txtGridSearch, text);
        }
        /// <summary>
        /// A payment for a special trip (its service invoice, or an SOA that bills it): the trip's Mode of Payment is
        /// picked and the notes say which trip and destination it is for (only on a new receipt, never over what was typed).
        /// </summary>
        private void PrefillFromSpecialTrip(Invoice inv)
        {
            try
            {
                if (selectedCollection != null) return; // editing an existing receipt: keep it as it was
                var trip = MJdatabase.GetSpecialTripForInvoice(inv.Id);
                if (trip == null) return;
                if (!string.IsNullOrWhiteSpace(trip.ModeOfPayment))
                {
                    int idx = cbPaymentMethod.Items.Cast<object>().ToList().FindIndex(o => string.Equals(o?.ToString()?.Trim(), trip.ModeOfPayment.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (idx >= 0) cbPaymentMethod.SelectedIndex = idx;
                }
                string note = $"Special trip {trip.OrderReference} · Destination: {trip.DestinationAddress}";
                if (string.IsNullOrWhiteSpace(txtNotes.Text)) txtNotes.Text = note;
                AddLinkedNote($"{note}  ·  Mode of payment: {(string.IsNullOrWhiteSpace(trip.ModeOfPayment) ? "not set" : trip.ModeOfPayment)}");
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
        }
        /// <summary>Opens a new receipt for a special trip's payment (its service invoice, or the SOA invoice that bills it).</summary>
        public void PrefillForSpecialTrip(SpecialTrip trip)
        {
            LoadData();
            var links = MJdatabase.GetSpecialTripLinks().TryGetValue(trip.Id, out var l) ? l : null;
            int idx = -1;
            if (links != null && links.InvoiceId > 0) idx = payTargets.FindIndex(t => t.Invoices.Any(x => x.Id == links.InvoiceId));
            if (idx < 0) idx = payTargets.FindIndex(t => t.Invoices.Any(x => x.SpecialTripId == trip.Id));
            if (idx < 0)
            {
                QuietBox.Show($"Special trip {trip.OrderReference} has no unpaid invoice to collect yet. Tick \"With Service Invoice\" on the trip, or bill it on a Statement of Account and issue its invoice first.", "Nothing to collect yet", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            OpenNewRecordForm();
            cbInvoice.SelectedIndex = idx;
            FocusStep(cbInvoice);
        }
        /// <summary>Opens a new receipt with the invoice already picked (from Billing → Record payment).</summary>
        /// <summary>Nov 6 workflow: a new receipt for this statement's full amount (from "Proceed to Collection Receipt" on the SOA).</summary>
        public void PrefillForSoa(int soaId)
        {
            LoadData();
            int idx = payTargets.FindIndex(t => t.SoaId == soaId);
            if (idx < 0)
            {
                QuietBox.Show("This statement has nothing left to collect (it may already be paid).", "Nothing to collect", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            OpenNewRecordForm();
            cbInvoice.SelectedIndex = idx;
            FocusStep(cbInvoice);
        }

        /// <summary>
        /// Dec 3: opens a new receipt for ONE service invoice, even when it is on a statement (the receipt then pays only that invoice).
        /// The list has a statement row per statement, so a lone-invoice row is added to the dropdown for this case (or the statement's own row is used when it holds just this invoice).
        /// </summary>
        public void StartNewReceiptForInvoice(int invoiceId)
        {
            LoadData();
            var ti = MJdatabase.GetTripInvoices().FirstOrDefault(i => i.Id == invoiceId && i.Open);
            if (ti == null)
            {
                QuietBox.Show("This invoice has nothing left to collect (it may already be paid).", "Nothing to collect", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (ti.SoaId <= 0)
            {
                QuietBox.Show($"Invoice {ti.Number} is on no statement. An order is collected through its Statement of Account, so make the statement first.", "Nothing to collect yet", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            OpenNewRecordForm();
            int idx = payTargets.FindIndex(t => t.SoaId == ti.SoaId && t.Invoices.Count == 1 && t.Invoices[0].Id == ti.Id);
            if (idx < 0)
            {
                var lone = new PayTarget { SoaId = ti.SoaId, SoaNumber = ti.SoaNumber, Client = ti.Client, Invoices = new List<TripInvoice> { ti } };
                payTargets.Add(lone);
                unpaidInvoices.Add(TargetAsInvoice(lone));
                string overdue = lone.DueDate.Date < DateTime.Today ? " [Overdue]" : "";
                cbInvoice.Items.Add($"{lone.Title} - {lone.Client} (PHP {lone.Net:N2}){overdue}");
                idx = payTargets.Count - 1;
            }
            cbInvoice.SelectedIndex = idx;
            FocusStep(cbInvoice);
        }

        public void PrefillForInvoice(Invoice inv)
        {
            LoadData();
            int idx = payTargets.FindIndex(t => t.Invoices.Any(x => x.Id == inv.Id)); // on a statement: the receipt pays the whole statement
            if (idx < 0)
            {
                QuietBox.Show($"Invoice {inv.InvoiceNumber} is already paid in full (status: {StatusText.Billing(inv.Status, inv.NetAmount)}).", "Nothing to collect", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            OpenNewRecordForm();
            cbInvoice.SelectedIndex = idx;
            FocusStep(cbInvoice);
        }
    }
}
