using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions
{
    /// <summary>
    /// The list on the "Creation of Statement of Account" page (Dec 4), built like <see cref="WaitingListPanel"/> on the service invoice page:
    /// count line, search box, a primary "Statement ▸" button (greyed until a trip report is ticked) and the completed trip reports that have
    /// no statement yet, for all clients. A statement is for ONE client: once a row is ticked, the rows of other clients are greyed and can't be ticked.
    /// </summary>
    public sealed class StatementReadyPanel : Panel
    {
        private readonly Label lblHeader = new() { AutoSize = true, Font = new Font("Segoe UI Semibold", 10F), UseMnemonic = false };
        private readonly Label lblHint = new() { AutoSize = true, ForeColor = AppTheme.TextMuted, Font = new Font("Segoe UI", 9F), UseMnemonic = false };
        private readonly Button btnMake = new() { AutoSize = true, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Font = UITheme.ButtonFont("Segoe UI Semibold"), Text = "Create Statement Of Account", UseMnemonic = false };
        private readonly TextBox txtSearch = new() { Width = 300 };
        private readonly DataGridView grid = new();
        private readonly Label lblEmpty = new() { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill, ForeColor = AppTheme.TextMuted, Font = new Font("Segoe UI", 10F), UseMnemonic = false };
        private readonly System.Windows.Forms.Timer searchTimer = new() { Interval = 200 };
        private List<ReadyInvoiceRow> all = new();
        private readonly HashSet<int> picked = new();
        private bool rendering;
        private string? note; // shown once next to the button after the next redraw

        /// <summary>The person asked for a statement of these trip reports (all of one client).</summary>
        public event Action<string, List<ReadyInvoiceRow>>? StatementRequested;
        /// <summary>Raised after a refresh with the number of trip reports waiting for a statement.</summary>
        public event Action<int>? CountChanged;
        public int Count => all.Count;

        public StatementReadyPanel()
        {
            Dock = DockStyle.Top;
            Height = (int)Math.Round(190 * DeviceDpi / 96f);
            Padding = new Padding(0, 0, 0, 10);
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(0, 0, 0, 6) };
            btnMake.Click += (s, e) => Request();
            PageKit.StyleSearch(txtSearch, "Search trip report, client, destination…");
            txtSearch.TextChanged += (s, e) => { searchTimer.Stop(); searchTimer.Start(); };
            txtSearch.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { txtSearch.Clear(); e.SuppressKeyPress = true; } };
            searchTimer.Tick += (s, e) => { searchTimer.Stop(); Render(); };
            btnMake.Margin = new Padding(0, 0, 10, 0);
            UIThemeHelper.SetButtonRole(btnMake, "primary");
            lblHeader.Margin = new Padding(0, 6, 14, 0);
            txtSearch.Margin = new Padding(0, 2, 10, 0);
            lblHint.Margin = new Padding(0, 7, 0, 0);
            top.Controls.AddRange(new Control[] { lblHeader, txtSearch, btnMake, lblHint });

            grid.Dock = DockStyle.Fill;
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
            grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += Grid_CellValueChanged;
            grid.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { Request(); e.SuppressKeyPress = true; } };
            grid.CellFormatting += Grid_CellFormatting;

            var host = new Panel { Dock = DockStyle.Fill };
            host.Controls.Add(grid);
            host.Controls.Add(lblEmpty);
            Controls.Add(host);
            Controls.Add(top);
            Disposed += (s, e) => searchTimer.Dispose();
        }

        /// <summary>Reads the list again from the database and redraws (keeps the ticks that are still valid).</summary>
        public void RefreshData(bool clearTicks = false)
        {
            try
            {
                var today = DateTime.Today;
                all = MJdatabase.GetTripReportsWaitingForStatement().Select(c => new ReadyInvoiceRow
                {
                    InvoiceId = c.DeliveryId, InvoiceNumber = c.Kind.Length > 0 ? c.Kind : c.TripReportNumber, TripNumber = c.DispatchNumber, ClientName = c.ClientName, Kind = c.Kind.Length > 0 ? c.Kind : "Normal",
                    TripDate = c.ReportDate, IssueDate = c.ReportDate, Destination = c.Route ?? "", Net = 0m, DaysWaiting = Math.Max(0, (int)(today - c.ReportDate.Date).TotalDays)
                }).ToList();
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); all = new(); }
            if (clearTicks) picked.Clear();
            picked.IntersectWith(all.Select(r => r.InvoiceId));
            Render();
            CountChanged?.Invoke(all.Count);
        }

        private static bool Hit(string q, params string[] fields) => fields.Any(f => (f ?? "").Contains(q, StringComparison.OrdinalIgnoreCase));
        private static string ClientKey(ReadyInvoiceRow r) => r.ClientName.Trim().ToUpperInvariant();
        /// <summary>The client of the ticked rows (a statement is for one client), or null while nothing is ticked.</summary>
        private string? PickedClient() => all.Where(r => picked.Contains(r.InvoiceId)).Select(ClientKey).FirstOrDefault();

        private void Render()
        {
            rendering = true;
            try
            {
                string q = txtSearch.Text.Trim();
                var rows = all.Where(r => q.Length == 0 || Hit(q, r.InvoiceNumber, r.TripNumber, r.ClientName, r.Destination, Fmt.Short(r.TripDate), r.TripDate.ToString("MMM d yyyy"))).ToList();
                string? mine = PickedClient();
                grid.SuspendLayout();
                grid.Columns.Clear(); grid.Rows.Clear();
                grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "", FillWeight = 4, MinimumWidth = 34, SortMode = DataGridViewColumnSortMode.NotSortable });
                AddCol("Trip report #", 14); AddCol("Dispatch", 14); AddCol("Client", 22); AddCol("Destination", 22); AddCol("Date completed", 12); AddCol("Waiting", 9); AddCol("Status", 16);
                using (var bold = new Font(grid.Font, FontStyle.Bold))   // wide enough for the whole pill text
                    grid.Columns[7].MinimumWidth = TextRenderer.MeasureText(DispatchStage.LabelSoa, bold).Width + (int)Math.Ceiling(24 * (DeviceDpi / 96.0));
                grid.Columns[7].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                foreach (var r in rows)
                {
                    int i = grid.Rows.Add(picked.Contains(r.InvoiceId), r.InvoiceNumber, r.TripNumber, r.ClientName, r.Destination, Fmt.Short(r.TripDate), r.DaysWaiting == 0 ? "today" : r.DaysWaiting == 1 ? "1 day" : $"{r.DaysWaiting} days", DispatchStage.LabelSoa);
                    grid.Rows[i].Tag = r;
                    if (mine != null && mine != ClientKey(r)) grid.Rows[i].Cells[0].ReadOnly = true;   // another client: greyed (see CellFormatting) and can't be ticked
                }
                grid.ResumeLayout();
                lblHeader.Text = $"{all.Count} trip report{(all.Count == 1 ? "" : "s")} waiting for their Statement of Account";
                lblEmpty.Text = all.Count == 0 ? "All caught up — no trip report is waiting for its Statement of Account." : "No trip report matches your search.";
                lblEmpty.Visible = rows.Count == 0; lblEmpty.BringToFront(); grid.Visible = rows.Count > 0;
            }
            finally { rendering = false; }
            UpdateButton();
        }

        private void AddCol(string header, float weight) =>
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = header, FillWeight = weight, MinimumWidth = 60, SortMode = DataGridViewColumnSortMode.NotSortable, ReadOnly = true });

        private List<ReadyInvoiceRow> Target() => all.Where(r => picked.Contains(r.InvoiceId)).ToList();

        private void UpdateButton()
        {
            int n = picked.Count;
            btnMake.Enabled = n > 0;
            lblHint.Text = note ?? (n > 0 ? $"{n} ticked · {Target()[0].ClientName}. One statement is for one client." : all.Count > 0 ? "Tick the trip reports of one client." : "");
            lblHint.ForeColor = note != null ? AppTheme.WarningText : AppTheme.TextMuted;
            note = null;
        }

        private void Grid_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
        {
            if (rendering || e.RowIndex < 0 || e.ColumnIndex != 0 || grid.Rows[e.RowIndex].Tag is not ReadyInvoiceRow r) return;
            bool on = grid.Rows[e.RowIndex].Cells[0].Value is true;
            if (on)
            {
                string? mine = PickedClient();
                if (mine != null && mine != ClientKey(r))   // one client only: the tick is refused and the reason shows next to the button
                    note = $"A statement is for one client. Untick {all.First(x => picked.Contains(x.InvoiceId)).ClientName} first to pick {r.ClientName}.";
                else picked.Add(r.InvoiceId);
            }
            else picked.Remove(r.InvoiceId);
            BeginInvoke(new Action(Render)); // not inside the grid's own change event
        }

        private void Request()
        {
            var t = Target();
            if (t.Count == 0) return;
            StatementRequested?.Invoke(t[0].ClientName, t);
        }

        private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Rows[e.RowIndex].Tag is not ReadyInvoiceRow r) return;
            string? mine = PickedClient();
            if (mine != null && mine != ClientKey(r)) { e.CellStyle.ForeColor = AppTheme.TextMuted; e.CellStyle.BackColor = AppTheme.Canvas; }   // greyed: another client
            if (grid.Columns[e.ColumnIndex].HeaderText != "Waiting") return;
            string age = MJdatabase.WaitingAge(r.DaysWaiting);
            e.CellStyle.Font = new Font("Segoe UI Semibold", 9F);
            if (age == "Red") e.CellStyle.ForeColor = AppTheme.DangerText;
            else if (age == "Amber") e.CellStyle.ForeColor = AppTheme.WarningText;
            else e.CellStyle.ForeColor = AppTheme.TextMuted;
            if (age != "Normal") e.Value = (age == "Red" ? "● " : "◐ ") + e.Value;
        }
    }
}
