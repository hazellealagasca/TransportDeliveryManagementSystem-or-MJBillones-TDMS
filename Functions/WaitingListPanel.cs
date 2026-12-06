using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions
{
    /// <summary>
    /// The worklist at the top of Billing (plan section 4): every trip waiting for its service invoice (scrollable, live search, days waiting
    /// with an amber / red chip). It comes from the shared database function, so the number matches the Dashboard and the tab badge.
    /// Trips blocked by a missing trip report are not shown here; they are in Trip Reports.
    /// </summary>
    public sealed class WaitingListPanel : Panel
    {
        private readonly Label lblHeader = new() { AutoSize = true, Font = new Font("Segoe UI Semibold", 10F), UseMnemonic = false };
        private readonly Button btnAction = new() { AutoSize = true, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Font = UITheme.ButtonFont("Segoe UI Semibold"), Text = "Create Service Invoice", UseMnemonic = false };
        private readonly TextBox txtSearch = new() { Width = 300 };
        private readonly DataGridView grid = new();
        private readonly Label lblEmpty = new() { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill, ForeColor = AppTheme.TextMuted, Font = new Font("Segoe UI", 10F), UseMnemonic = false };
        private readonly System.Windows.Forms.Timer searchTimer = new() { Interval = 200 };
        private List<WaitingSoaRow> invoiceRows = new();

        /// <summary>The person chose a trip to invoice (double-click, Enter or the Invoice button).</summary>
        public event Action<WaitingTripRow>? InvoiceRequested;
        /// <summary>The person chose a statement to invoice (its trips get their service invoices, amounts locked to the statement).</summary>
        public event Action<WaitingSoaRow>? InvoiceStatementRequested;
        /// <summary>Raised after a refresh with the number of trips waiting for an invoice.</summary>
        public event Action<int>? CountChanged;

        public int WaitingForInvoice => invoiceRows.Count;

        public WaitingListPanel()
        {
            Dock = DockStyle.Top;
            Height = (int)Math.Round(190 * DeviceDpi / 96f); // H3: a queue card never takes more than ~190 px, so the ledger below keeps its room
            Padding = new Padding(0, 0, 0, 10);
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(0, 0, 0, 6) };
            btnAction.Click += (s, e) => RequestSelected();
            PageKit.StyleSearch(txtSearch, "Search statement, client, period…");
            txtSearch.TextChanged += (s, e) => { searchTimer.Stop(); searchTimer.Start(); };
            txtSearch.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { txtSearch.Clear(); e.SuppressKeyPress = true; } };
            searchTimer.Tick += (s, e) => { searchTimer.Stop(); Render(); };
            btnAction.Margin = new Padding(0, 0, 6, 0);
            UIThemeHelper.SetButtonRole(btnAction, "primary");
            lblHeader.Margin = new Padding(0, 6, 14, 0);
            txtSearch.Margin = new Padding(0, 2, 10, 0);
            top.Controls.AddRange(new Control[] { lblHeader, txtSearch, btnAction });

            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;   // the tick box is driven from CellClick (one at a time)
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = false;
            grid.BorderStyle = BorderStyle.None;
            grid.BackgroundColor = AppTheme.Surface;
            grid.GridColor = AppTheme.Border;
            grid.RowTemplate.Height = 32;
            grid.ColumnHeadersHeight = 32;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.Canvas;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.TextMuted;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9F);
            grid.DefaultCellStyle.BackColor = AppTheme.Surface;
            grid.DefaultCellStyle.ForeColor = AppTheme.TextPrimary;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.CellClick += Grid_CellClick;   // Dec 7: a tick box (one at a time); a click anywhere else on a row, or its status pill, goes straight to the invoice
            grid.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { RequestSelected(); e.SuppressKeyPress = true; } };
            grid.CellFormatting += Grid_CellFormatting;

            var host = new Panel { Dock = DockStyle.Fill };
            host.Controls.Add(grid);
            host.Controls.Add(lblEmpty);
            Controls.Add(host);
            Controls.Add(top);
            Disposed += (s, e) => searchTimer.Dispose();
        }

        /// <summary>Reads the list again from the database and redraws.</summary>
        public void RefreshData()
        {
            try { invoiceRows = MJdatabase.GetStatementsWaitingForInvoice(); }
            catch (Exception ex) { ErrLog.Swallowed(ex); invoiceRows = new(); }
            Render();
            CountChanged?.Invoke(invoiceRows.Count);
        }

        private static bool Hit(string q, params string[] fields) => fields.Any(f => (f ?? "").Contains(q, StringComparison.OrdinalIgnoreCase));

        private void Render()
        {
            string q = txtSearch.Text.Trim();
            grid.SuspendLayout();
            grid.Columns.Clear(); grid.Rows.Clear();
            var rows = invoiceRows.Where(r => q.Length == 0 || Hit(q, r.SoaNumber, r.ClientName, r.Period, r.IssueDate.ToString("MMM d yyyy") + " " + Fmt.Date(r.IssueDate))).ToList();
            decimal expected = rows.Sum(r => r.Total);
            lblHeader.Text = $"{invoiceRows.Count} Statement{(invoiceRows.Count == 1 ? "" : "s")} of Account waiting for their service invoice" + (expected > 0 ? $" · ₱{expected:N2} total due" : "");
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "colPick", ReadOnly = true, HeaderText = "", FillWeight = 4, MinimumWidth = 36, SortMode = DataGridViewColumnSortMode.NotSortable });
            AddCol("SOA #", 14); AddCol("Client", 24); AddCol("Statement date", 12); AddCol("Period covered", 22); AddCol("Trips to invoice", 10); AddCol("Total due", 12); AddCol("Waiting", 10); AddCol("Status", 16);
            using (var bold = new Font(grid.Font, FontStyle.Bold)) grid.Columns[8].MinimumWidth = TextRenderer.MeasureText(DispatchStage.LabelInvoice, bold).Width + (int)Math.Ceiling(24 * (DeviceDpi / 96.0)); // Nov 28: wide enough for the whole pill text
            grid.Columns[8].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            foreach (var r in rows)
            {
                int i = grid.Rows.Add(pickedNo.Length > 0 && r.SoaNumber == pickedNo, r.SoaNumber, r.ClientName, Fmt.Short(r.IssueDate), r.Period, r.TripsToInvoice, r.Total > 0 ? $"₱{r.Total:N2}" : "", r.DaysWaiting == 0 ? "today" : r.DaysWaiting == 1 ? "1 day" : $"{r.DaysWaiting} days", DispatchStage.LabelInvoice);
                grid.Rows[i].Tag = r;
            }
            lblEmpty.Text = invoiceRows.Count == 0 ? "All caught up — no Statement of Account is waiting for its service invoice." : "No statement matches your search.";
            grid.ResumeLayout();
            lblEmpty.Visible = rows.Count == 0;
            lblEmpty.BringToFront();
            grid.Visible = rows.Count > 0;
            btnAction.Enabled = rows.Any(r => r.SoaNumber == pickedNo) && pickedNo.Length > 0;
        }

        private void AddCol(string header, float weight) =>
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = header, FillWeight = weight, MinimumWidth = 60, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });

        private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].HeaderText != "Waiting") return;
            int days = grid.Rows[e.RowIndex].Tag is WaitingSoaRow t ? t.DaysWaiting : 0;
            string age = MJdatabase.WaitingAge(days);
            e.CellStyle.Font = new Font("Segoe UI Semibold", 9F);
            if (age == "Red") e.CellStyle.ForeColor = AppTheme.DangerText;
            else if (age == "Amber") e.CellStyle.ForeColor = AppTheme.WarningText;
            else e.CellStyle.ForeColor = AppTheme.TextMuted;
            if (age != "Normal") e.Value = (age == "Red" ? "● " : "◐ ") + e.Value;
        }

        private string pickedNo = "";   // Dec 7: the one ticked statement (a tick box acts like a radio)

        /// <summary>The tick box column toggles ONE statement; a click anywhere else on a row (or on its status pill) picks that statement and goes straight on to its invoice.</summary>
        private void Grid_CellClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Rows[e.RowIndex].Tag is not WaitingSoaRow row) return;
            bool tickColumn = grid.Columns[e.ColumnIndex].Name == "colPick";
            if (tickColumn) { Pick(pickedNo == row.SoaNumber ? "" : row.SoaNumber); return; }
            Pick(row.SoaNumber);
            RequestSelected();
        }

        /// <summary>Ticks one statement (or none), unticking any other.</summary>
        private void Pick(string soaNumber)
        {
            pickedNo = soaNumber ?? "";
            grid.CancelEdit();
            foreach (DataGridViewRow gr in grid.Rows)
                if (gr.Tag is WaitingSoaRow r) gr.Cells["colPick"].Value = pickedNo.Length > 0 && r.SoaNumber == pickedNo;
            btnAction.Enabled = pickedNo.Length > 0;
            grid.InvalidateColumn(0);
        }

        private void RequestSelected()
        {
            var row = grid.Rows.Cast<DataGridViewRow>().Select(g => g.Tag).OfType<WaitingSoaRow>().FirstOrDefault(r => pickedNo.Length > 0 && r.SoaNumber == pickedNo);
            if (row == null) return;
            if (row.Special != null) InvoiceRequested?.Invoke(row.Special); else InvoiceStatementRequested?.Invoke(row);
        }
    }
}
