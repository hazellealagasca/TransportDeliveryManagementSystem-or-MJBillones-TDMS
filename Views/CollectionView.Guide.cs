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
    /// Payments guidance on the receipt form: a payment is always for an issued invoice, can never be more than its
    /// balance (hard cap), needs a reference for non-cash methods, can't reuse a reference, and the checklist gates Save.
    /// </summary>
    public partial class CollectionView
    {
        private PaymentSummaryStrip collStrip = null!;
        private WorkflowStepper collStepper = null!;
        private ValidationChecklist collChecklist = null!;
        private HelpDrawer collHelp = null!;
        private Label lblCollBlocked = null!;
        private Label lblCollCap = null!;
        private CollectionReadyPanel collReady = null!;
        private Panel? collBottomSpacer;
        private readonly System.Windows.Forms.Timer collGuideTimer = new System.Windows.Forms.Timer { Interval = 250 };
        private bool collSaving;
        private Invoice? collInvoice;          // the invoice this receipt pays
        private decimal collPaidOthers;        // paid on it by other receipts
        private int collGuideKey = int.MinValue;
        private int Dpi(int v) => (int)Math.Round(v * DeviceDpi / 96f);

        /// <summary>Hint under the amount: the most that can be paid (placed in the Payment section).</summary>
        private Label BuildCollCapLabel()
        {
            lblCollCap = new Label { Height = Dpi(22), Font = new Font("Segoe UI Semibold", 8.75F), ForeColor = AppTheme.TextMuted, UseMnemonic = false, TextAlign = ContentAlignment.TopLeft };
            return lblCollCap;
        }
        private void InitCollGuide()
        {
            if (formKit == null) return;
            formKit.Compact = true;
            formKit.Restyle();
            collStrip = new PaymentSummaryStrip { Cursor = Cursors.Hand };
            collStrip.Click += (s, e) => ShowCollChecklist();
            new ToolTip().SetToolTip(collStrip, "The invoice being paid and its full amount due (payments are always in full). Click to see the checklist.");
            formKit.AddStrip(collStrip);
            collStepper = new WorkflowStepper("Trip report completed", "Invoice issued", "Payment filled", "Review", "Validated & ready");
            collHelp = new HelpDrawer("How this works",
                "1. One receipt pays a whole statement of account (all its service invoices) or one service invoice that is not on a statement. Only those with nothing paid yet are listed.\n" +
                "2. Type the Collection Receipt No. from the printed receipt: 4 to 8 digits, never used before. The amount is always the full amount due (no partial payments).\n" +
                "3. Cash needs no reference. Cheque, bank transfer, online and other payments need the cheque / transaction number, and the same number can't be recorded twice.\n" +
                "4. The payment date is the day the money was received: today by default, or an earlier day (for example a cheque collected on Friday). It can't be in the future or before the invoice date.\n" +
                "5. All checks must be green before Save. Every invoice it pays turns Paid.");
            collChecklist = new ValidationChecklist { Revealed = false }; // Dec 5: nothing about problems shows until a Next / Save click fails
            collStrip.Revealed = false;
            formKit.AddBodyTop(new Panel { Height = Dpi(8), BackColor = AppTheme.Canvas });
            formKit.AddBodyTop(collHelp);
            formKit.AddBodyTop(collStepper);
            collBottomSpacer = new Panel { Height = Dpi(16), BackColor = AppTheme.Canvas };
            formKit.AddBodyBottom(collBottomSpacer);
            formKit.AddBodyBottom(collChecklist);
            lblCollBlocked = new Label { AutoSize = true, Font = new Font("Segoe UI Semibold", 9.25F), ForeColor = AppTheme.DangerText, Margin = new Padding(0, Dpi(11), Dpi(12), 0), Cursor = Cursors.Hand, UseMnemonic = false };
            lblCollBlocked.Click += (s, e) => ShowCollChecklist();
            formKit.Actions?.Controls.Add(lblCollBlocked);
            foreach (var sb in new[] { btnSave, btnUpdate }) ConfirmGate.SkipConfirmWhen(sb, () => { UpdateCollGuide(); return collChecklist.Failed > 0; }); // Dec 5: with something missing the click shows what to fix instead of asking "Are you sure?"
            InputGuard.MoneyOnly(numAmountPaid);
            InputGuard.ReferenceDashOnly(txtRefNo, Functions.DailyRules.ReferenceMax); // Nov 12
            collGuideTimer.Tick += (s, e) => { collGuideTimer.Stop(); UpdateCollGuide(); };
            cbInvoice.SelectedIndexChanged += (s, e) => { collGuideKey = int.MinValue; ScheduleCollGuide(); };
            numAmountPaid.ValueChanged += (s, e) => ScheduleCollGuide();
            numAmountPaid.KeyUp += (s, e) => ScheduleCollGuide();
            cbPaymentMethod.TextChanged += (s, e) => ScheduleCollGuide();
            txtRefNo.TextChanged += (s, e) => ScheduleCollGuide();
            collReady = new CollectionReadyPanel();
            collReady.PaymentRequested += OpenPayTarget;
            collReady.CountChanged += n => { FinanceHubView.Of(this)?.SetTabBadge("Collections", n); collWaitingCount = n; UpdateCollTitles(); }; // Nov 26: the page title counts them too
            BuildCollCreatePage(); // Nov 28: the waiting list lives on the creation page
            RefreshCollReady();
        }
        /// <summary>The field a checklist line is about (null = no single field). Receipt no., method, reference and date are on step 2; the statement / invoice is on step 1.</summary>
        private Control? ControlForCheck(PaymentCheck c)
        {
            string t = c.Text;
            if (t.Contains("Receipt No.", StringComparison.OrdinalIgnoreCase)) return txtReceiptNo;
            if (t.Contains("payment method", StringComparison.OrdinalIgnoreCase)) return cbPaymentMethod;
            if (t.Contains("reference", StringComparison.OrdinalIgnoreCase) || t.Contains("cheque no", StringComparison.OrdinalIgnoreCase)) return txtRefNo;
            if (t.Contains("payment date", StringComparison.OrdinalIgnoreCase)) return dtpPaymentDate;
            if (t.Contains("statement", StringComparison.OrdinalIgnoreCase) || t.Contains("invoice", StringComparison.OrdinalIgnoreCase)) return cbInvoice;
            return null;
        }
        /// <summary>
        /// Guidance on the step-by-step receipt form: only the open problems are listed, a line jumps to the field it is about (on whichever
        /// step it is), the figures strip shows the amount due, and the stacked guidance bars are hidden (the step header replaces them).
        /// Layout only: every field, handler and rule is the same.
        /// </summary>
        private void ApplyCollGuideLayout()
        {
            if (formKit == null || collChecklist == null) return;
            collChecklist.ShowOnlyProblems = true;
            collChecklist.FocusResolver = c =>
            {
                var target = ControlForCheck(c);
                wizard?.ShowStepFor(target);
                return target;
            };
            collStrip.NetCaption = "Amount due";
            collStrip.FirstCaption = "Billed (amount + fuel)"; collStrip.SecondCaption = "Withholding tax"; // Nov 7: the statement's withholding is the only thing taken off
            collStrip.ShowPayment = false; // "Payment: Unpaid" means nothing on a receipt that is not recorded yet
            foreach (var h in new Control[] { collStepper, collHelp }) { h.Visible = false; h.Height = 0; }
        }
        private void ScheduleCollGuide()
        {
            if (collGuideTimer == null || collChecklist == null || !pnlForm.Visible) return;
            collGuideTimer.Stop();
            collGuideTimer.Start();
        }
        private void OnCollFormShown(bool visible)
        {
            if (collChecklist == null) return;
            collChecklist.Revealed = false; ApplyCollReveal(); // Dec 5: opened or closed, the problem list starts hidden again
            if (!visible) { collGuideTimer.Stop(); RefreshCollReady(); return; }
            collSaving = false;
            collGuideKey = int.MinValue;
            UpdateCollGuide();
        }
        /// <summary>The list of statements / invoices waiting for payment (the same list the receipt form offers).</summary>
        private void RefreshCollReady() => collReady?.RefreshData();
        private static bool IsCash(string method) => string.Equals(method.Trim(), "Cash", StringComparison.OrdinalIgnoreCase);
        /// <summary>The invoice being paid and what other receipts already paid on it (reloaded when the invoice or receipt changes).</summary>
        private void ReloadCollInvoice()
        {
            int key = selectedCollection != null ? -selectedCollection.Id : (cbInvoice.SelectedIndex >= 0 && cbInvoice.SelectedIndex < unpaidInvoices.Count ? 1 + cbInvoice.SelectedIndex : 0);
            if (key == collGuideKey) return;
            collGuideKey = key;
            collInvoice = null; collPaidOthers = 0;
            try
            {
                if (selectedCollection != null)
                {
                    collInvoice = editTargetInvoice ?? EditInvoiceFor(selectedCollection);
                    if (collInvoice != null) collPaidOthers = Math.Max(0, collInvoice.NetAmount - selectedCollection.AmountPaid);
                }
                else if (key > 0)
                {
                    collInvoice = unpaidInvoices[cbInvoice.SelectedIndex];
                    collPaidOthers = 0; // only statements / invoices with nothing paid are listed
                }
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
            // Hard cap: the box can't go above the balance.
            if (collInvoice != null)
            {
                decimal cap = Math.Max(0, collInvoice.NetAmount - collPaidOthers);
                if (cap >= numAmountPaid.Minimum)
                {
                    if (numAmountPaid.Value > cap) numAmountPaid.SetSafe(cap);
                    numAmountPaid.Maximum = cap;
                }
                lblCollCap.Text = $"Amount: ₱{cap:N2}, the full amount due (one receipt pays it all)";
            }
            else
            {
                numAmountPaid.Maximum = 100000000;
                lblCollCap.Text = "";
            }
        }
        private List<PaymentCheck> ComputeCollChecks()
        {
            var checks = new List<PaymentCheck>();
            bool editing = selectedCollection != null;
            var inv = collInvoice;
            if (editing) checks.Add(new PaymentCheck($"Receipt {selectedCollection!.ReceiptNumber} is issued: an issued receipt can't be edited", false)); // Nov 24
            checks.Add(new PaymentCheck(inv == null ? (editing ? "The invoice of this receipt was not found" : "Pick the statement or invoice being paid") : $"Invoice {inv.InvoiceNumber} · {inv.ClientName}", inv != null));
            receiptNumberGuard?.Recheck();
            var rnCheck = receiptNumberGuard?.Current;
            string? rnWhy = rnCheck != null && rnCheck.Blocked ? rnCheck.Why() : null;
            bool rnTick = receiptNumberGuard != null && receiptNumberGuard.TickMissing;
            string rnText = (txtReceiptNo?.Text ?? "").Trim();
            checks.Add(new PaymentCheck(rnWhy ?? (rnTick ? "Tick the confirmation under the Collection Receipt No. (same digits as another document)" : editing ? $"Collection Receipt No. {rnText} (this receipt)" : $"Collection Receipt No. {rnText} is free"), rnWhy == null && !rnTick));
            decimal amt = numAmountPaid.Value;
            if (inv != null)
            {
                bool issued = !RowMenu.Is(inv.Status, "Draft") && inv.NetAmount > 0;
                checks.Add(new PaymentCheck(issued ? "Invoice is issued with an amount" : "Invoice is incomplete (no amount) — finish it in Billing first", issued));
                // Nov 6: payments are always the full amount due (no part payments, no balance).
                decimal due = Math.Max(0, inv.NetAmount - collPaidOthers);
                checks.Add(new PaymentCheck(amt == due ? $"Full amount due (₱{due:N2})" : $"₱{amt:N2} is not the full amount due of ₱{due:N2}", amt == due));
                var dateWhy = MJdatabase.CheckPaymentDate(dtpPaymentDate.Value.Date, inv.IssueDate);
                checks.Add(new PaymentCheck(dateWhy ?? (dtpPaymentDate.Value.Date == DateTime.Today ? "Payment date is today, on or after the invoice date" : $"Payment date {Fmt.Date(dtpPaymentDate.Value)} is on or after the invoice date"), dateWhy == null));
            }
            checks.Add(new PaymentCheck(amt > 0 ? "Amount is more than ₱0.00" : "Enter the amount paid", amt > 0));
            string method = cbPaymentMethod.Text.Trim();
            checks.Add(new PaymentCheck(method.Length > 0 ? $"Payment method: {method}" : "Choose the payment method", method.Length > 0));
            string refNo = txtRefNo.Text.Trim();
            if (method.Length > 0 && !IsCash(method))
                checks.Add(new PaymentCheck(refNo.Length > 0 ? "Reference / cheque no. entered" : $"Enter the reference / cheque no. for {method}", refNo.Length > 0));
            if (refNo.Length > 0)
            {
                var dup = allReceipts.FirstOrDefault(r => (selectedCollection == null || r.Id != selectedCollection.Id) && string.Equals(r.ReferenceNumber?.Trim(), refNo, StringComparison.OrdinalIgnoreCase));
                checks.Add(new PaymentCheck(dup == null ? "Reference no. not used before" : $"Reference {refNo} is already on receipt {dup.ReceiptNumber} ({Fmt.Date(dup.PaymentDate)})", dup == null));
            }
            return checks;
        }
        /// <summary>
        /// The rows of "What is being paid". For a statement: Client, Statement / invoice, Invoiced, Due, then the five computation rows (Nov 12: the fuel
        /// surcharge is inside Total Sales), worked out by SoaTotals over its invoices' freight and fuel. The amount actually paid is always the stored NetAmount:
        /// when the computation doesn't come to it (a statement saved under the older rule and not saved again) the older rows are shown with a note. An invoice
        /// on no statement keeps amount + fuel surcharge, with no VAT or withholding.
        /// </summary>
        public static (string, string)[] ReceiptTapeRows(Invoice inv)
        {
            var rows = new List<(string, string)>
            {
                ("Client", inv.ClientName ?? ""), ("Statement / invoice", inv.InvoiceNumber ?? ""), ("Invoiced", Fmt.Date(inv.IssueDate)), ("Due", Fmt.Date(inv.DueDate))
            };
            if (inv.SoaId > 0)
            {
                var t = SoaTotals.From(inv.Freight, inv.FuelSurcharge);
                if (SoaTotals.IsNewRule(t.TotalSales, t.Withholding, inv.NetAmount))
                {
                    rows.Add(("Total Sales + Fuel surcharge (VAT Inclusive)", "₱" + t.TotalSales.ToString("N2")));
                    rows.Add(("Less: VAT (12%)", "₱" + t.Vat.ToString("N2")));
                    rows.Add(("Amount: Net of VAT", "₱" + t.NetOfVat.ToString("N2")));
                    rows.Add(("Less: Withholding Tax (2%)", "₱" + t.Withholding.ToString("N2")));
                    return rows.ToArray();
                }
                rows.Add(("Amount", "₱" + inv.Freight.ToString("N2"))); rows.Add(("Fuel surcharge", "₱" + inv.FuelSurcharge.ToString("N2")));
                rows.Add(("Less: withholding tax (from the statement)", "₱" + inv.Deductions.ToString("N2")));
                rows.Add(("Saved with the older computation — open and save the statement to update", ""));
                return rows.ToArray();
            }
            rows.Add(("Amount", "₱" + inv.Freight.ToString("N2"))); rows.Add(("Fuel surcharge", "₱" + inv.FuelSurcharge.ToString("N2")));
            rows.Add(("Less: withholding tax (from the statement)", "₱" + inv.Deductions.ToString("N2")));
            return rows.ToArray();
        }
        private void UpdateCollGuide()
        {
            if (collChecklist == null || !pnlForm.Visible) return;
            ReloadCollInvoice();
            var checks = ComputeCollChecks();
            collChecklist.SetChecks(checks);
            int fails = collChecklist.Failed, warns = collChecklist.Warnings;
            var inv = collInvoice;
            decimal amt = numAmountPaid.Value;
            if (inv != null) collStrip.SetTotals(inv.TotalAmount, inv.Deductions, collPaidOthers, Math.Max(0, inv.NetAmount - collPaidOthers - amt), fails, warns, due: inv.NetAmount);
            else collStrip.SetTotals(0, 0, 0, 0, fails, warns);
            bool editing = selectedCollection != null;
            if (editing) collStepper.SetProgress(4, $"Receipt {selectedCollection!.ReceiptNumber} is issued — it is complete and can't be edited.");
            else if (inv == null) collStepper.SetProgress(unpaidInvoices.Count > 0 ? 1 : 0, unpaidInvoices.Count > 0
                ? $"{unpaidInvoices.Count} statement{(unpaidInvoices.Count == 1 ? " or invoice is" : "s or invoices are")} waiting for payment — pick the one being paid in full."
                : "No invoices are waiting for payment.");
            else if (fails > 0) collStepper.SetProgress(2, $"Review: {fails} item{(fails == 1 ? "" : "s")} to fix — see the checklist at the bottom.");
            else collStepper.SetProgress(4, "✓ Validated — Payment Completed records the full amount and marks the statement and its invoices Paid.");
            string method = cbPaymentMethod.Text.Trim();
            FieldMarks.Mark(txtRefNo, checks.Any(c => !c.Passed && c.Text.StartsWith("Reference") || !c.Passed && c.Text.StartsWith("Enter the reference")) ? FieldState.Bad : txtRefNo.Text.Trim().Length > 0 ? FieldState.Ok : FieldState.None);
            FieldMarks.Mark(numAmountPaid, checks.Any(c => !c.Passed && (c.Text.Contains("full amount due") || c.Text.StartsWith("Enter the amount"))) ? FieldState.Bad : amt > 0 ? FieldState.Ok : FieldState.None);
            bool ok = !collSaving; // Dec 5: the main button stays enabled while something is missing: clicking it shows what to fix
            if (saveVisWanted) { btnSave.Enabled = ok; ApplyButtonVisualState(btnSave, ok, Pal.C(13, 110, 253), Pal.White); } // (the step form shows Save / Update on the last step only, so "wanted", not Visible)
            if (updateVisWanted) { btnUpdate.Enabled = ok; ApplyButtonVisualState(btnUpdate, ok, Pal.C(25, 135, 84), Pal.White); }
            lblCollBlocked.Text = fails > 0 ? $"✗ {fails} to fix before saving" : "";
            ApplyCollReveal();
        }
        /// <summary>Dec 5: what the problem list, the header cell and the bottom "to fix" note show follows one flag: the list's Revealed.</summary>
        private void ApplyCollReveal()
        {
            if (collChecklist == null) return;
            bool r = collChecklist.Revealed;
            collStrip.Revealed = r;
            if (collBottomSpacer != null) collBottomSpacer.Visible = r && OnLastWizardStep;
            lblCollBlocked.Visible = r && collChecklist.Failed > 0 && OnLastWizardStep;
        }
        /// <summary>A Next click failed on step 1: the header count shows (the list itself lives on the payment step).</summary>
        private void RevealCollOnMiss()
        {
            if (collChecklist == null) return;
            collChecklist.Revealed = true;
            ApplyCollReveal();
        }
        private bool CollGateBeforeSave()
        {
            if (collSaving) return false;
            if (collChecklist == null) return true;
            collGuideKey = int.MinValue; // re-read the balance from the database
            UpdateCollGuide();
            if (collChecklist.Failed > 0)
            {
                // Dec 5: the first failed try shows the list, tints the missing fields and focuses the first one (a problem on the first step takes the person back there).
                var firstProblem = collChecklist.RevealProblems(FindForm());
                ApplyCollReveal();
                if (firstProblem == null) formKit?.ScrollTo(collChecklist);
                return false;
            }
            collSaving = true;
            btnSave.Enabled = false;
            btnUpdate.Enabled = false;
            return true;
        }
        private void CollSaveFinished()
        {
            collSaving = false;
            if (pnlForm.Visible) UpdateCollGuide(); else SetButtonStates(selectedCollection != null);
        }
    }
}
