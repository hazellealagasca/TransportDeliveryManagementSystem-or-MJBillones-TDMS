using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views
{
    public partial class StatementOfAccountView : UserControl, IRefreshable, IUnsavedForm
    {
        private List<StatementOfAccount> allSoas = new List<StatementOfAccount>();
        private StatementOfAccount? selectedSoa = null;
        private bool isBindingForm = false;
        private bool isCalculatingTaxes = false;

        private FlowLayoutPanel pnlGridActionsFlow = null!;
        private TextBox txtGridSearch = null!;
        private ComboBox cbFilterClient = null!;
        private ChoiceChip? paidChip, cancelledChip;
        private Button btnToggleForm = null!;
        private Button btnCloseForm = null!;
        private Button btnPrintOfficial = null!;
        private Button btnExportCsv = null!;
        private Button btnViewInvoice = null!;

        private TableLayoutPanel tblMasterContent = null!;
        private DataGridView gridSoa = null!;
        private Panel pnlForm = null!;
        private Panel pnlFormBody = null!;
        private Panel pnlFormHeaderBar = null!;
        private Label lblFormHeader = null!;

        private TextBox txtSoaNumber = null!;
        private ComboBox cbClient = null!;
        private TextBox txtClientAddress = null!;
        private TextBox txtClientTin = null!;
        private DateTimePicker dtpIssueDate = null!;
        private DateTimePicker dtpPeriodFrom = null!;
        private DateTimePicker dtpPeriodTo = null!;
        private Button btnPopulateTrips = null!;
        /// <summary>Nov 6 workflow: "Normal Operations SOA" (dispatches) or "Special Trips SOA". Never both on one statement.</summary>
        private ComboBox cbSoaType = null!;
        private string CurrentSoaType => cbSoaType != null && cbSoaType.SelectedIndex == 1 ? SoaTypes.Special : SoaTypes.Normal;

        private DataGridView gridItems = null!;
        private Button btnAddRow = null!;
        private Button btnDeleteRow = null!;
        private Button btnRecalc = null!;
        private Button[] soaBarButtons = Array.Empty<Button>();

        private NumericUpDown numTotalSales = null!;
        private NumericUpDown numVat = null!;
        private NumericUpDown numNetOfVat = null!;
        private NumericUpDown numFuelSurchargeTotal = null!;
        private NumericUpDown numWithholdingTax = null!;
        private NumericUpDown numTotalAmountDue = null!;
        private TextBox txtSalesInvoiceNo = null!;
        private TextBox txtPreparedBy = null!;
        private TextBox txtReceivedBy1 = null!;
        private TextBox txtReceivedBy2 = null!;

        private Button btnSaveSoa = null!;
        private Button btnPrintDrawer = null!;
        private Button btnDeleteSoa = null!;
        private Button btnClearForm = null!;

        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Action<string>? OnNavigateToInvoice { get; set; }

        // ------------------------------------------------------------------ Full-page form
        private const int FormContentMaxWidth = 1100;
        private int Dpi(int v) => (int)Math.Round(v * DeviceDpi / 96f);
        private Panel pnlTopBar = null!;
        private Panel pnlFormActionsBar = null!;
        private Panel pnlListActionsBar = null!;
        private FlowLayoutPanel flowFormActions = null!;
        private Panel pnlHeaderSpacer = null!;
        private Panel pnlItemsGridHost = null!;
        private Label lblItemsTitle = null!;
        private Label lblItemsTotals = null!;
        private Label lblPopulateHint = null!;
        private bool isEditingExisting = false;
        public StatementOfAccountView()
        {
            InitializeComponent();
            SetupGridColumns();
            SetupContextMenu();
            LoadClients();
            LoadData();
            MJdatabase.ClientsChanged += OnClientsChanged;   // a client saved on the Clients screen is in the list at once
            VisibleChanged += (s, e) => { if (Visible && !IsDisposed) LoadClients(); };
            UIThemeHelper.ApplyTheme(this);
            StyleFullPageForm();
            FitItemsGridColumns();
            ThemeManager.ThemeChanged += (s, e) => { try { if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(FitItemsGridColumns)); } catch (Exception ex) { ErrLog.Swallowed(ex); } };
        }
        /// <summary>
        /// Every column of the trip lines is at least as wide as its header (and the trip report number), so nothing is cut
        /// off; when they don't all fit, the table scrolls sideways instead of squeezing the text.
        /// </summary>
        private void FitItemsGridColumns()
        {
            if (gridItems == null) return;
            try
            {
                var headFont = gridItems.ColumnHeadersDefaultCellStyle.Font ?? gridItems.Font;
                foreach (DataGridViewColumn c in gridItems.Columns)
                {
                    if (!c.Visible || c is DataGridViewButtonColumn) continue;
                    int need = TextRenderer.MeasureText(c.HeaderText ?? "", headFont).Width + Dpi(30);
                    if (c.Name == "colTripReport") need = Math.Max(need, TextRenderer.MeasureText("TRIP-20261105-022839-71078", gridItems.Font).Width + Dpi(16));
                    if (c.Name == "colDate") need = Math.Max(need, TextRenderer.MeasureText("11/05/2026", gridItems.Font).Width + Dpi(16));
                    if (c.Name == "colPlate") need = Math.Max(need, TextRenderer.MeasureText("CCE 9458", gridItems.Font).Width + Dpi(16));
                    if (c.Name == "colAmount") need = Math.Max(need, TextRenderer.MeasureText("999,999.00", gridItems.Font).Width + Dpi(16));
                    if (c.Name == "colDr") need = Math.Max(need, TextRenderer.MeasureText("DR-000000", gridItems.Font).Width + Dpi(16));
                    if (c.MinimumWidth < need) c.MinimumWidth = need;
                }
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && pnlForm.Visible && EscapeGuard.AllowClose(this))
            {
                SetFormVisibility(false);
                return true;
            }
            if (keyData == Keys.Escape && !pnlForm.Visible && soaPage == SoaPage.Create) { ShowSoaListPage(); return true; } // Nov 28: Esc on the creation page = Back
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Pal.C(248, 250, 252);
            this.Font = new Font("Segoe UI", 9F);

            pnlTopBar = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(0, Dpi(56)),
                BackColor = Pal.White,
                Padding = new Padding(12, 8, 12, 4)
            };

            // The buttons wrap onto a second line on narrow windows instead of hiding behind a scrollbar.
            pnlGridActionsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoScroll = false
            };

            // Dec 4: "＋ Create Statement of Account" is the FIRST button of the action row (maroon, same 12 pt font and height as the others);
            // the number of completed trip reports waiting for a statement is a small pill on its right side (see PaintSoaCreateBadge).
            btnToggleForm = new Button
            {
                Text = "＋ Create Statement of Account",
                Size = new Size(Dpi(300), Dpi(32)),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                Cursor = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(Dpi(14), 0, 0, 0),
                Margin = new Padding(0, 1, 12, 0)
            };
            UIThemeHelper.PinButtonRole(btnToggleForm, "primary");   // also registers the rounded button painting, so the pill below is drawn on top of it
            btnToggleForm.Paint += (s, e) => PaintSoaCreateBadge(e.Graphics);
            btnToggleForm.TextChanged += (s, e) => SizeSoaCreateButton();
            btnToggleForm.FontChanged += (s, e) => SizeSoaCreateButton();
            btnToggleForm.HandleCreated += (s, e) => SizeSoaCreateButton();
            // Dec 4: opens the separate "Creation of Statement of Account" page (a kept draft still resumes straight away); "Statement ▸" there opens the form.
            btnToggleForm.Click += (s, e) =>
            {
                if (!Permissions.Can("Payments", "StatementOfAccount")) { Permissions.TellDenied(this, "Payments", "StatementOfAccount"); return; }
                if (keep.Kept) OpenNewStatement(); else ShowSoaCreatePage();
            };
            pnlGridActionsFlow.Controls.Add(btnToggleForm);
            SizeSoaCreateButton();

            btnPrintOfficial = new Button
            {
                Text = "🖨️ Print official SOA",
                Size = new Size(160, 32),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 8, 0)
            };
            UIThemeHelper.PinButtonRole(btnPrintOfficial, "secondary");
            btnPrintOfficial.Click += (s, e) => PrintSelectedSoa();

            btnExportCsv = new Button
            {
                Text = "📊 Export to CSV",
                Size = new Size(130, 32),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 12, 0)
            };
            UIThemeHelper.PinButtonRole(btnExportCsv, "secondary");
            btnExportCsv.Click += (s, e) => DataExportHelper.ExportToCsv(gridSoa, "Statements_of_Account", "Issued Statements of Account");
            pnlGridActionsFlow.Controls.Add(btnExportCsv);

            btnViewInvoice = new Button
            {
                Text = "🧾 View linked invoice",
                Size = new Size(160, 32),
                BackColor = Pal.C(241, 245, 249),
                ForeColor = Pal.C(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 12, 0)
            };
            btnViewInvoice.FlatAppearance.BorderColor = Pal.C(203, 213, 225);
            btnViewInvoice.Click += (s, e) => OpenLinkedInvoice();
            // Nov 26: no "View linked invoice" button on the list (the row's right-click menu still opens its invoice)

            // Fix a saved statement (wrong amounts, forgotten trips); each line can open its dispatch.
            var btnEditSoa = new Button
            {
                Text = "✏️ Edit statement",
                Size = new Size(140, 32),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 12, 0)
            };
            UIThemeHelper.PinButtonRole(btnEditSoa, "secondary");   // Dec 4: white with a 2 px ink border, never the black block the "Edit" text used to give
            btnEditSoa.Click += (s, e) =>
            {
                var soa = gridSoa.CurrentRow?.DataBoundItem as StatementOfAccount ?? selectedSoa;
                if (soa == null) { QuietBox.Show("Select a statement in the list first.", "Edit statement", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                OpenEditStatement(soa);
            };
            pnlGridActionsFlow.Controls.Add(btnEditSoa);
            // Cancel (void) a statement: the reason is required; its service invoices go back to "Ready for a statement".
            var btnCancelSoa = new Button
            {
                Text = "⛔ Cancel statement",
                Size = new Size(160, 32),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 12, 0)
            };
            UIThemeHelper.PinButtonRole(btnCancelSoa, "danger");
            btnCancelSoa.Click += (s, e) =>
            {
                var soa = gridSoa.CurrentRow?.DataBoundItem as StatementOfAccount ?? selectedSoa;
                if (soa == null) { QuietBox.Show("Select a statement in the list first.", "Cancel statement", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                CancelStatement(soa);
            };
            pnlGridActionsFlow.Controls.Add(btnCancelSoa);
            txtGridSearch = new TextBox { Width = Dpi(240), Margin = new Padding(Dpi(8), Dpi(3), Dpi(8), 0) };
            PageKit.StyleSearch(txtGridSearch, "🔍 Search statement #, client…");
            txtGridSearch.TextChanged += (s, e) => FilterGridData();

            cbFilterClient = new ComboBox { Width = Dpi(200), DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, Dpi(3), 0, 0) };
            PageKit.StyleCombo(cbFilterClient);
            cbFilterClient.SelectedIndexChanged += (s, e) => FilterGridData();

            new ToolTip().SetToolTip(cbFilterClient, "Show only one client's statements");
            pnlGridActionsFlow.Controls.Add(txtGridSearch);
            pnlGridActionsFlow.Controls.Add(cbFilterClient);
            paidChip = new ChoiceChip("Paid", new[] { "Hidden", "Shown" }, "✓") { Margin = new Padding(Dpi(6), Dpi(4), 0, 0) };
            paidChip.SelectionChanged += (s, e) => FilterGridData();
            new ToolTip().SetToolTip(paidChip, "Paid statements are kept in Finance History → Settled records. Searching always finds them.");
            pnlGridActionsFlow.Controls.Add(paidChip);
            cancelledChip = new ChoiceChip("Cancelled", new[] { "Hidden", "Shown" }, "✓") { Margin = new Padding(Dpi(6), Dpi(4), 0, 0) };
            cancelledChip.SelectionChanged += (s, e) => FilterGridData();
            new ToolTip().SetToolTip(cancelledChip, "Cancelled statements stay in the audit log. Searching always finds them.");
            pnlGridActionsFlow.Controls.Add(cancelledChip);   // Dec 4: nothing sits under the filters any more (the create button moved to the front of the row)

            pnlTopBar.Controls.Add(pnlGridActionsFlow);
            // H3: the toolbar wraps onto a second row (search, client filter, Paid / Cancelled chips). An AutoSize panel measured it one row too
            // short and cut the second row off, so the bar now takes exactly the height of its wrapped rows.
            pnlTopBar.AutoSize = false;
            void FitTopBar() { int hh = pnlGridActionsFlow.Height + pnlTopBar.Padding.Vertical; if (pnlTopBar.Height != hh) pnlTopBar.Height = hh; }
            pnlGridActionsFlow.SizeChanged += (s, e) => FitTopBar();
            pnlTopBar.Resize += (s, e) => FitTopBar();
            this.Controls.Add(pnlTopBar);
            // Nov 26: "For collection (N)" title above the list's buttons, like the page title at the top
            lblForCollectionTitle = new Label { Dock = DockStyle.Top, Height = Dpi(40), Font = UITheme.CardHeaderFont, ForeColor = AppTheme.TextPrimary, BackColor = Color.Transparent, TextAlign = ContentAlignment.BottomLeft, Padding = new Padding(Dpi(16), 0, Dpi(16), Dpi(2)), Text = "Statement of Account", UseMnemonic = false };
            this.Controls.Add(lblForCollectionTitle);
            // Bottom action bar of the list: Print official SOA and + New statement side by side.
            pnlListActionsBar = new Panel { Dock = DockStyle.Bottom, Height = Dpi(52), BackColor = Pal.White, Padding = new Padding(Dpi(12), Dpi(8), Dpi(12), Dpi(8)) };
            pnlListActionsBar.Paint += (s, e) => { using var pen = new Pen(Pal.C(226, 232, 240)); e.Graphics.DrawLine(pen, 0, 0, pnlListActionsBar.Width, 0); };
            var flowListActions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = Color.Transparent };
            flowListActions.Controls.Add(btnPrintOfficial);
            pnlListActionsBar.Controls.Add(flowListActions);
            this.Controls.Add(pnlListActionsBar);

            // Page title like the other list pages (Trucks, Crew, Order History).
            var soaHeader = PageKit.Header("Creation of Statement of Account", "A statement of account bills the completed trips of one client. Tick the trip reports that are ready, then make the statement.");
            var soaHeaderHost = soaPageHeaderHost = new Panel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(Dpi(16), Dpi(8), Dpi(16), Dpi(4)), BackColor = Color.Transparent };
            soaHeader.MakeCompact();
            soaHeaderHost.Controls.Add(soaHeader);
            this.Controls.Add(soaHeaderHost);
            BuildSoaReadyBanner();
            BuildSoaBackBar();
            tblMasterContent = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(12),
                BackColor = Pal.C(248, 250, 252)
            };
            tblMasterContent.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0F));
            tblMasterContent.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tblMasterContent.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            InitializeFormDrawer();
            tblMasterContent.Controls.Add(pnlForm, 0, 0);

            gridSoa = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Pal.White,
                BorderStyle = BorderStyle.FixedSingle,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoGenerateColumns = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeight = 34,
                RowTemplate = { Height = 28 },
                EnableHeadersVisualStyles = false,
                Font = new Font("Segoe UI", 9F)
            };
            gridSoa.ColumnHeadersDefaultCellStyle.BackColor = Pal.C(241, 245, 249);
            gridSoa.ColumnHeadersDefaultCellStyle.ForeColor = Pal.C(30, 41, 59);
            gridSoa.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);

            DataExportHelper.BindExportEnabled(gridSoa, btnExportCsv);
            gridSoa.SelectionChanged += (s, e) => GridSoa_SelectionChanged();
            gridSoa.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && gridSoa.Rows[e.RowIndex].DataBoundItem is StatementOfAccount soa) OpenEditStatement(soa); };
            tblMasterContent.Controls.Add(gridSoa, 1, 0);

            this.Controls.Add(tblMasterContent);
            // Fill must dock after the top bar, or the bar covers the list's column headers.
            tblMasterContent.BringToFront();
        }

        private void InitializeFormDrawer()
        {
            pnlForm = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = AppTheme.Canvas,
                Visible = false,
                Margin = new Padding(0)
            };

            pnlFormHeaderBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = Dpi(58),
                BackColor = AppTheme.Canvas,
                Padding = new Padding(0, Dpi(6), 0, Dpi(12))
            };

            lblFormHeader = new Label
            {
                Text = "New Statement of Account",
                Dock = DockStyle.Fill,
                AutoSize = false,
                AutoEllipsis = true,
                Font = new Font("Segoe UI Semibold", 15F),
                ForeColor = AppTheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleLeft
            };

            btnCloseForm = new Button
            {
                Text = "←  Back to statements",
                Dock = DockStyle.Left,
                Width = Dpi(190),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold"),
                Cursor = Cursors.Hand
            };
            btnCloseForm.Click += (s, e) => { if (FormGuard.ConfirmDiscard(this)) SetFormVisibility(false); };

            pnlHeaderSpacer = new Panel { Dock = DockStyle.Left, Width = Dpi(16), BackColor = AppTheme.Canvas };
            pnlFormHeaderBar.Controls.Add(lblFormHeader);
            pnlFormHeaderBar.Controls.Add(pnlHeaderSpacer);
            pnlFormHeaderBar.Controls.Add(btnCloseForm);
            pnlFormBody = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = AppTheme.Canvas
            };
            pnlFormActionsBar = new Panel { Dock = DockStyle.Bottom, Height = Dpi(66), BackColor = AppTheme.Surface };
            pnlFormActionsBar.Paint += (s, e) => { using var pen = new Pen(AppTheme.Border); e.Graphics.DrawLine(pen, 0, 0, pnlFormActionsBar.Width, 0); };
            flowFormActions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = true, BackColor = AppTheme.Surface };
            pnlFormActionsBar.Controls.Add(flowFormActions);
            pnlForm.Controls.Add(pnlFormBody);

            pnlForm.Controls.Add(pnlFormActionsBar);
            pnlForm.Controls.Add(pnlFormHeaderBar);
            pnlForm.Resize += (s, e) => CenterFormContent();
            UiZoom.OnApplied(this, "center", CenterFormContent);
            BuildFormControls();
            InitSoaGuide();
            ApplySoaWizard(); // the statement is a 3-step form (Client & service invoices → Trips & totals → Sign-off & save)
        }
        private void CenterFormContent()
        {
            if (pnlForm == null || pnlForm.Width <= 0) return;
            if (soaWorkbench)
            {
                pnlFormHeaderBar.Padding = new Padding(Dpi(24), Dpi(8), Dpi(24), Dpi(8));
                pnlFormBody.Padding = new Padding(0);
                pnlFormActionsBar.Padding = new Padding(Dpi(24), Dpi(12), Dpi(24), Dpi(12));
                return;
            }
            int side = Math.Max(Dpi(24), (pnlForm.ClientSize.Width - (int)Math.Round(Dpi(FormContentMaxWidth) * UiZoom.Factor)) / 2);
            pnlFormHeaderBar.Padding = new Padding(side, Dpi(4), side, Dpi(6));
            if (soaStrip != null) soaStrip.Padding = new Padding(side, 0, side, 0);
            pnlFormBody.Padding = new Padding(side, 0, side + SystemInformation.VerticalScrollBarWidth / 2, Dpi(16));
            pnlFormActionsBar.Padding = new Padding(side, Dpi(12), side, Dpi(12));
        }
        private Panel CreateSectionSpacer() => new Panel { Dock = DockStyle.Top, Height = Dpi(16), BackColor = AppTheme.Canvas };
        private Panel CreateSectionCard(int step, string title, string subtitle, params Control?[] contentTopToBottom)
        {
            var card = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = AppTheme.Surface,
                Padding = new Padding(Dpi(24), Dpi(18), Dpi(24), Dpi(22)),
                Margin = new Padding(0)
            };
            card.Paint += (s, e) =>
            {
                using var pen = new Pen(AppTheme.Border);
                e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
            };
            card.Resize += (s, e) => card.Invalidate();
            for (int i = contentTopToBottom.Length - 1; i >= 0; i--)
            {
                var c = contentTopToBottom[i];
                if (c == null) continue;
                c.Dock = DockStyle.Top;
                card.Controls.Add(c);
            }
            var header = new Panel { Dock = DockStyle.Top, Height = Dpi(56), BackColor = AppTheme.Surface };
            header.Paint += (s, e) =>
            {
                var g = e.Graphics;
                Gfx.HighQuality(g);
                int d = Dpi(30);
                var circle = new Rectangle(0, Dpi(2), d, d);
                using (var b = new SolidBrush(AppTheme.AccentSoft)) g.FillEllipse(b, circle);
                using (var nf = new Font("Segoe UI Semibold", 10F))
                    TextRenderer.DrawText(g, step.ToString(), nf, circle, AppTheme.AccentText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                using (var tf = new Font("Segoe UI Semibold", 12F))
                    TextRenderer.DrawText(g, title, tf, new Point(d + Dpi(12), 0), AppTheme.TextPrimary, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                bool titleOnly = header.Tag as string == "titleOnly"; // the trips card on step 1: badge and title only
                if (!titleOnly) using (var sf = new Font("Segoe UI", 9F))
                    TextRenderer.DrawText(g, subtitle, sf, new Rectangle(d + Dpi(12), Dpi(24), header.Width - d - Dpi(12), Dpi(22)), AppTheme.TextMuted, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                if (titleOnly) return;
                using var pen = new Pen(AppTheme.Border);
                g.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };
            header.Resize += (s, e) => header.Invalidate();
            card.Controls.Add(new Panel { Dock = DockStyle.Top, Height = Dpi(10), BackColor = AppTheme.Surface });
            card.Controls.Add(header);
            return card;
        }
        /// <summary>A grid of labelled fields: each cell is (label, input) or null for an empty cell.</summary>
        private TableLayoutPanel CreateFieldGrid(int columns, params (string Label, Control Input)?[] cells)
        {
            int rows = (cells.Length + columns - 1) / columns;
            var tbl = new TableLayoutPanel { Height = rows * Dpi(66), ColumnCount = columns, RowCount = rows, BackColor = AppTheme.Surface, Margin = new Padding(0) };
            for (int c = 0; c < columns; c++) tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / columns));
            for (int r = 0; r < rows; r++) tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi(66)));
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i] is not (string label, Control input)) continue;
                var pnl = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, (i % columns) < columns - 1 ? Dpi(16) : 0, 0), BackColor = AppTheme.Surface };
                var lbl = new Label { Text = label, Dock = DockStyle.Top, Height = Dpi(24), Font = new Font("Segoe UI Semibold", 9F), ForeColor = AppTheme.TextSecondary, TextAlign = ContentAlignment.BottomLeft, AutoEllipsis = true };
                input.Dock = DockStyle.Top;
                pnl.Controls.Add(input);
                pnl.Controls.Add(new Panel { Dock = DockStyle.Top, Height = Dpi(4), BackColor = AppTheme.Surface });
                pnl.Controls.Add(lbl);
                tbl.Controls.Add(pnl, i % columns, i / columns);
            }
            return tbl;
        }
        private Button MakeFormButton(string text, string role, int width = 0)
        {
            var b = new Button
            {
                Text = text,
                Height = Dpi(36),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold"),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, Dpi(8), 0),
                UseMnemonic = false
            };
            if (width > 0) b.Width = width;
            else { b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink; b.Padding = new Padding(Dpi(10), 0, Dpi(10), 0); b.MinimumSize = new Size(0, Dpi(36)); }
            b.FlatAppearance.BorderSize = 0;
            UIThemeHelper.SetButtonRole(b, role);
            return b;
        }

        private void BuildFormControls()
        {
            pnlFormBody.SuspendLayout();

            // ---------------- Inputs
            cbClient = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 10F) };   // Nov 10: pick an existing client; it is locked once trips are on the statement
            cbClient.SelectedIndexChanged += (s, e) => { if (!isBindingForm) { AutoFillClientDetails(); AutoFillClientTrips(); } SchedulePickerRefresh(); };
            cbClient.TextChanged += (s, e) => SchedulePickerRefresh();
            txtClientAddress = new TextBox { Font = new Font("Segoe UI", 10F), Text = "", ReadOnly = true, TabStop = false, BackColor = AppTheme.Canvas, PlaceholderText = "From the client's profile" };   // Nov 13: the address is the client's, never typed here
            txtClientTin = new TextBox { Font = new Font("Segoe UI", 10F), Text = "", ReadOnly = true, TabStop = false, BackColor = AppTheme.Canvas, PlaceholderText = "From the client's profile" };   // Nov 10: the TIN is the client's, never typed here
            cbSoaType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI Semibold", 10F) };
            cbSoaType.Items.AddRange(Features.On(Features.SpecialTrips) ? new object[] { "Normal Operations SOA", "Special Trips SOA" } : new object[] { "Normal Operations SOA" });
            cbSoaType.SelectedIndex = 0;
            cbSoaType.SelectedIndexChanged += (s, e) => { if (!isBindingForm) SchedulePickerRefresh(); };
            var clientHint = new ToolTip();
            clientHint.SetToolTip(txtClientAddress, ClientProfileHint);
            clientHint.SetToolTip(txtClientTin, ClientProfileHint);
            dtpIssueDate = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = Fmt.DateFormat, Font = new Font("Segoe UI", 10F) };
            var pnlDates = new TableLayoutPanel { Height = Dpi(30), ColumnCount = 3, RowCount = 1, BackColor = AppTheme.Surface, Margin = new Padding(0) };
            pnlDates.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            pnlDates.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Dpi(34)));
            pnlDates.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            dtpPeriodFrom = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = Fmt.DateFormat, Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10F), Margin = new Padding(0) };
            var lblToWord = new Label { Text = "to", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9.5F), ForeColor = AppTheme.TextMuted };
            dtpPeriodTo = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = Fmt.DateFormat, Value = DateTime.Today, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10F), Margin = new Padding(0) };
            dtpPeriodFrom.ValueChanged += (s, e) => SchedulePickerRefresh();
            dtpPeriodTo.ValueChanged += (s, e) => SchedulePickerRefresh();
            pnlDates.Controls.Add(dtpPeriodFrom, 0, 0);
            pnlDates.Controls.Add(lblToWord, 1, 0);
            pnlDates.Controls.Add(dtpPeriodTo, 2, 0);
            var flowPeriodPresets = new FlowLayoutPanel { Height = Dpi(36), WrapContents = false, BackColor = AppTheme.Surface, Margin = new Padding(0) };
            void SetPeriod(DateTime from, DateTime to) { dtpPeriodFrom.SetSafe(from); dtpPeriodTo.SetSafe(to); }
            var btnFirstHalf = MakeFormButton("1st – 15th", "secondary");
            btnFirstHalf.Click += (s, e) => { var r = dtpPeriodFrom.Value; SetPeriod(new DateTime(r.Year, r.Month, 1), new DateTime(r.Year, r.Month, 15)); };
            var btnSecondHalf = MakeFormButton("16th – end", "secondary");
            btnSecondHalf.Click += (s, e) => { var r = dtpPeriodFrom.Value; SetPeriod(new DateTime(r.Year, r.Month, 16), new DateTime(r.Year, r.Month, DateTime.DaysInMonth(r.Year, r.Month))); };
            var btnThisMonth = MakeFormButton("This month", "secondary");
            btnThisMonth.Click += (s, e) => { var t = DateTime.Today; SetPeriod(new DateTime(t.Year, t.Month, 1), new DateTime(t.Year, t.Month, DateTime.DaysInMonth(t.Year, t.Month))); };
            var btnLastMonth = MakeFormButton("Last month", "secondary");
            btnLastMonth.Click += (s, e) => { var t = DateTime.Today.AddMonths(-1); SetPeriod(new DateTime(t.Year, t.Month, 1), new DateTime(t.Year, t.Month, DateTime.DaysInMonth(t.Year, t.Month))); };
            foreach (var b in new[] { btnFirstHalf, btnSecondHalf, btnThisMonth, btnLastMonth }) flowPeriodPresets.Controls.Add(b);
            btnPopulateTrips = MakeFormButton("⚡  Add all ready trips", "primary");
            btnPopulateTrips.AutoSize = false;
            btnPopulateTrips.Height = Dpi(36);
            btnPopulateTrips.Click += (s, e) => PopulateTripsFromCompletedDeliveries();
            txtSoaNumber = new TextBox { Text = MJdatabase.GenerateNextSoaNumber(), Visible = false };
            lblPopulateHint = new Label
            {
                Height = Dpi(26),
                Text = (Features.On(Features.SpecialTrips) ? "The client's unpaid service invoices of this SOA type are listed in step 2. " : "The client's unpaid service invoices are listed in step 2. ") + "Tick the ones to put on this statement (for example the whole week or month).",
                Font = new Font("Segoe UI", 8.75F),
                ForeColor = AppTheme.TextMuted,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            // Nov 6 workflow: the statement is filled from the client's service invoices, so the period is taken from them
            // (it can still be changed for the print). The old "import trips by period" buttons are no longer shown.
            _ = flowPeriodPresets;
            // Nov 13: the SOA type box only shows when special trips are on; otherwise every statement is a Normal one (the control stays for the code).
            bool showSoaType = Features.On(Features.SpecialTrips);
            cbSoaType.Visible = showSoaType;
            var gridClient = showSoaType
                ? CreateFieldGrid(2,
                    ("Billed to (client company)", cbClient), ("SOA type", cbSoaType),
                    ("Client address", txtClientAddress), ("Client TIN", txtClientTin),
                    ("Statement date", dtpIssueDate), ("Period covered (from the invoices)", pnlDates))
                : CreateFieldGrid(2,
                    ("Billed to (client company)", cbClient), ("Statement date", dtpIssueDate),
                    ("Client address", txtClientAddress), ("Client TIN", txtClientTin),
                    ("Period covered (from the invoices)", pnlDates));   // Dec 1: no Delivery type box here any more (it is chosen on the dispatch order)
            if (!showSoaType && gridClient.Controls.Count > 0)
            {
                // the last field (period) takes the whole row, so there is no empty cell
                var periodCell = gridClient.Controls.Cast<Control>().OrderBy(c => gridClient.GetRow(c)).ThenBy(c => gridClient.GetColumn(c)).Last();
                gridClient.SetColumnSpan(periodCell, 2);
                periodCell.Margin = new Padding(0);
            }
            // ---------------- Trips & stores grid
            var bar = new TableLayoutPanel { Height = Dpi(46), ColumnCount = 8, RowCount = 1, BackColor = AppTheme.Surface, Margin = new Padding(0) };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < 7; i++) bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            lblItemsTitle = new Label { Dock = DockStyle.Fill, Text = "🧾 Trips & stores on this statement", Font = new Font("Segoe UI Semibold", 10.5F), ForeColor = AppTheme.TextPrimary, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            btnAddRow = MakeFormButton("➕ Add row", "secondary");
            btnAddRow.Click += (s, e) => AddBlankGridRow();
            btnDeleteRow = MakeFormButton("Remove selected", "secondary");
            btnDeleteRow.Click += (s, e) => RemoveSelectedRows();
            var btnBulkEdit = MakeFormButton("✎ Edit selected rows", "secondary");
            btnBulkEdit.Click += (s, e) => BulkEditSelectedRows();
            var btnEditSoaTable = MakeFormButton("✎ Edit table", "secondary");
            btnEditSoaTable.Click += (s, e) => OpenSoaTableEditor(lblItemsTitle);
            Features.Bind(btnEditSoaTable, () => btnEditSoaTable.Visible = false, Features.StoreTableEditHeader);   // Dec 3: the row buttons never show (new, edit or view only)
            btnRecalc = MakeFormButton("↻ Recalculate", "secondary");
            btnRecalc.Margin = new Padding(0);
            btnRecalc.Click += (s, e) => RecalculateTaxes(manualOverride: false);
            bar.Controls.Add(lblItemsTitle, 0, 0);
            bar.Controls.Add(btnAddRow, 1, 0);
            bar.Controls.Add(btnBulkEdit, 2, 0);
            bar.Controls.Add(btnDeleteRow, 3, 0);
            bar.Controls.Add(btnEditSoaTable, 4, 0);
            bar.Controls.Add(btnRecalc, 6, 0);
            // Go back to the dispatch behind the selected line (to check a forgotten store or a wrong amount).
            var btnOpenDispatch = MakeFormButton("🔗 Open dispatch", "secondary");
            btnOpenDispatch.Click += (s, e) =>
            {
                var row = gridItems.CurrentRow;
                int did = row != null && gridItems.Columns.Contains("colDeliveryId") && int.TryParse(row.Cells["colDeliveryId"].Value?.ToString(), out int d) ? d : 0;
                if (did <= 0) { QuietBox.Show("Select a line that came from a dispatch (imported trips), then click Open dispatch.", "Open dispatch", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                RowMenu.OpenDispatch(this, did, null);
            };
            bar.Controls.Add(btnOpenDispatch, 5, 0);
            soaBarButtons = new[] { btnAddRow, btnBulkEdit, btnDeleteRow, btnEditSoaTable, btnOpenDispatch, btnRecalc };   // Dec 3: Add row, Edit selected rows, Remove selected, Edit table, Open dispatch and Recalculate are hidden on every statement (the code behind them stays; the totals recalculate on their own)
            foreach (var hidden in soaBarButtons) { hidden.Visible = false; hidden.TabStop = false; }
            var lblItemsHint = new Label
            {
                Height = Dpi(24),
                Text = "Type only the Amount and the Fuel surcharge for each trip. No. of drops is the trip's store count and fills in by itself. Everything else comes from the trip report. The totals follow as you type.",
                Font = new Font("Segoe UI", 8.75F),
                ForeColor = AppTheme.TextMuted,
                TextAlign = ContentAlignment.TopLeft,
                AutoEllipsis = true
            };

            pnlItemsGridHost = new Panel { Height = Dpi(300), BackColor = AppTheme.Surface };
            gridItems = new MultiValueGrid
            {
                Dock = DockStyle.Fill,
                BackgroundColor = AppTheme.Surface,
                BorderStyle = BorderStyle.FixedSingle,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                MultiSelect = true,
                EditMode = DataGridViewEditMode.EditOnEnter,
                ScrollBars = ScrollBars.Both,
                AutoGenerateColumns = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = Dpi(36),
                RowTemplate = { Height = Dpi(30), MinimumHeight = Dpi(30) },
                Font = new Font("Segoe UI", 9.5F),
                EnableHeadersVisualStyles = false
            };
            gridItems.ColumnHeadersDefaultCellStyle.BackColor = Pal.C(219, 234, 254);
            gridItems.ColumnHeadersDefaultCellStyle.ForeColor = Pal.C(30, 58, 138);
            gridItems.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 8.75F);
            var roStyle = new DataGridViewCellStyle { BackColor = Pal.C(248, 250, 252) };
            var editStyle = new DataGridViewCellStyle { BackColor = Pal.C(254, 252, 232) };
            var moneyStyle = new DataGridViewCellStyle { BackColor = Pal.C(254, 252, 232), Alignment = DataGridViewContentAlignment.MiddleRight, Format = "N2" };
            DataGridViewTextBoxColumn Col(string name, string header, int weight, DataGridViewCellStyle style, int min = 44) =>
                new DataGridViewTextBoxColumn { Name = name, HeaderText = header, FillWeight = weight, MinimumWidth = Dpi(min), DefaultCellStyle = new DataGridViewCellStyle(style) };
            gridItems.Columns.Add(Col("colTripNo", "Trip", 38, roStyle, 38));
            gridItems.Columns.Add(Col("colDate", "Date store received", 90, editStyle, 80));
            gridItems.Columns.Add(Col("colZone", "Zone", 52, editStyle));
            gridItems.Columns.Add(Col("colDr", "DR numbers", 130, editStyle, 96));
            gridItems.Columns.Add(Col("colDest", "Destination / store", 190, editStyle, 120));
            gridItems.Columns.Add(Col("colType", "Type", 50, editStyle));
            gridItems.Columns.Add(Col("colPlate", "Plate no.", 80, editStyle, 70));
            gridItems.Columns.Add(Col("colTons", "Tons", 48, editStyle));
            gridItems.Columns.Add(Col("colDrops", "Drops", 50, editStyle));
            gridItems.Columns.Add(Col("colAmount", "Amount", 92, moneyStyle, 80));
            gridItems.Columns.Add(Col("colFuel", "Fuel surch.", 86, moneyStyle, 72));
            gridItems.Columns.Add(Col("colDriver", "Driver / helper", 140, editStyle, 100));
            gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "colDeliveryId", HeaderText = "Delivery Id", Visible = false });
            // Added last so every column above keeps its position (the totals read columns by position);
            // shown next to the DR cell and the destination.
            gridItems.Columns.Add(Col("colStoreCode", "Store code", 70, editStyle, 70));
            gridItems.Columns.Add(DrCellSupport.MakeButtonColumn("colDrBtn", Dpi(34)));
            // Trip report # (where the line came from; read-only) and the store's Total crates (G + E from the trip report:
            // only the total is billed, the crate types stay on the trip report). Also added last, shown in place.
            var trStyle = new DataGridViewCellStyle(roStyle) { Font = new Font("Segoe UI Semibold", 8.75F) };
            var crStyle = new DataGridViewCellStyle(editStyle) { Alignment = DataGridViewContentAlignment.MiddleRight };
            var colTr = Col("colTripReport", "Trip report #", 120, trStyle, 110);
            colTr.ReadOnly = true;
            gridItems.Columns.Add(colTr);
            gridItems.Columns.Add(Col("colCrates", "Total crates", 64, crStyle, 70));
            // The special trip a line bills (hidden; links the line back to the trip).
            gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "colSpecialTrip", HeaderText = "Special trip Id", Visible = false });
            gridItems.Columns["colStoreCode"]!.DisplayIndex = gridItems.Columns["colDest"]!.DisplayIndex;
            gridItems.Columns["colDrBtn"]!.DisplayIndex = gridItems.Columns["colDr"]!.DisplayIndex + 1;
            gridItems.Columns["colTripReport"]!.DisplayIndex = gridItems.Columns["colTripNo"]!.DisplayIndex + 1;
            gridItems.Columns["colCrates"]!.DisplayIndex = gridItems.Columns["colDrops"]!.DisplayIndex + 1;
            InputGuards.DigitsOnlyColumns(gridItems, "colCrates");
            // Nov 6 workflow: the statement shows only the billed line items (DR no., store, plate, tons, drops, freight tariff,
            // fuel surcharge) and the crew names. The other columns stay in the table (hidden) so the saved lines keep their data.
            // Nov 7: the table follows the statement sheet: Trip, Date store received, Zone, DR no., Destination, Type of delivery, Plate, Tons, Drops, Amount, Fuel surcharge, Driver / Aide.
            // Nov 18: Zone hidden on screen (column and data kept; still a merged trip column)
            foreach (var hide in new[] { "colTripReport", "colCrates", "colStoreCode", "colDrBtn", "colZone" }) gridItems.Columns[hide]!.Visible = false;
            gridItems.Columns["colTripNo"]!.HeaderText = "Trip";
            gridItems.Columns["colDr"]!.HeaderText = "DR no.";
            gridItems.Columns["colDest"]!.HeaderText = "Destination";
            gridItems.Columns["colType"]!.HeaderText = "Type of delivery";
            gridItems.Columns["colDrops"]!.HeaderText = "No. of drops";
            gridItems.Columns["colDrops"]!.ReadOnly = true;   // Nov 14: the trip's store count, filled in automatically
            gridItems.Columns["colAmount"]!.HeaderText = "Amount";
            gridItems.Columns["colFuel"]!.HeaderText = "Fuel surcharge";
            gridItems.Columns["colDriver"]!.HeaderText = "Driver / Aide";
            // Only Amount and Fuel surcharge look editable; the other columns are grey (they are read-only on trip lines).
            foreach (var nm in new[] { "colDate", "colZone", "colDr", "colDest", "colType", "colPlate", "colTons", "colDrops", "colDriver" }) gridItems.Columns[nm]!.DefaultCellStyle.BackColor = Pal.C(248, 250, 252);
            // Dec 3: Amount and Fuel surcharge take numbers only (letters / symbols are blocked with a bubble, a paste keeps its number). Registered before the live-totals hook below.
            InputGuards.MoneyColumns(gridItems, "colAmount", "colFuel");
            // Live totals: every keystroke in Amount / Fuel surcharge is committed so the statement's computation updates while typing.
            gridItems.EditingControlShowing += (s, e) =>
            {
                if (e.Control is TextBox tb && gridItems.CurrentCell?.OwningColumn?.Name is "colAmount" or "colFuel")
                {
                    tb.TextChanged -= LiveCommitAmount; tb.TextChanged += LiveCommitAmount;
                }
            };
            // A line that bills a trip is read-only: the trip report and the service invoice give every figure (fix them there).
            gridItems.CellBeginEdit += (s, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= gridItems.Rows.Count) return;
                var row = gridItems.Rows[e.RowIndex];
                if (row.IsNewRow) return;
                // Nov 14: No. of drops is read-only. Amount and Fuel surcharge are typed once per trip, on the trip's first row.
                if (gridItems.Columns[e.ColumnIndex].Name == "colDrops") { e.Cancel = true; return; }
                if (TripFigureCols.Contains(gridItems.Columns[e.ColumnIndex].Name) && !IsFirstRowOfTrip(e.RowIndex)) { e.Cancel = true; return; }
                bool linked = int.TryParse(row.Cells["colDeliveryId"].Value?.ToString(), out int did) && did > 0
                              || int.TryParse(row.Cells["colSpecialTrip"].Value?.ToString(), out int sid) && sid > 0;
                if (!linked) return;
                // Nov 9 (statement first): on a trip that has no service invoice yet, ONLY Amount and Fuel surcharge can be typed (everything else comes from the trip report).
                string colName = gridItems.Columns[e.ColumnIndex].Name;
                if (colName == "colDrops") { e.Cancel = true; return; }   // Nov 14: read-only, the trip's store count
                if (colName is "colAmount" or "colFuel")
                {
                    try
                    {
                        int d0 = RowDeliveryId(row), s0 = RowSpecialTripId(row);
                        if (!IsLegacySoa() && (MJdatabase.GetLiveInvoiceForTrip(d0 > 0 ? d0 : 0, d0 > 0 ? 0 : s0) == null || MJdatabase.IsPreStatementInvoice(d0 > 0 ? d0 : 0, d0 > 0 ? 0 : s0))) return; // editable
                    }
                    catch (Exception ex) { ErrLog.Swallowed(ex); }
                }
                e.Cancel = true;
            };
            DrCellSupport.Attach((MultiValueGrid)gridItems, "colDr", "colDrBtn",
                row => (row.Cells["colDest"].Value?.ToString() ?? "").Trim(),
                row => { RejectDuplicateSoaDrs(row); SizeItemsGrid(); });
            gridItems.CellEndEdit += (s, e) => { if (e.RowIndex >= 0) gridItems.Rows[e.RowIndex].ErrorText = ""; };
            gridItems.CellValueChanged += (s, e) =>
            {
                if (isBindingForm) return;
                RecalculateTaxes(manualOverride: false);
            };
            gridItems.RowsAdded += (s, e) => UpdateItemsSummary();
            gridItems.RowsRemoved += (s, e) => UpdateItemsSummary();
            SetupTripMerge();   // Nov 10: a trip's cells are one tall cell, like the printed statement
            pnlItemsGridHost.Controls.Add(gridItems);
            // Nov 10: the statement sheet's totals block sits right under the trips table, like the print.
            sheetTotals = new SoaSheetTotalsPanel(gridItems, () => new[] { numTotalSales.Value, numVat.Value, numNetOfVat.Value, numWithholdingTax.Value, numTotalAmountDue.Value, numFuelSurchargeTotal.Value }, SoaShowsOldRule);
            sheetTotals.AfterResize = SizeItemsGrid;
            pnlItemsGridHost.Controls.Add(sheetTotals);
            gridItems.BringToFront();
            lblItemsTotals = new Label
            {
                Height = Dpi(40),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI Semibold", 10F),
                ForeColor = AppTheme.TextSecondary,
                Text = "No invoices picked yet. Tick the ready service invoices in step 2."
            };
            // ---------------- Taxes
            NumericUpDown MakeNum()
            {
                var n = new NumericUpDown
                {
                    Maximum = 100000000,
                    Minimum = 0,
                    DecimalPlaces = 2,
                    ThousandsSeparator = true,
                    Font = new Font("Segoe UI Semibold", 10.5F),
                    TextAlign = HorizontalAlignment.Right,
                    InterceptArrowKeys = false,
                    ReadOnly = true,          // calculated from the service invoices: to change an amount, correct the invoice in Billing
                    TabStop = false,
                    BackColor = AppTheme.Canvas
                };
                n.HideArrows(); // no up/down buttons on a calculated figure (their strip stays painted)
                n.ValueChanged += (s, e) => { if (!isCalculatingTaxes) RecalculateTaxes(manualOverride: true); };
                return n;
            }

            numTotalSales = MakeNum();
            numVat = MakeNum();
            numNetOfVat = MakeNum();
            numFuelSurchargeTotal = MakeNum();
            numWithholdingTax = MakeNum();
            numTotalAmountDue = MakeNum();
            foreach (var tn in new[] { numTotalSales, numVat, numNetOfVat, numFuelSurchargeTotal, numWithholdingTax, numTotalAmountDue }) tn.ValueChanged += (s2, e2) => sheetTotals?.Relayout();
            numTotalAmountDue.Font = new Font("Segoe UI Semibold", 18F);
            numTotalAmountDue.BorderStyle = BorderStyle.None;
            numTotalAmountDue.BackColor = AppTheme.AccentSoft;
            numTotalAmountDue.ForeColor = AppTheme.AccentText;
            var taxFields = CreateFieldGrid(2,
                ("Total Sales + Fuel surcharge (VAT Inclusive)", numTotalSales), ("Less: VAT (12%)", numVat),
                ("Amount: Net of VAT", numNetOfVat), ("Less: Withholding Tax (2% of net of VAT)", numWithholdingTax));
            taxFields.Dock = DockStyle.Fill;
            var totalBox = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.AccentSoft, Padding = new Padding(Dpi(18), Dpi(14), Dpi(18), Dpi(12)), Margin = new Padding(Dpi(20), 0, 0, Dpi(8)) };
            var lblDueCaption = new Label { Dock = DockStyle.Top, Height = Dpi(24), Text = "TOTAL AMOUNT DUE", Font = new Font("Segoe UI Semibold", 9.5F), ForeColor = AppTheme.AccentText };
            var lblDueNote = new Label { Dock = DockStyle.Bottom, Height = Dpi(64), Text = "= Total Sales (freight + fuel surcharge) − withholding tax.\nVAT and the withholding tax are worked out on the sales, fuel included. These come from the service invoices on this statement: to change an amount, correct the invoice in Billing.", Font = new Font("Segoe UI", 8.75F), ForeColor = AppTheme.AccentText };
            numTotalAmountDue.Dock = DockStyle.Top;
            totalBox.Controls.Add(numTotalAmountDue);
            totalBox.Controls.Add(lblDueCaption);
            totalBox.Controls.Add(lblDueNote);
            var taxLayout = new TableLayoutPanel { Height = 3 * Dpi(66), ColumnCount = 2, RowCount = 1, BackColor = AppTheme.Surface, Margin = new Padding(0) };
            taxLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
            taxLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
            taxLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            taxLayout.Controls.Add(taxFields, 0, 0);
            taxLayout.Controls.Add(totalBox, 1, 0);
            // ---------------- Sign-off
            txtSalesInvoiceNo = new TextBox { Font = new Font("Segoe UI Semibold", 10F), Text = "", ReadOnly = true, PlaceholderText = "Filled from the trips' service invoices" }; // Nov 6: not typed here any more
            txtPreparedBy = new TextBox { Font = new Font("Segoe UI", 10F), Text = "", MaxLength = DailyRules.SignOffNameMax }; // Nov 12
            txtReceivedBy1 = new TextBox { Font = new Font("Segoe UI", 10F), Text = "", MaxLength = DailyRules.SignOffNameMax };
            txtReceivedBy2 = new TextBox { Font = new Font("Segoe UI", 10F), Text = "", MaxLength = DailyRules.SignOffNameMax };
            var gridSign = CreateFieldGrid(2,
                ("Service invoices on this statement (from Billing)", txtSalesInvoiceNo), ("Prepared by (billing officer)", txtPreparedBy),
                ("Received by 1 (client accountant)", txtReceivedBy1), ("Received by 2 (client accountant)", txtReceivedBy2));
            var lblSiHint = new Label
            {
                Height = Dpi(24),
                Text = "Service invoices are made in Billing and listed here automatically.",
                Font = new Font("Segoe UI", 8.75F),
                ForeColor = AppTheme.TextMuted,
                TextAlign = ContentAlignment.TopLeft
            };

            // ---------------- Cards
            var card1 = CreateSectionCard(1, "Client", Features.On(Features.SpecialTrips) ? "Who the statement is for, and whether it bills normal dispatches or special trips (never both)." : "Who the statement is for. The address and TIN come from the client's profile.", gridClient, lblPopulateHint);
            var cardPicker = CreateSectionCard(2, "Trips of this client", "Every completed trip report of this client that isn't billed yet is put on this statement. Type a trip report or dispatch number to add one that is missing.", BuildDispatchPicker());
            var card2 = CreateSectionCard(3, "Trips & stores", "Every trip and store billed on this statement.", bar, lblItemsHint, pnlItemsGridHost, lblItemsTotals);
            var card3 = CreateSectionCard(4, "Totals", "VAT, withholding tax and the amount the client pays. They follow the service invoices and can't be typed.", taxLayout, BuildSoaAdjustPanel());
            var card4 = CreateSectionCard(5, "Sign-off", "The service invoices on this statement and the people who prepare and receive it.", gridSign, lblSiHint);
            soaCardClient = card1; soaCardPicker = cardPicker; soaCardLines = card2; soaCardTotals = card3; soaCardSign = card4;
            pnlFormBody.Controls.Add(card4);
            pnlFormBody.Controls.Add(CreateSectionSpacer());
            pnlFormBody.Controls.Add(card3);
            pnlFormBody.Controls.Add(CreateSectionSpacer());
            pnlFormBody.Controls.Add(card2);
            pnlFormBody.Controls.Add(CreateSectionSpacer());
            pnlFormBody.Controls.Add(cardPicker);
            pnlFormBody.Controls.Add(CreateSectionSpacer());
            pnlFormBody.Controls.Add(card1);
            pnlFormBody.Controls.Add(txtSoaNumber);
            pnlFormBody.ResumeLayout(true);
            // ---------------- Action bar (right-to-left: main action at the far right)
            btnSaveSoa = MakeFormButton("💾  Save statement", "primary", Dpi(210));
            btnSaveSoa.Height = Dpi(40);
            btnSaveSoa.Click += BtnSaveSoa_Click;
            btnPrintDrawer = MakeFormButton("🖨  Print SOA", "secondary", Dpi(150));
            btnPrintDrawer.Height = Dpi(40);
            btnPrintDrawer.Click += (s, e) => PrintCurrentDraftSoa();
            btnDeleteSoa = MakeFormButton("Cancel statement", "danger", Dpi(160));
            btnDeleteSoa.Height = Dpi(40);
            btnDeleteSoa.Click += BtnDeleteSoa_Click;
            btnClearForm = MakeFormButton("Clear form", "secondary", Dpi(130));
            btnClearForm.Height = Dpi(40);
            btnClearForm.Click += (s, e) => ClearForm();
            foreach (var b in new[] { btnSaveSoa, btnPrintDrawer, btnDeleteSoa })   // Dec 3: no Clear form button on the screen (btnClearForm stays an unused object)
            {
                b.Margin = new Padding(Dpi(10), 0, 0, 0);
                flowFormActions.Controls.Add(b);
            }
        }
        private void StyleFullPageForm()
        {
            UIThemeHelper.SetButtonRole(btnToggleForm, "primary");
            UIThemeHelper.SetButtonRole(btnCloseForm, "secondary");
            UIThemeHelper.SetButtonRole(btnSoaBack, "secondary");
            pnlForm.BackColor = AppTheme.Canvas;
            pnlFormBody.BackColor = AppTheme.Canvas;
            pnlFormHeaderBar.BackColor = AppTheme.Canvas;
            lblFormHeader.BackColor = AppTheme.Canvas;
            lblFormHeader.ForeColor = AppTheme.TextPrimary;
            numTotalAmountDue.BackColor = AppTheme.AccentSoft;
            numTotalAmountDue.ForeColor = AppTheme.AccentText;
            gridItems.ColumnHeadersDefaultCellStyle.BackColor = Pal.C(219, 234, 254);
            gridItems.ColumnHeadersDefaultCellStyle.ForeColor = Pal.C(30, 58, 138);
            gridItems.ColumnHeadersHeight = Dpi(36);
            CenterFormContent();
        }
        private void SizeItemsGrid()
        {
            if (pnlItemsGridHost == null || gridItems == null) return;
            // Rows grow with their DR lists, so the table is sized from the real row heights.
            try { gridItems.AutoResizeRows(DataGridViewAutoSizeRowsMode.AllCells); } catch (Exception ex) { ErrLog.Swallowed(ex); }
            int rowsH = gridItems.Rows.Cast<DataGridViewRow>().Sum(r => r.Height);
            int h = Math.Max(gridItems.ColumnHeadersHeight, Dpi(36)) + Math.Max(rowsH, 4 * Dpi(30)) + Dpi(22) + (sheetTotals?.TotalHeight ?? 0);
            pnlItemsGridHost.Height = Math.Max(h, Dpi(260)); // no inner scroll bar: the page grows and scrolls as one
        }
        private void UpdateItemsSummary()
        {
            UpdateSoaTypeLock();
            if (lblItemsTotals == null || gridItems == null) return;
            SizeItemsGrid();
            if (gridItems.Rows.Count == 0)
            {
                lblItemsTotals.Text = "No trips yet. Import completed trips above, or add rows by hand.";
                lblItemsTotals.Visible = true;
                return;
            }
            var trips = new HashSet<string>();
            int unpriced = 0;
            foreach (DataGridViewRow row in gridItems.Rows)
            {
                if (row.IsNewRow) continue;
                decimal.TryParse(row.Cells["colAmount"].Value?.ToString(), out var a);
                string trip = row.Cells["colTripNo"].Value?.ToString() ?? "";
                if (trips.Add(trip) && a <= 0)
                {
                    // the first row of each trip carries its price
                    unpriced++;
                }
            }
            // Dec 1: the rows/trips/total sales line is not shown; only the missing-amount warning
            if (unpriced > 0)
            {
                lblItemsTotals.Text = $"⚠ {unpriced} trip{(unpriced == 1 ? "" : "s")} without an amount";
                lblItemsTotals.ForeColor = AppTheme.WarningText;
                lblItemsTotals.Visible = true;
            }
            else
            {
                lblItemsTotals.Text = "";
                lblItemsTotals.Visible = false;
            }
        }
        private void OpenNewStatement()
        {
            if (keep.Kept) { keep.Resume(this, SetFormVisibility); return; } // a kept draft comes back as it was left, never blank
            isEditingExisting = false;
            ClearForm();
            ApplyFormMode();
            SetFormVisibility(true);
            RefreshPicker();
            cbClient.Focus();
        }
        private void OpenEditStatement(StatementOfAccount soa)
        {
            string why = MJdatabase.WhySoaCannotBeEdited(soa);
            if (why.Length > 0)
            {
                // Nov 8: it still opens, read-only, with its history (the reason is shown at the top of the page).
                var ci = MJdatabase.GetSoaCancelInfo(soa.Id);
                if (ci.Any) why += $"\n\nCancelled{(ci.By.Length > 0 ? " by " + ci.By : "")}{(ci.At.HasValue ? " on " + Fmt.DateTimeText(ci.At.Value) : "")}." + (ci.Reason.Length > 0 ? $"\nReason: {ci.Reason}" : "");
                selectedSoa = soa;
                BindSoaToDrawer(soa);
                isEditingExisting = true;
                ApplyFormMode();
                SetFormVisibility(true);
                EnterSoaViewOnly(soa, why);
                return;
            }
            selectedSoa = soa;
            BindSoaToDrawer(soa);
            isEditingExisting = true;
            ApplyFormMode();
            SetFormVisibility(true);
            RefreshPicker();
        }
        private void ApplyFormMode()
        {
            btnDeleteSoa.Visible = isEditingExisting;
            btnClearForm.Visible = !isEditingExisting;
            btnSaveSoa.Text = isEditingExisting ? "💾  Save changes" : "💾  Save statement";
            lblFormHeader.Text = isEditingExisting && selectedSoa != null
                ? $"Statement  ·  {selectedSoa.SoaNumber}" + (string.IsNullOrWhiteSpace(selectedSoa.SalesInvoiceNo) ? "" : $"  (SI {selectedSoa.SalesInvoiceNo})")
                : $"New Statement of Account  ·  {txtSoaNumber.Text}";
            SyncSoaWizardButtons(); // a saved statement makes every step clickable; Reset belongs to step 1 of a new one
        }

        private void SetupGridColumns()
        {
            gridSoa.Columns.Clear();
            gridSoa.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "SoaNumber", HeaderText = "SOA Ref #", FillWeight = 110, MinimumWidth = 90, ReadOnly = true });
            gridSoa.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IssueDate", HeaderText = "Issue Date", FillWeight = 85, MinimumWidth = 75, ReadOnly = true, DefaultCellStyle = { Format = "MM/dd/yyyy" } });
            gridSoa.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ClientName", HeaderText = "Client Company", FillWeight = 145, MinimumWidth = 110, ReadOnly = true });
            gridSoa.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PeriodCovered", HeaderText = "Period Covered", FillWeight = 120, MinimumWidth = 95, ReadOnly = true });
            gridSoa.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "DeliveryType", HeaderText = "Type", FillWeight = 50, MinimumWidth = 64, ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            gridSoa.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TotalSalesVatInc", HeaderText = "Gross Sales", FillWeight = 95, MinimumWidth = 80, ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Format = "N2" } });
            gridSoa.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TotalAmount", HeaderText = "Total Due (PHP)", FillWeight = 105, MinimumWidth = 85, ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Format = "N2", Font = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold) } });
            gridSoa.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "SalesInvoiceNo", HeaderText = "Service invoices", FillWeight = 80, MinimumWidth = 65, ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold) } });
            gridSoa.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || gridSoa.Columns[e.ColumnIndex].DataPropertyName != "Status" || e.Value is not string st) return;
                if (gridSoa.Rows[e.RowIndex].DataBoundItem is not StatementOfAccount row) return;
                e.Value = StatusText.BillingText(st, row.TotalAmount); // Unpaid reads For Collection; the stored word is unchanged
                e.FormattingApplied = true;
            };
            gridSoa.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Status", HeaderText = "Status", FillWeight = 75, MinimumWidth = StatusColumnMinWidth(), ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
        }

        /// <summary>Nov 17: the list's status for a saved statement that has no service invoice yet (see LoadData).</summary>
        private const string NoInvoiceStatus = "No invoice";

        /// <summary>Nov 17: true when the statement still needs its service invoice (the list shows "No invoice").</summary>
        private static bool NeedsServiceInvoice(StatementOfAccount? soa) => soa != null && soa.Id > 0 && RowMenu.Is(soa.Status, NoInvoiceStatus);

        /// <summary>
        /// Nov 17: "Create service invoice" (row menu and the button in the Status column): opens Service Invoices on this statement — one invoice for the
        /// whole statement when it can be billed whole, otherwise each trip without an invoice in turn (the same as "Issue Invoice" after saving a statement).
        /// </summary>
        private void CreateServiceInvoiceFor(StatementOfAccount soa)
        {
            if (!NeedsServiceInvoice(soa)) return;
            var hub = FinanceHubView.Of(this);
            if (hub == null) { QuietBox.Show("Open Payments → Service Invoices to make the invoice for " + soa.SoaNumber + ".", "Create service invoice", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            hub.InvoiceStatement(soa.Id);
        }

        /// <summary>Nov 28: the Status column is never narrower than its "+ Create service invoice" button text (plus the button's padding), so it is not cut.</summary>
        private int StatusColumnMinWidth()
        {
            using var f = new Font("Segoe UI Semibold", 8.25F);
            return TextRenderer.MeasureText("＋ Create service invoice", f).Width + Dpi(8) + Dpi(20);
        }
        /// <summary>The "+ Create service invoice" button drawn in the Status cell of a "No invoice" row (bounds inside the cell).</summary>
        private Rectangle CreateInvoiceButtonRect(Rectangle cell)
        {
            int h = Math.Min(cell.Height - Dpi(8), Dpi(26));
            var r = new Rectangle(cell.X + Dpi(4), cell.Y + (cell.Height - h) / 2, cell.Width - Dpi(8), h);
            return r.Width < Dpi(40) ? Rectangle.Empty : r;
        }

        /// <summary>Nov 17: Status column: a "No invoice" statement shows a "+ Create service invoice" button there.</summary>
        private void SetupCreateInvoiceButton()
        {
            bool IsStatusCol(int c) => c >= 0 && c < gridSoa.Columns.Count && gridSoa.Columns[c].DataPropertyName == "Status";
            StatementOfAccount? RowSoa(int r) => r >= 0 && r < gridSoa.Rows.Count ? gridSoa.Rows[r].DataBoundItem as StatementOfAccount : null;
            gridSoa.CellPainting += (s, e) =>
            {
                if (e.RowIndex < 0 || !IsStatusCol(e.ColumnIndex) || e.Graphics == null || !NeedsServiceInvoice(RowSoa(e.RowIndex))) return;
                e.PaintBackground(e.CellBounds, (e.State & DataGridViewElementStates.Selected) != 0);
                var r = CreateInvoiceButtonRect(e.CellBounds);
                if (!r.IsEmpty)
                {
                    var g = e.Graphics;
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var path = new System.Drawing.Drawing2D.GraphicsPath())
                    {
                        int rad = Dpi(6), d = rad * 2;
                        path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90); path.CloseFigure();
                        using var b = new SolidBrush(AppTheme.Accent);
                        g.FillPath(b, path);
                    }
                    using var f = new Font("Segoe UI Semibold", 8.25F);
                    TextRenderer.DrawText(g, "＋ Create service invoice", f, r, AppTheme.OnAccent,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
                e.Handled = true;
            };
            gridSoa.CellMouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left || e.RowIndex < 0 || !IsStatusCol(e.ColumnIndex)) return;
                var soa = RowSoa(e.RowIndex);
                if (!NeedsServiceInvoice(soa)) return;
                var cell = gridSoa.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
                var r = CreateInvoiceButtonRect(new Rectangle(0, 0, cell.Width, cell.Height));
                if (r.Contains(e.Location)) BeginInvoke(new Action(() => CreateServiceInvoiceFor(soa!)));
            };
            gridSoa.CellMouseMove += (s, e) =>
            {
                bool over = e.RowIndex >= 0 && IsStatusCol(e.ColumnIndex) && NeedsServiceInvoice(RowSoa(e.RowIndex));
                var want = over ? Cursors.Hand : Cursors.Default;
                if (gridSoa.Cursor != want) gridSoa.Cursor = want;
            };
            gridSoa.MouseLeave += (s, e) => { if (gridSoa.Cursor != Cursors.Default) gridSoa.Cursor = Cursors.Default; };
            gridSoa.CellToolTipTextNeeded += (s, e) =>
            {
                if (e.RowIndex >= 0 && IsStatusCol(e.ColumnIndex) && RowSoa(e.RowIndex) is StatementOfAccount soa && NeedsServiceInvoice(soa))
                    e.ToolTipText = $"{soa.SoaNumber} has no service invoice yet. Click to make it.";
            };
        }

        private void SetupContextMenu()
        {
            SetupCreateInvoiceButton();
            RowMenu.Attach(gridSoa, (m, rows) =>
            {
                if (rows[0].DataBoundItem is not StatementOfAccount soa) return;
                selectedSoa = soa;
                m.Items.AddRange(RowMenu.Header($"📑  Statement {soa.SoaNumber}",
                    $"{RowMenu.Short(soa.ClientName, 28)} · {RowMenu.Money(soa.TotalAmount)} · {soa.PeriodCovered} · {StatusText.BillingText(soa.Status, soa.TotalAmount)}"));
                m.Items.Add(RowMenu.Item("Edit statement", () => OpenEditStatement(soa), "Enter"));
                m.Items.Add(RowMenu.Good("Print official statement", () => PrintOfficialSoa(soa)));
                // Nov 17: "Mark as sent to client" removed; a statement with no service invoice yet can make one from here.
                m.Items.Add(RowMenu.Good("Create service invoice", () => CreateServiceInvoiceFor(soa), NeedsServiceInvoice(soa)));
                var stale = MJdatabase.NeedsReissue(MJdatabase.DocSoa, soa.Id, soa.TotalAmount);
                if (stale != null) m.Items.Add(RowMenu.Item($"⚠ Changed since it was {stale.Kind.ToLowerInvariant()} ({Fmt.Short(stale.At)}, PHP {stale.Amount:N2}): reprint and resend", () => PrintOfficialSoa(soa)));
                m.Items.Add(RowMenu.Item(string.IsNullOrWhiteSpace(soa.SalesInvoiceNo) ? "No sales invoice linked" : $"Show sales invoice {soa.SalesInvoiceNo}", () => OpenLinkedInvoice(), "", !string.IsNullOrWhiteSpace(soa.SalesInvoiceNo)));
                m.Items.Add(RowMenu.Item("Open client profile", () => MainForm.Instance?.OpenClientProfile(soa.ClientName), "", !string.IsNullOrWhiteSpace(soa.ClientName)));
                m.Items.Add(RowMenu.Sep());
                m.Items.Add(RowMenu.CopySub(this, ("Statement number", soa.SoaNumber), ("Client", soa.ClientName), ("TIN", soa.ClientTin), ("Period covered", soa.PeriodCovered),
                    ("Sales invoice number", soa.SalesInvoiceNo), ("Total amount due", soa.TotalAmount.ToString("N2")),
                    ("Summary", $"SOA {soa.SoaNumber} — {soa.ClientName}, {soa.PeriodCovered}: {RowMenu.Money(soa.TotalAmount)} (VAT {RowMenu.Money(soa.VatAmount)}, EWT {RowMenu.Money(soa.WithholdingTax)})")));
                m.Items.Add(RowMenu.Sub("🔎  Find",
                    RowMenu.Item("Other statements for this client", () => RowMenu.Search(txtGridSearch, soa.ClientName)),
                    RowMenu.Item("This client's invoices", () => FinanceHubView.Of(this)?.ShowInvoices(soa.ClientName))));
                m.Items.Add(RowMenu.ExportSub(gridSoa, "Statements_Of_Account", "Statements of Account", () => PrintHelper.PrintGridReport("Statements of Account", gridSoa, "Issued statements of account.")));
                m.Items.Add(RowMenu.Sep());
                m.Items.Add(RowMenu.Danger("Cancel statement…", () => { selectedSoa = soa; CancelStatement(soa); }));
            });
            gridSoa.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && gridSoa.CurrentRow?.DataBoundItem is StatementOfAccount soa) { OpenEditStatement(soa); e.Handled = true; e.SuppressKeyPress = true; }
            };
            SetupItemsMenu();
        }
        /// <summary>Right-click on the trips table inside the statement form.</summary>
        private void SetupItemsMenu()
        {
            RowMenu.Attach(gridItems, (m, rows) =>
            {
                var picked = rows.Where(r => !r.IsNewRow).ToList();
                if (picked.Count == 0) return;
                var first = picked[0];
                string dest = first.Cells["colDest"].Value?.ToString() ?? "";
                int did = 0;
                int.TryParse(first.Cells["colDeliveryId"].Value?.ToString(), out did);
                m.Items.AddRange(RowMenu.Header(picked.Count > 1 ? $"{picked.Count} trip rows" : $"Trip {first.Cells["colTripNo"].Value} · {RowMenu.Short(dest, 34)}",
                    picked.Count > 1 ? "Change or remove them together" : (did > 0 ? "Filled from a trip report" : "Typed by hand")));
                m.Items.Add(RowMenu.Item(picked.Count > 1 ? $"Edit a column on {picked.Count} rows…" : "Edit a column…", () => BulkEditSelectedRows()));
                m.Items.Add(RowMenu.Item("Add a blank row", () => AddBlankGridRow()));
                if (did > 0) m.Items.Add(RowMenu.Item("Refresh lines from trip reports", () => RefreshLinesFromTripReports()));
                if (did > 0 && picked.Count == 1) m.Items.Add(RowMenu.Item("Open the dispatch", () => RowMenu.OpenDispatch(this, did, null)));
                m.Items.Add(RowMenu.Sep());
                m.Items.Add(RowMenu.Danger(picked.Count > 1 ? $"Remove {picked.Count} rows" : "Remove this row", () => RemoveSelectedRows()));
            }, allowMultiSelect: true);
        }
        /// <summary>Rows filled from a trip report: its dispatch must be completed, still have a saved trip report and not be on another statement.</summary>
        /// <summary>A special trip can be billed on one statement only.</summary>
        private bool CheckSpecialTripsBeforeSave()
        {
            if (!gridItems.Columns.Contains("colSpecialTrip")) return true;
            var ids = new HashSet<int>();
            foreach (DataGridViewRow r in gridItems.Rows)
                if (!r.IsNewRow && int.TryParse(r.Cells["colSpecialTrip"].Value?.ToString(), out int id) && id > 0)
                {
                    if (!ids.Add(id)) { MessageBox.Show(this, "The same special trip is on this statement twice. Remove one of its lines.", "Special Trip Already Added", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
                }
            if (ids.Count == 0) return true;
            string thisSoa = isEditingExisting && selectedSoa != null ? selectedSoa.SoaNumber : "";
            var links = MJdatabase.GetSpecialTripLinks();
            var problems = ids.Where(id => links.TryGetValue(id, out var l) && l.OnSoa && !string.Equals(l.SoaNumber, thisSoa, StringComparison.OrdinalIgnoreCase))
                              .Select(id => { var t = MJdatabase.GetSpecialTripById(id); return $"• {t?.OrderReference ?? "#" + id} is already billed on {links[id].SoaNumber}"; }).ToList();
            if (problems.Count == 0) return true;
            MessageBox.Show(this, "These special trips are already on another statement:\n\n" + string.Join("\n", problems) + "\n\nRemove their lines from this statement.", "Special Trip Already Billed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        private bool CheckLinkedDispatchesBeforeSave()
        {
            if (!gridItems.Columns.Contains("colDeliveryId")) return true;
            var ids = new HashSet<int>();
            foreach (DataGridViewRow r in gridItems.Rows)
                if (!r.IsNewRow && int.TryParse(r.Cells["colDeliveryId"].Value?.ToString(), out int id) && id > 0) ids.Add(id);
            if (ids.Count == 0) return true;
            var billed = MJdatabase.GetBilledDeliveryIds(isEditingExisting && selectedSoa != null ? selectedSoa.Id : 0);
            // Nov 6: a trip's own service invoice is now required before it goes on a statement (it is no longer "billed directly").
            var reported = MJdatabase.GetTripReportDeliveryIds();
            var problems = new List<string>();
            foreach (int id in ids)
            {
                var d = MJdatabase.GetDeliveryById(id);
                if (d == null) continue;
                if (!DispatchGate.IsCompleted(d.Status)) problems.Add($"{d.DispatchNumber} is still \"{d.Status}\" — finish its trip report first (that completes the dispatch)");
                else if (billed.TryGetValue(id, out var other)) problems.Add($"{d.DispatchNumber} is already billed on {other}");
                // The statement is made from completed trip reports: a report voided after the trip was added can't be billed.
                else if (!reported.Contains(id)) problems.Add($"{d.DispatchNumber} has no saved trip report any more (it may have been voided) — file it again or remove these rows");
            }
            if (problems.Count == 0) return true;
            MessageBox.Show("This statement can't be saved yet:\n\n• " + string.Join("\n• ", problems) + "\n\nRemove those rows or fix the dispatches, then save again.", "Check the dispatches", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        public void FilterByText(string text)
        {
            if (pnlForm.Visible) SetFormVisibility(false);
            RowMenu.Search(txtGridSearch, text);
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
            ExitSoaViewOnly(); // a read-only view never carries over to the next statement
            if (!visible && pnlForm.Visible) soaPage = SoaPage.List; // Nov 28: a closed form (saved, discarded or Back) lands on the list page
            // Nov 6: a form is blank whenever it is opened or left.
            if (!visible && pnlForm.Visible && IsHandleCreated && !keep.Keeping) ClearForm();
            if (visible) formDirty ??= new FormDirtyTracker(pnlForm);
            if (!keep.Keeping && !(visible && keep.Resuming)) formDirty?.Reset();
            if (visible) keep.Restored(btnToggleForm);
            tblMasterContent.SuspendLayout();
            // The statement form is a full page of its own: it replaces the list instead of sitting beside it.
            if (visible) tblMasterContent.Visible = true; // Nov 28: the creation page hides the table that holds the form
            pnlForm.Visible = visible;
            tblMasterContent.ColumnStyles[0].SizeType = visible ? SizeType.Percent : SizeType.Absolute;
            tblMasterContent.ColumnStyles[0].Width = visible ? 100F : 0F;
            tblMasterContent.ColumnStyles[1].SizeType = visible ? SizeType.Absolute : SizeType.Percent;
            tblMasterContent.ColumnStyles[1].Width = visible ? 0F : 100F;
            tblMasterContent.Padding = visible ? new Padding(0) : new Padding(12);
            tblMasterContent.ResumeLayout(true);
            if (visible)
            {
                // Dec 4: the form can be shown while the table that holds it was hidden (the creation page), so its docked children (header, body,
                // pinned action bar) may still be laid out for an old size: lay the whole form out again now that it is visible.
                pnlForm.PerformLayout();
                foreach (Control c in pnlForm.Controls) c.PerformLayout();
                CenterFormContent();
                if (!keep.Resuming) wizard?.GoToStep(1); // a form opens on its first step (a kept draft comes back on the step it was left on)
                pnlFormBody.AutoScrollPosition = new Point(0, 0);
                UpdateItemsSummary();
                OnSoaFormOpened();
            }
            else OnSoaFormClosed();
            MainForm.Instance?.NotifyDrawerToggled(visible);
        }

        private void OpenSoaTableEditor(Label bannerLabel)
        {
            if (gridItems == null || !Features.On(Features.StoreTableEditHeader)) return;
            var colSpecs = new List<SpecialTripColumnDef>();
            foreach (DataGridViewColumn col in gridItems.Columns)
            {
                if (col is DataGridViewButtonColumn) continue; // the "…" DR button is not data
                colSpecs.Add(new SpecialTripColumnDef
                {
                    Key = col.Name,
                    HeaderText = col.HeaderText,
                    Width = col.Width,
                    IsFill = false
                });
            }

            var rowDicts = new List<Dictionary<string, string>>();
            foreach (DataGridViewRow row in gridItems.Rows)
            {
                if (row.IsNewRow) continue;
                var dict = new Dictionary<string, string>();
                foreach (DataGridViewColumn col in gridItems.Columns)
                {
                    if (col is DataGridViewButtonColumn) continue;
                    dict[col.Name] = row.Cells[col.Name].Value?.ToString() ?? "";
                }
                rowDicts.Add(dict);
            }

            using var dlg = new SpecialTripTableEditorDialog(
                bannerLabel.Text,
                "Customize Statement of Account table columns, headers, delivery receipts, and billing rows.",
                colSpecs,
                rowDicts);

            if (dlg.ShowDialog(this.FindForm()) == DialogResult.OK)
            {
                bannerLabel.Text = dlg.EditedTableTitle;
                isBindingForm = true;
                try
                {
                    foreach (var spec in dlg.EditedColumns)
                    {
                        if (gridItems.Columns.Contains(spec.Key) && gridItems.Columns[spec.Key] is DataGridViewColumn existingCol)
                        {
                            existingCol.HeaderText = spec.HeaderText;
                        }
                        else
                        {
                            gridItems.Columns.Add(new DataGridViewTextBoxColumn
                            {
                                Name = spec.Key,
                                HeaderText = spec.HeaderText,
                                Width = Math.Max(70, spec.Width),
                                ReadOnly = false
                            });
                        }
                    }

                    gridItems.Rows.Clear();
                    foreach (var rDict in dlg.EditedRows)
                    {
                        int rIdx = gridItems.Rows.Add();
                        var gRow = gridItems.Rows[rIdx];
                        foreach (var kv in rDict)
                        {
                            if (gridItems.Columns.Contains(kv.Key) && gridItems.Columns[kv.Key] is not DataGridViewButtonColumn)
                            {
                                gRow.Cells[kv.Key].Value = kv.Key == "colDr" ? DrList.Normalize(kv.Value) : kv.Value;
                            }
                        }
                    }
                }
                finally
                {
                    isBindingForm = false;
                }
                RecalculateTaxes(manualOverride: false);
                SizeItemsGrid();
            }
        }

        /// <summary>
        /// Nov 14: the client lists come from Master Data (active clients, by company name; Individual clients are listed under their name).
        /// Nothing is hard-coded and nothing is pre-selected. It is read again on RefreshData, when the tab is shown, and when a client is saved.
        /// </summary>
        private void LoadClients()
        {
            List<string> names;
            try
            {
                names = MJdatabase.GetClients().Where(c => c.IsActive && !string.IsNullOrWhiteSpace(c.CompanyName))
                    .Select(c => c.CompanyName.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); names = new List<string>(); }

            string pickedForm = cbClient.Text?.Trim() ?? "";
            string pickedFilter = cbFilterClient.SelectedItem?.ToString() ?? "All clients";
            bool was = isBindingForm;
            isBindingForm = true;   // refilling the lists must not look like the user picked or cleared a client
            try
            {
                cbClient.Items.Clear();
                cbFilterClient.Items.Clear();
                cbFilterClient.Items.Add("All clients");
                foreach (var cl in names) { cbClient.Items.Add(cl); cbFilterClient.Items.Add(cl); }
                // A statement already open for a client that was archived since keeps showing that client.
                if (pickedForm.Length > 0 && !names.Contains(pickedForm, StringComparer.OrdinalIgnoreCase)) cbClient.Items.Add(pickedForm);
                if (pickedForm.Length > 0) cbClient.SelectedItem = cbClient.Items.Cast<object>().FirstOrDefault(i => string.Equals(i.ToString(), pickedForm, StringComparison.OrdinalIgnoreCase));
                int fi = cbFilterClient.Items.IndexOf(pickedFilter);
                cbFilterClient.SelectedIndex = fi >= 0 ? fi : 0;
            }
            finally { isBindingForm = was; }
        }

        /// <summary>Puts a client's name in the client box. A name that is not in the list (a client archived or never saved in Master Data) is added, so an open or old statement still shows its client.</summary>
        private void ShowClientName(string? name)
        {
            string n = (name ?? "").Trim();
            if (n.Length > 0 && !cbClient.Items.Cast<object>().Any(i => string.Equals(i.ToString(), n, StringComparison.OrdinalIgnoreCase))) cbClient.Items.Add(n);
            cbClient.Text = n.Length == 0 ? "" : (cbClient.Items.Cast<object>().Select(i => i.ToString() ?? "").FirstOrDefault(i => string.Equals(i, n, StringComparison.OrdinalIgnoreCase)) ?? n);
        }

        private void OnClientsChanged()
        {
            if (IsDisposed || !IsHandleCreated) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(LoadClients)); } catch (Exception ex) { ErrLog.Swallowed(ex); } }
            else LoadClients();
        }

        /// <summary>Nov 13: the saved statement's address and TIN are the client's profile, not what the boxes show (the boxes are the fallback only when there is no profile).</summary>
        private void ApplyClientProfile(StatementOfAccount soa)
        {
            var prof = ClientProfileDetails(soa.ClientName);
            soa.ClientAddress = prof.Found ? prof.Address.Trim() : txtClientAddress.Text.Trim();
            soa.ClientTin = prof.Found ? prof.Tin.Trim() : txtClientTin.Text.Trim();
        }

        internal const string ClientProfileHint = "From the client's profile. To change it, edit the client in Master Data › Clients";

        /// <summary>The client's address and TIN from its profile (MORE THAN CAKES, INC. falls back to its fixed details when it has no profile).</summary>
        private static (string Address, string Tin, bool Found) ClientProfileDetails(string cname)
        {
            cname = (cname ?? "").Trim();
            if (cname.Length == 0) return ("", "", false);
            var cl = MJdatabase.GetClientByCompanyName(cname);
            if (cl != null) return (cl.Address ?? "", string.IsNullOrWhiteSpace(cl.TIN) ? "" : cl.TIN, true);
            if (cname.Equals("MORE THAN CAKES, INC.", StringComparison.OrdinalIgnoreCase)) return ("BCS CMPD., ALCANTARA ST., VIGAN CITY, ILOCOS SUR", "006-896-371-000", true);
            return ("", "", false);
        }

        private void AutoFillClientDetails()
        {
            var d = ClientProfileDetails(cbClient.Text);
            if (!d.Found) { txtClientAddress.Text = ""; txtClientTin.Text = ""; return; }
            txtClientAddress.Text = d.Address;
            txtClientTin.Text = d.Tin;
            txtClientTin.PlaceholderText = d.Tin.Length == 0 ? "This client has no TIN: add it in Master Data › Clients" : "From the client's profile";
            AutoFillAccountants();
        }

        // Nov 28: what was last put into Received by 1 / 2 from the client's accountants (so a client change replaces only auto-filled text).
        private string autoReceivedBy1 = "", autoReceivedBy2 = "";
        /// <summary>Nov 28: on a NEW statement, Received by 1 / 2 take the client's Accountant 1 / 2 when the box is empty or still holds the
        /// previous client's auto-filled name. Typed text is never overwritten; a saved statement is never touched.</summary>
        private void AutoFillAccountants()
        {
            if (isEditingExisting || soaViewOnly || isBindingForm) return;
            ClientCompany? cl = null;
            try { string cn = (cbClient.Text ?? "").Trim(); if (cn.Length > 0) cl = MJdatabase.GetClientByCompanyName(cn); } catch (Exception ex) { ErrLog.Swallowed(ex); }
            string a1 = DailyRules.Tidy(cl?.Accountant1), a2 = DailyRules.Tidy(cl?.Accountant2);
            if (txtReceivedBy1.Text.Trim().Length == 0 || txtReceivedBy1.Text == autoReceivedBy1) { txtReceivedBy1.Text = a1; autoReceivedBy1 = a1; }
            if (txtReceivedBy2.Text.Trim().Length == 0 || txtReceivedBy2.Text == autoReceivedBy2) { txtReceivedBy2.Text = a2; autoReceivedBy2 = a2; }
        }

        public void RefreshData()
        {
            LoadClients();
            LoadData();
        }

        private void LoadData()
        {
            try
            {
                allSoas = MJdatabase.GetStatementsOfAccount();
                ShowPaymentStateInList(allSoas);
                FilterGridData();
                if (pnlForm == null || !pnlForm.Visible) RefreshSoaReadyBanner();
            }
            catch (Exception ex)
            { ErrLog.Error("StatementOfAccountView", ex); 
                MessageBox.Show($"Failed to load Statements of Account: {ex.Message}", "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        /// <summary>
        /// Nov 6: a statement is Unpaid until its one collection receipt makes it Paid (no part payments). For the list only,
        /// a statement with no SI no. yet shows "No invoice". A paid statement can't be edited.
        /// </summary>
        private static void ShowPaymentStateInList(List<StatementOfAccount> list)
        {
            // Nov 6 workflow: a statement's status is stored (Unpaid until its receipt makes it Paid). The list only marks
            // statements that have no service invoice yet, and old statements that hold both normal and special trips.
            try
            {
                var withInvoices = MJdatabase.GetInvoices().Where(i => i.SoaId > 0).Select(i => i.SoaId).ToHashSet();
                foreach (var soa in list)
                {
                    if (soa.Status.Equals(PayStatus.Unpaid, StringComparison.OrdinalIgnoreCase) && !withInvoices.Contains(soa.Id) && string.IsNullOrWhiteSpace(soa.SalesInvoiceNo)) soa.Status = "No invoice";
                    if (soa.SoaType == SoaTypes.Mixed) soa.Status += " · Mixed (old)";
                }
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
        }
        private void FilterGridData()
        {
            string q = txtGridSearch?.Text.Trim().ToLower() ?? "";
            string filterClient = cbFilterClient?.SelectedItem?.ToString() ?? "All clients";
            var filtered = allSoas.Where(soa =>
            {
                if (filterClient != "All clients" && !soa.ClientName.Equals(filterClient, StringComparison.OrdinalIgnoreCase)) return false;
                if (string.IsNullOrEmpty(q) && (paidChip?.SelectedIndex ?? 0) == 0 && string.Equals(soa.Status, PayStatus.Paid, StringComparison.OrdinalIgnoreCase)) return false;
                if (string.IsNullOrEmpty(q) && (cancelledChip?.SelectedIndex ?? 0) == 0 && (soa.Status ?? "").StartsWith("Cancelled", StringComparison.OrdinalIgnoreCase)) return false;
                if (!string.IsNullOrEmpty(q))
                {
                    bool match = (soa.SoaNumber?.ToLower().Contains(q) ?? false) ||
                                 (soa.ClientName?.ToLower().Contains(q) ?? false) ||
                                 (soa.SalesInvoiceNo?.ToLower().Contains(q) ?? false) ||
                                 (soa.PeriodCovered?.ToLower().Contains(q) ?? false) ||
                                 StatusText.BillingText(soa.Status, soa.TotalAmount).ToLower().Contains(q);
                    if (!match) return false;
                }
                return true;
            }).ToList();

            gridSoa.DataSource = null;
            gridSoa.DataSource = filtered;
            UpdateSoaSummary(filtered.ToList());
            if (lblForCollectionTitle != null) lblForCollectionTitle.Text = $"Statement of Account ({filtered.Count:N0})"; // Nov 26: was "For collection (N)"
        }

        private Label? lblForCollectionTitle;

        private void GridSoa_SelectionChanged()
        {
            // The form is filled when a statement is opened for editing, not on every click in the list.
            if (pnlForm.Visible) return;
            if (gridSoa.SelectedRows.Count > 0 && gridSoa.SelectedRows[0].DataBoundItem is StatementOfAccount soa)
            {
                selectedSoa = soa;
            }
        }

        private void BindSoaToDrawer(StatementOfAccount soa)
        {
            isBindingForm = true;
            txtSoaNumber.Text = soa.SoaNumber;
            ShowClientName(soa.ClientName);
            txtClientAddress.Text = soa.ClientAddress;
            txtClientTin.Text = soa.ClientTin;
            dtpIssueDate.SetSafe(soa.IssueDate);
            var period = (soa.PeriodCovered ?? "").Split(new[] { " to " }, StringSplitOptions.None);
            if (period.Length == 2 && (Fmt.TryParseDate(period[0], out var pFrom) || DateTime.TryParse(period[0].Trim(), out pFrom)) && (Fmt.TryParseDate(period[1], out var pTo) || DateTime.TryParse(period[1].Trim(), out pTo)))
            {
                dtpPeriodFrom.SetSafe(pFrom);
                dtpPeriodTo.SetSafe(pTo);
            }
            cbSoaType.SelectedIndex = soa.SoaType == SoaTypes.Special ? 1 : 0;
            txtSalesInvoiceNo.Text = soa.SalesInvoiceNo;
            txtPreparedBy.Text = soa.PreparedBy ?? "";
            txtReceivedBy1.Text = soa.ReceivedBy1 ?? "";
            txtReceivedBy2.Text = soa.ReceivedBy2 ?? "";

            // The saved figures are shown exactly as saved: setting the boxes one by one must not re-work the total from the parts (a statement
            // saved under the older rule would show a different total than it was paid / issued for).
            bool wasCalculating = isCalculatingTaxes; isCalculatingTaxes = true;
            numTotalSales.SetSafe(Math.Min(numTotalSales.Maximum, Math.Max(numTotalSales.Minimum, soa.TotalSalesVatInc)));
            numVat.SetSafe(Math.Min(numVat.Maximum, Math.Max(numVat.Minimum, soa.VatAmount)));
            numNetOfVat.SetSafe(Math.Min(numNetOfVat.Maximum, Math.Max(numNetOfVat.Minimum, soa.NetOfVat)));
            numFuelSurchargeTotal.SetSafe(Math.Min(numFuelSurchargeTotal.Maximum, Math.Max(numFuelSurchargeTotal.Minimum, soa.FuelSurchargeTotal)));
            numWithholdingTax.SetSafe(Math.Min(numWithholdingTax.Maximum, Math.Max(numWithholdingTax.Minimum, soa.WithholdingTax)));
            numTotalAmountDue.SetSafe(Math.Min(numTotalAmountDue.Maximum, Math.Max(numTotalAmountDue.Minimum, soa.TotalAmount)));
            isCalculatingTaxes = wasCalculating;

            var items = MJdatabase.GetStatementOfAccountItems(soa.Id);
            gridItems.Rows.Clear();
            foreach (var it in items)
            {
                int r = gridItems.Rows.Add(it.TripNumber, Fmt.DateText(it.DateReceived), it.Zone, it.DrNumbers, it.Destination, it.DeliveryType, it.PlateNumber, it.Tonnage, it.DropCount, it.Amount, it.FuelSurcharge, it.DriverHelper, it.DeliveryId > 0 ? it.DeliveryId.ToString() : "");
                gridItems.Rows[r].Cells["colStoreCode"].Value = it.StoreCode;
                gridItems.Rows[r].Cells["colTripReport"].Value = it.TripReportNumber;
                gridItems.Rows[r].Cells["colCrates"].Value = it.TotalCrates;
                gridItems.Rows[r].Cells["colSpecialTrip"].Value = it.SpecialTripId > 0 ? it.SpecialTripId.ToString() : "";
            }
            // Nov 17: "Date store received" is the dispatch order's date (statements saved before show it too; nothing is written until the person saves),
            // and the trips are listed oldest to latest, here and in view-only. Money is never touched.
            ApplyDispatchDatesToRows();
            SortTripsByDateStoreReceived();

            isBindingForm = false;
            UpdateItemsSummary();
            // Nov 12: an unpaid statement saved under the old rule (fuel outside the VAT) shows the new computation when it is opened; saving writes it.
            // A paid or cancelled one keeps and shows exactly what it was saved with (never recomputed).
            bool open = string.Equals(soa.Status, PayStatus.Unpaid, StringComparison.OrdinalIgnoreCase) || string.Equals(soa.Status, "Draft", StringComparison.OrdinalIgnoreCase);
            if (open && soa.Id > 0 && !IsLegacySoa(soa.Id)) { try { RecalculateTaxes(manualOverride: false); } catch (Exception ex) { ErrLog.Swallowed(ex); } }
        }

        private void ClearForm()
        {
            MissingInput.ClearAll(this); // Nov 25: a fresh form never shows a stale red box
            selectedSoa = null;
            txtSoaNumber.Text = MJdatabase.GenerateNextSoaNumber();
            cbClient.SelectedIndex = -1; cbClient.Text = ""; txtClientAddress.Text = ""; txtClientTin.Text = ""; // Nov 6: blank until a client is picked
            dtpIssueDate.SetSafe(DateTime.Today);
            cbSoaType.SelectedIndex = 0;
            gridItems.Rows.Clear();
            txtSalesInvoiceNo.Text = "";
            txtPreparedBy.Text = "";
            txtReceivedBy1.Text = "";
            txtReceivedBy2.Text = "";
            autoReceivedBy1 = ""; autoReceivedBy2 = "";
            // Nov 28: a new statement is prepared by the signed-in user (only when that name passes the Prepared-by rule)
            { string me = DailyRules.Tidy(PrintKit.CurrentUserName); if (me.Length > 0 && DailyRules.SignOffNameOk(me)) txtPreparedBy.Text = me; }
            numTotalSales.SetSafe(0);
            numVat.SetSafe(0);
            numNetOfVat.SetSafe(0);
            numFuelSurchargeTotal.SetSafe(0);
            numWithholdingTax.SetSafe(0);
            numTotalAmountDue.SetSafe(0);
            UpdateItemsSummary();
            wizard?.GoToStep(1); // Reset goes back to step 1
            if (pnlForm.Visible) ApplyFormMode();
        }

        /// <summary>Adds every completed, not-yet-billed dispatch for the client and period to the statement.</summary>
        private void PopulateTripsFromCompletedDeliveries()
        {
            if (dtpPeriodTo.Value.Date < dtpPeriodFrom.Value.Date)
            {
                MessageBox.Show("The period's end date is before its start date.", "Add trips", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(cbClient.Text) && !chkPickerAllClients.Checked)
            {
                QuietBox.Show("Pick the client first, so only their trips are added.", "Add trips", MessageBoxButtons.OK, MessageBoxIcon.Information);
                cbClient.Focus();
                return;
            }
            RefreshPicker();
            var ready = gridPicker.Rows.Cast<DataGridViewRow>().Where(r => r.Tag is PickRow pr && pr.State == PickState.Ready).Select(r => ((PickRow)r.Tag!).Delivery).ToList();
            if (ready.Count == 0)
            {
                int needReport = pickerNeedReport;
                QuietBox.Show($"No completed trip reports are waiting to be billed for {(string.IsNullOrWhiteSpace(cbClient.Text) ? "this period" : cbClient.Text.Trim())}.\n\n"
                    + (needReport > 0 ? $"{needReport} completed trip{(needReport == 1 ? " still needs its" : "s still need their")} trip report (Operations → Trip reports) before {(needReport == 1 ? "it" : "they")} can be billed.\n\n" : "")
                    + "The list in step 2 shows which trips are already on this or another statement.", "Add trips", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            AddDeliveriesToStatement(ready);
        }

        private void AddBlankGridRow()
        {
            // A new line starts completely blank (system rule: no pre-filled rows).
            int r = gridItems.Rows.Add();
            if (r >= 0 && gridItems.Columns.Count > 0) { gridItems.CurrentCell = gridItems.Rows[r].Cells[0]; }
            RecalculateTaxes(manualOverride: false);
        }

        private void RemoveSelectedGridRow()
        {
            if (gridItems.SelectedCells.Count > 0)
            {
                int rIdx = gridItems.SelectedCells[0].RowIndex;
                if (rIdx >= 0 && rIdx < gridItems.Rows.Count)
                {
                    gridItems.Rows.RemoveAt(rIdx);
                    RecalculateTaxes(manualOverride: false);
                }
            }
        }
        private static void SetNum(NumericUpDown n, decimal v)
        {
            n.SetSafe(Math.Round(v, 2));
        }

        private void LiveCommitAmount(object? sender, EventArgs e)
        {
            try { if (!isBindingForm && gridItems.IsCurrentCellInEditMode && gridItems.IsCurrentCellDirty) gridItems.CommitEdit(DataGridViewDataErrorContexts.Commit); }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
        }

        private void RecalculateTaxes(bool manualOverride)
        {
            if (isCalculatingTaxes) return;
            isCalculatingTaxes = true;
            try
            {
                SyncDropsToStoreCount();   // Nov 14: No. of drops is never typed; it is the trip's store count
                if (!manualOverride)
                {
                    decimal amountSum = 0;
                    decimal fuelSum = 0;

                    foreach (DataGridViewRow row in gridItems.Rows)
                    {
                        if (row.IsNewRow) continue;
                        decimal rAmt = 0;
                        decimal rFuel = 0;
                        decimal.TryParse(row.Cells[9].Value?.ToString(), out rAmt);
                        decimal.TryParse(row.Cells[10].Value?.ToString(), out rFuel);

                        amountSum += rAmt;
                        fuelSum += rFuel;
                    }

                    // Nov 12: one formula (SoaTotals): the fuel surcharge is part of Total Sales, so VAT and the 2% withholding tax are on freight + fuel.
                    // The statement follows its trips' service invoices; an old statement that made its own invoice keeps the old rule.
                    decimal totalSales, vat, netOfVat, withholdingTax, totalDue;
                    var invTotals = InvoiceTotalsOfLines();
                    if (invTotals != null)
                    {
                        var t = SoaTotals.From(invTotals.Value.Freight, invTotals.Value.Fuel);
                        totalSales = t.TotalSales; vat = t.Vat; netOfVat = t.NetOfVat; withholdingTax = t.Withholding; totalDue = t.Due; fuelSum = t.Fuel;
                    }
                    else if (IsLegacySoa())
                    {
                        totalSales = amountSum + fuelSum;
                        vat = totalSales / 1.12m * 0.12m;
                        netOfVat = totalSales / 1.12m;
                        withholdingTax = netOfVat * 0.02m;
                        totalDue = netOfVat + vat - withholdingTax; // old rule: fuel inside the sales
                    }
                    else
                    {
                        var t = SoaTotals.From(amountSum, fuelSum);
                        totalSales = t.TotalSales; vat = t.Vat; netOfVat = t.NetOfVat; withholdingTax = t.Withholding; totalDue = t.Due; fuelSum = t.Fuel;
                    }
                    SetNum(numTotalSales, totalSales);
                    SetNum(numVat, vat);
                    SetNum(numNetOfVat, netOfVat);
                    SetNum(numFuelSurchargeTotal, fuelSum);
                    SetNum(numWithholdingTax, withholdingTax);
                    SetNum(numTotalAmountDue, totalDue);
                }
                else
                {
                    decimal totalSales = numTotalSales.Value;
                    decimal vat = numVat.Value;
                    decimal netOfVat = numNetOfVat.Value;
                    decimal fuel = numFuelSurchargeTotal.Value;
                    decimal wtax = numWithholdingTax.Value;
                    decimal totalDue = netOfVat + vat - wtax; // the fuel surcharge is already inside the sales
                    SetNum(numTotalAmountDue, totalDue);
                }
            }
            finally
            {
                isCalculatingTaxes = false;
            }
            UpdateItemsSummary();
        }

        private List<StatementOfAccountItem> CollectItemsFromGrid()
        {
            SyncDropsToStoreCount();
            var list = new List<StatementOfAccountItem>();
            foreach (DataGridViewRow row in gridItems.Rows)
            {
                if (row.IsNewRow) continue;
                // A line left completely blank is ignored.
                bool blank = string.IsNullOrWhiteSpace(row.Cells["colStoreCode"].Value?.ToString()) && string.IsNullOrWhiteSpace(row.Cells["colTripReport"].Value?.ToString())
                             && ((row.Cells["colCrates"].Value?.ToString() ?? "").Trim() is "" or "0");
                for (int ci = 0; blank && ci <= Math.Min(11, row.Cells.Count - 1); ci++)
                    if (!string.IsNullOrWhiteSpace(row.Cells[ci].Value?.ToString())) blank = false;
                if (blank) continue;
                int tripNo = int.TryParse(row.Cells[0].Value?.ToString(), out int t) ? t : list.Count + 1;
                string dtRecv = Fmt.StoredDate(row.Cells[1].Value?.ToString());
                string zone = row.Cells[2].Value?.ToString() ?? "";
                string dr = DrList.Normalize(row.Cells[3].Value?.ToString());
                string dest = row.Cells[4].Value?.ToString() ?? "";
                string dtype = row.Cells[5].Value?.ToString() ?? "REF";
                string plate = row.Cells[6].Value?.ToString() ?? "";
                string tons = row.Cells[7].Value?.ToString() ?? "6T";
                int drops = int.TryParse(row.Cells[8].Value?.ToString(), out int dp) ? dp : 1;
                decimal amt = decimal.TryParse(row.Cells[9].Value?.ToString(), out decimal a) ? a : 0;
                decimal fuel = decimal.TryParse(row.Cells[10].Value?.ToString(), out decimal fl) ? fl : 0;
                string dh = row.Cells[11].Value?.ToString() ?? "";

                int deliveryId = gridItems.Columns.Contains("colDeliveryId") && int.TryParse(row.Cells["colDeliveryId"].Value?.ToString(), out int dId) ? dId : 0;
                list.Add(new StatementOfAccountItem
                {
                    TripNumber = tripNo,
                    DateReceived = dtRecv,
                    Zone = zone,
                    DrNumbers = dr,
                    Destination = dest,
                    DeliveryType = dtype,
                    PlateNumber = plate,
                    Tonnage = tons,
                    DropCount = drops,
                    Amount = amt,
                    FuelSurcharge = fuel,
                    DriverHelper = dh,
                    DeliveryId = deliveryId,
                    StoreCode = (row.Cells["colStoreCode"].Value?.ToString() ?? "").Trim(),
                    TripReportNumber = (row.Cells["colTripReport"].Value?.ToString() ?? "").Trim(),
                    TotalCrates = int.TryParse((row.Cells["colCrates"].Value?.ToString() ?? "").Replace(",", "").Trim(), out int tc) && tc > 0 ? tc : 0,
                    SpecialTripId = gridItems.Columns.Contains("colSpecialTrip") && int.TryParse(row.Cells["colSpecialTrip"].Value?.ToString(), out int stid) && stid > 0 ? stid : 0
                    // Crew pay never goes on a statement: it is internal and stays in Crew Management.
                });
            }
            return list;
        }

        private void BtnSaveSoa_Click(object? sender, EventArgs e)
        {
            if (soaSaving) return;
            // The checklist must be all green (the button is disabled otherwise; this also covers Enter / shortcuts).
            gridItems.EndEdit();
            UpdateSoaGuide();
            if (soaChecklist != null && soaChecklist.Failed > 0)
            {
                MessageBox.Show(this.FindForm(), "This statement can't be saved yet:\n\n• " + string.Join("\n• ", soaChecklist.Checks.Where(c => !c.Passed).Select(c => c.Text)),
                    "Check the statement", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ShowSoaChecklist();
                return;
            }
            soaSaving = true;
            btnSaveSoa.Enabled = false;
            try
            {
                if (string.IsNullOrWhiteSpace(cbClient.Text))
                {
                    MissingInput.Show(cbClient, "Please select or enter the client company name.", FindForm(), goTo: FocusStep);
                    return;
                }
                if (string.IsNullOrWhiteSpace(txtPreparedBy.Text)) { MissingInput.Show(txtPreparedBy, "Please type who prepared this statement (Prepared by).", FindForm(), goTo: FocusStep); return; }
                if (!SoaPreparedByAllowed(txtPreparedBy.Text)) { MissingInput.Show(txtPreparedBy, "Prepared by must be a name: letters, spaces, period, hyphen or apostrophe (up to 100 characters).", FindForm(), goTo: FocusStep, isFilled: () => SoaPreparedByAllowed(txtPreparedBy.Text)); return; } // Nov 12

                if (gridItems.Rows.Count == 0)
                {
                    MissingInput.Show(gridItems, "Please add at least one trip or store line to the Statement of Account.", FindForm(), goTo: FocusStep);
                    return;
                }

                gridItems.EndEdit();
                if (dtpPeriodTo.Value.Date < dtpPeriodFrom.Value.Date)
                {
                    ShowStepFor(dtpPeriodFrom); MissingInput.Mark(dtpPeriodFrom, () => dtpPeriodTo.Value.Date >= dtpPeriodFrom.Value.Date); MessageBox.Show("The period's end date is before its start date.", "Check the dates", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    FocusStep(dtpPeriodFrom);
                    return;
                }
                // A statement creates (or updates) the client's invoice, so it must be for a real amount.
                if (numTotalSales.Value < 0 || numTotalAmountDue.Value <= 0)
                {
                    MessageBox.Show(numTotalSales.Value < 0
                        ? $"Total sales is negative (PHP {numTotalSales.Value:N2}). Check the amounts and deductions on the trip lines."
                        : "The total amount due is PHP 0.00. Enter the amount for each trip line before saving.\n\nSaving creates an invoice for the client, so it must be more than PHP 0.00.",
                        "Check amounts", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    FocusStep(gridItems);
                    return;
                }
                {
                    var profile = ClientProfileDetails(cbClient.Text);
                    string tin = new string((profile.Found ? profile.Tin : txtClientTin.Text).Where(char.IsDigit).ToArray());
                    if (!MJdatabase.IsIndividualClient(cbClient.Text) && tin.Length != 9 && tin.Length != 12)   // Nov 14: the TIN is required for Corporate clients only
                    {
                        MessageBox.Show(FindForm(), tin.Length == 0 ? "The client's TIN is required on a statement. It comes from the client's profile: add it in Master Data › Clients (edit the client), then pick the client again." : "The TIN should have 9 digits (or 12 with the branch code), e.g. 006-896-371-000.", "Client TIN required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        FocusStep(txtClientTin);
                        return;
                    }
                    var noDr = gridItems.Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow && DrList.Parse(r.Cells["colDr"].Value?.ToString()).Count == 0).Select(SoaLineLabel).ToList();
                    if (noDr.Count > 0)
                    {
                        MessageBox.Show(FindForm(), "A Delivery Receipt (DR) number is required on every trip line. Missing on:\n\n• " + string.Join("\n• ", noDr.Take(10)) + (noDr.Count > 10 ? $"\n• … and {noDr.Count - 10} more" : "") + "\n\nFill the DR numbers in the Trip Report (stores table), then Refresh lines from trip reports.", "DR number required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        FocusStep(gridItems);
                        return;
                    }
                    // Nov 10: a DR number is 4 to 8 digits.
                    var badDr = gridItems.Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow).SelectMany(r => DrList.Parse(r.Cells["colDr"].Value?.ToString())).Where(d => !System.Text.RegularExpressions.Regex.IsMatch(d, @"^\d{4,8}$")).Distinct().ToList();
                    if (badDr.Count > 0)
                    {
                        MessageBox.Show(FindForm(), "A DR number must be 4 to 8 digits (numbers only). Fix:\n\n• " + string.Join("\n• ", badDr.Take(10)), "DR number", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        FocusStep(gridItems);
                        return;
                    }
                }
                if (!CheckLinkedDispatchesBeforeSave()) return;
                if (!CheckSpecialTripsBeforeSave()) return;
                if (!CheckSalesInvoiceNoBeforeSave()) return;
                if (!CheckRepeatedDrsBeforeSave()) return;
                if (!IsLegacySoa()) RecalculateTaxes(manualOverride: false); // Nov 12: a statement saved under the old rule is re-worked by the new one on this save
                if (!IsLegacySoa() && !UseInvoiceTotals()) return; // Nov 6: the statement's total is its invoices' total
                SortTripsByDateStoreReceived();   // Nov 17: saved oldest to latest, Trip 1..n
                var items = CollectItemsFromGrid();
                string period =$"{Fmt.Date(dtpPeriodFrom.Value)} to {Fmt.Date(dtpPeriodTo.Value)}";

                StatementOfAccount soa = isEditingExisting && selectedSoa != null ? selectedSoa : new StatementOfAccount();
                soa.SoaNumber = string.IsNullOrWhiteSpace(txtSoaNumber.Text) ? MJdatabase.GenerateNextSoaNumber() : txtSoaNumber.Text.Trim();
                soa.ClientName = cbClient.Text.Trim();
                ApplyClientProfile(soa);
                soa.PeriodCovered = period;
                soa.IssueDate = dtpIssueDate.Value.Date;
                soa.DeliveryType = MJdatabase.SoaTypeOfLines(items.Select(i => i.DeliveryType));   // Dec 1: from the lines (REF, DRY or REF/DRY), never typed
                soa.TotalSalesVatInc = numTotalSales.Value;
                soa.VatAmount = numVat.Value;
                soa.NetOfVat = numNetOfVat.Value;
                soa.FuelSurchargeTotal = numFuelSurchargeTotal.Value;
                soa.WithholdingTax = numWithholdingTax.Value;
                soa.TotalAmount = numTotalAmountDue.Value;
                soa.SalesInvoiceNo = txtSalesInvoiceNo.Text.Trim();
                soa.PreparedBy = DailyRules.Tidy(txtPreparedBy.Text);
                soa.ReceivedBy1 = DailyRules.Tidy(txtReceivedBy1.Text);
                soa.ReceivedBy2 = DailyRules.Tidy(txtReceivedBy2.Text);
                if (!isEditingExisting) { soa.Status = PayStatus.Unpaid; soa.SoaType = CurrentSoaType; }
                soa.TripRemovalReason = "";
                if (isEditingExisting && soa.Id > 0 && !IsLegacySoa(soa.Id) && !AskWhyTripsRemoved(soa, items, out string removalReason)) return;
                else if (isEditingExisting) soa.TripRemovalReason = removalReasonCache;

                int savedId = MJdatabase.SaveStatementOfAccount(soa, items);
                soa.Id = savedId;
                try
                {
                    bool adjusted = SoaTotalsAdjusted(out var expectedDue, out var enteredDue);
                    MJdatabase.SaveAdjustmentReason("StatementsOfAccount", savedId, soa.SoaNumber, adjusted ? txtSoaAdjustReason.Text.Trim() : "", expectedDue, enteredDue);
                }
                catch (Exception ex) { ErrLog.Error("StatementOfAccountView.AdjustmentReason", ex); }
                selectedSoa = soa;

                string siNo = soa.SalesInvoiceNo.Trim();
                string siInv = siNo.StartsWith("SI", StringComparison.OrdinalIgnoreCase) ? siNo : $"SI-{siNo}";
                if (IsLegacySoa(savedId))
                {
                    QuietBox.Show(IsLegacySoa(savedId)
                            ? (siNo.Length > 0 ? $"Statement of Account #{soa.SoaNumber} is saved.\n\nService invoice {siInv} for PHP {soa.TotalAmount:N2} is linked to it (see Service Invoices)." : $"Statement of Account #{soa.SoaNumber} is saved.")
                            : $"Statement of Account #{soa.SoaNumber} is saved with its service invoice(s): {soa.SalesInvoiceNo}.\n\nCollect it in Collections with ONE receipt for PHP {soa.TotalAmount:N2}.",
                        "SOA saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadData();
                    SetFormVisibility(false);
                    PrintOfficialSoa(soa);
                }
                else
                {
                    LoadData();
                    SetFormVisibility(false);
                    // Nov 9 (statement first): straight on to the Service Invoice list, where each trip's invoice number is TYPED and its amount is locked to this statement.
                    // When every trip already has its invoice, straight on to the Collection Receipt as before.
                    bool needInvoices = MJdatabase.GetSoaTripsWithoutInvoice().ContainsKey(savedId);
                    int next = needInvoices
                        ? ChoiceDialog.Show(FindForm(), "SOA saved", $"Statement of Account {soa.SoaNumber} is saved",
                            $"{(soa.SoaType == SoaTypes.Special ? "Special Trips SOA" : "Normal Operations SOA")} for {soa.ClientName}.\n\nTotal amount due: PHP {soa.TotalAmount:N2}.\n\nNext: Service Invoice. Type each trip's invoice number; the amount is taken from this statement and can't be changed.",
                            "➜  Issue Invoice", "🖨  Print SOA", "Close")
                        : ChoiceDialog.Show(FindForm(), "SOA saved", $"Statement of Account {soa.SoaNumber} is saved",
                            $"{(soa.SoaType == SoaTypes.Special ? "Special Trips SOA" : "Normal Operations SOA")} for {soa.ClientName} with service invoice(s) {soa.SalesInvoiceNo}.\n\nTotal amount due: PHP {soa.TotalAmount:N2}. It is collected with ONE receipt for the full amount.",
                            "➜  Proceed to Collection Receipt", "🖨  Print SOA", "Close");
                    if (next == 0) { if (needInvoices) FinanceHubView.Of(this)?.InvoiceStatement(savedId); else FinanceHubView.Of(this)?.ProceedToCollection(savedId); }
                    else if (next == 1) PrintOfficialSoa(soa);
                }
            }
            catch (Exception ex)
            { ErrLog.Error("StatementOfAccountView", ex); 
                MessageBox.Show($"Failed to save Statement of Account: {ex.Message}", "Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                soaSaving = false;
                if (pnlForm.Visible) UpdateSoaGuide(); else btnSaveSoa.Enabled = true;
            }
        }
        /// <summary>
        /// The invoice is made from the sales invoice no. Blank: ask before saving without an invoice.
        /// Already used by another statement's invoice: block, so that invoice is not moved onto this statement.
        /// </summary>
        private bool CheckSalesInvoiceNoBeforeSave()
        {
            if (!IsLegacySoa()) return true; // Nov 6: the statement uses its trips' service invoices (typed in Billing)
            string raw = txtSalesInvoiceNo.Text.Trim();
            if (raw.Length == 0)
            {
                var ans = MessageBox.Show("The sales invoice no. (SI no.) is blank.\n\nThe statement can be saved, but no billing invoice is created until you add the SI no. (Edit statement), so it can't be collected yet.\n\nSave without an invoice?",
                    "No sales invoice no.", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (ans != DialogResult.Yes) { try { txtSalesInvoiceNo.Focus(); } catch { } return false; }
                return true;
            }
            string invNum = raw.StartsWith("SI", StringComparison.OrdinalIgnoreCase) ? raw : $"SI-{raw}";
            int selfId = isEditingExisting && selectedSoa != null ? selectedSoa.Id : 0;
            try
            {
                // Nov 12: the same SI check the invoice screen uses (format, length, never used before), so this screen never saves a number that screen would refuse
                var siWhy = SoaSiNumberProblem(invNum, selfId);
                if (siWhy != null)
                {
                    MessageBox.Show(siWhy, "Sales invoice no.", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    try { txtSalesInvoiceNo.Focus(); txtSalesInvoiceNo.SelectAll(); } catch { }
                    return false;
                }
                var clash = MJdatabase.GetInvoices().FirstOrDefault(i => i.InvoiceNumber.Equals(invNum, StringComparison.OrdinalIgnoreCase) && (selfId == 0 || i.SoaId != selfId));
                if (clash != null)
                {
                    string owner = clash.SoaId > 0 ? (MJdatabase.GetStatementsOfAccount().FirstOrDefault(x => x.Id == clash.SoaId)?.SoaNumber ?? "another statement") : "another record";
                    MessageBox.Show($"Sales invoice no. {raw} is already used by invoice {clash.InvoiceNumber} ({clash.ClientName}, {owner}, {clash.Status}).\n\nEach statement needs its own SI no. Check the number on the printed sales invoice.",
                        "SI no. already used", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    try { txtSalesInvoiceNo.Focus(); txtSalesInvoiceNo.SelectAll(); } catch { }
                    return false;
                }
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
            return true;
        }
        /// <summary>Nov 12: a name for "Prepared by": a name already saved on this statement is never refused.</summary>
        private bool SoaPreparedByAllowed(string? text)
        {
            string t = DailyRules.Tidy(text);
            if (isEditingExisting && selectedSoa != null && string.Equals(DailyRules.Tidy(selectedSoa.PreparedBy), t, StringComparison.Ordinal)) return true;
            return DailyRules.SignOffNameOk(t);
        }
        /// <summary>Nov 12: why this SI number can't be saved on a statement (the invoice screen's own check), or null. The statement's own invoice doesn't count as a repeat.</summary>
        internal static string? SoaSiNumberProblem(string invNum, int soaId)
        {
            int own = 0;
            if (soaId > 0) { try { own = MJdatabase.GetInvoices().FirstOrDefault(i => i.SoaId == soaId && i.InvoiceNumber.Equals(invNum, StringComparison.OrdinalIgnoreCase))?.Id ?? 0; } catch (Exception ex) { ErrLog.Swallowed(ex); } }
            return MJdatabase.CheckSiNumber(invNum, own);
        }
        private int CurrentSoaId => isEditingExisting && selectedSoa != null ? selectedSoa.Id : 0;
        /// <summary>
        /// True for a SAVED statement whose figures follow the old rule (before Nov 12: fuel outside the VAT). It shows its seven old lines and keeps its saved amounts.
        /// Decided from the figures in the boxes (the same test as the print), never from whether the statement has its own invoice.
        /// </summary>
        private bool SoaShowsOldRule() => selectedSoa != null && selectedSoa.Id > 0 && SoaTotals.IsOldRule(numTotalSales.Value, numVat.Value, numNetOfVat.Value, numFuelSurchargeTotal.Value, numWithholdingTax.Value, numTotalAmountDue.Value);
        private static string SoaLineLabel(DataGridViewRow r) => $"trip {r.Cells["colTripNo"].Value} {(r.Cells["colDest"].Value?.ToString() ?? "").Trim()}".Trim();
        /// <summary>
        /// A DR number can be billed only once. DRs just entered on <paramref name="row"/> that are already on another
        /// line of this statement, or on another (not cancelled) statement, are taken out again and the person is told where.
        /// </summary>
        private void RejectDuplicateSoaDrs(DataGridViewRow row)
        {
            if (gridItems == null || row == null || row.Index < 0 || row.DataGridView != gridItems) return;
            var drs = DrList.Parse(row.Cells["colDr"].Value?.ToString());
            if (drs.Count == 0) return;
            var here = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataGridViewRow other in gridItems.Rows)
            {
                if (other.IsNewRow || other == row) continue;
                foreach (var dr in DrList.Parse(other.Cells["colDr"].Value?.ToString()))
                    if (!here.ContainsKey(dr)) here[dr] = SoaLineLabel(other);
            }
            var billed = MJdatabase.FindDrOwnersOnOtherStatements(CurrentSoaId, drs.Where(d => !here.ContainsKey(d)));
            var keep = new List<string>();
            var refused = new List<string>();
            foreach (var dr in drs)
            {
                if (here.TryGetValue(dr, out var line)) refused.Add($"{dr} is already on {line} of this statement");
                else if (billed.TryGetValue(dr, out var soa)) refused.Add($"{dr} is already billed on {soa}");
                else keep.Add(dr);
            }
            if (refused.Count == 0) return;
            bool was = isBindingForm;
            isBindingForm = true;
            try { row.Cells["colDr"].Value = DrList.Join(keep); }
            finally { isBindingForm = was; }
            MessageBox.Show(this.FindForm(), $"A DR number can only be billed once, so {(refused.Count == 1 ? "this one was" : "these were")} not added:\n\n"
                + string.Join("\n", refused.Take(10).Select(x => "• " + x)) + (refused.Count > 10 ? $"\n• … and {refused.Count - 10} more" : ""),
                "DR number already used", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        /// <summary>
        /// Before saving: DR numbers must not repeat, neither on two lines of this statement nor on another (not cancelled)
        /// statement. The save stops until they are corrected (no "save anyway").
        /// </summary>
        private bool CheckRepeatedDrsBeforeSave()
        {
            var where = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (DataGridViewRow row in gridItems.Rows)
            {
                if (row.IsNewRow) continue;
                foreach (var dr in DrList.Parse(row.Cells["colDr"].Value?.ToString()))
                {
                    if (!where.TryGetValue(dr, out var l)) where[dr] = l = new List<string>();
                    l.Add(SoaLineLabel(row));
                }
            }
            var dups = where.Where(k => k.Value.Count > 1).Select(k => $"{k.Key} is on {string.Join(" and ", k.Value)}").ToList();
            var billed = MJdatabase.FindDrOwnersOnOtherStatements(CurrentSoaId, where.Keys).Select(kv => $"{kv.Key} is already billed on {kv.Value}").ToList();
            if (dups.Count == 0 && billed.Count == 0) return true;
            string L(List<string> l) => string.Join("\n", l.Take(8).Select(x => "• " + x)) + (l.Count > 8 ? $"\n• … and {l.Count - 8} more" : "");
            MessageBox.Show((dups.Count > 0 ? $"The same DR number is on more than one line:\n{L(dups)}\n\n" : "")
                + (billed.Count > 0 ? $"These DR numbers are already on another statement:\n{L(billed)}\n\n" : "")
                + "A DR number can only be billed once. Correct the DR numbers, then save again.",
                "DR numbers repeated", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        private void BtnDeleteSoa_Click(object? sender, EventArgs e)
        {
            if (selectedSoa == null || (pnlForm.Visible && !isEditingExisting))
            {
                MessageBox.Show("Please select a Statement of Account to cancel.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            CancelStatement(selectedSoa);
        }

        /// <summary>
        /// Cancels a statement: asks why, says what happens (its service invoices return to "Ready for a statement"), and keeps the reason.
        /// A paid statement can't be cancelled until its collection receipt is voided (offers to open Collections).
        /// </summary>
        private string removalReasonCache = "";

        /// <summary>
        /// Saving a SAVED statement whose lines no longer include a trip that had a service invoice: say what happens, ask why, and refuse to
        /// leave the statement with no trips (cancel it instead). Returns false = don't save.
        /// </summary>
        private bool AskWhyTripsRemoved(StatementOfAccount soa, List<StatementOfAccountItem> items, out string reason)
        {
            reason = ""; removalReasonCache = "";
            try
            {
                var keep = new HashSet<(int, int)>(items.Where(i => i.DeliveryId > 0 || i.SpecialTripId > 0).Select(i => (i.DeliveryId > 0 ? i.DeliveryId : 0, i.DeliveryId > 0 ? 0 : i.SpecialTripId)));
                var onSoa = MJdatabase.GetTripInvoices().Where(i => i.SoaId == soa.Id && (i.DeliveryId > 0 || i.SpecialTripId > 0)).ToList();
                var dropped = onSoa.Where(i => !keep.Contains((i.DeliveryId > 0 ? i.DeliveryId : 0, i.DeliveryId > 0 ? 0 : i.SpecialTripId))).ToList();
                if (dropped.Count == 0) return true;
                if (keep.Count == 0) { QuietBox.Show("A statement needs at least one trip. To drop them all, cancel the statement instead.", "Take trips off", MessageBoxButtons.OK, MessageBoxIcon.Information); return false; }
                var stay = onSoa.Except(dropped).ToList();
                // Which of the invoices that stay were already printed or sent (the statement's own print counts for all of its invoices), with their new net.
                var issuedLines = new List<string>();
                if (stay.Count > 0)
                {
                    var tt = SoaTotals.From(stay.Sum(i => i.Freight), stay.Sum(i => i.Fuel));
                    var sh = SoaTotals.Share(tt.Withholding, stay.Select(i => i.Freight + i.Fuel).ToArray());
                    for (int k = 0; k < stay.Count; k++)
                    {
                        var inv = stay[k];
                        var was = MJdatabase.GetIssuedInfo(MJdatabase.DocInvoice, inv.Id);
                        decimal newNet = inv.Gross - sh[k];
                        if (was != null && Math.Abs(was.Amount - newNet) > 0.004m)
                            issuedLines.Add($"SI {inv.Number} was {was.Kind.ToLowerInvariant()} on {Fmt.Short(was.At)} at PHP {was.Amount:N2}; its new net is PHP {newNet:N2}");
                    }
                }
                string msg = $"You are taking {dropped.Count} trip(s) off {soa.SoaNumber}:\n\n• " + string.Join("\n• ", dropped.Take(10).Select(i => $"SI {i.Number} (PHP {i.Gross:N2})"))
                    + "\n\nEach goes back to a lone unpaid invoice with the amount it had before the statement, and its trip report returns to the statement queue."
                    + (stay.Count > 0 ? $"\n\nThe 2% withholding is shared out again, so the net amount of the {stay.Count} invoice(s) that stay changes too." : "")
                    + (issuedLines.Count > 0 ? "\n\nAlready printed or sent, so reprint and resend:\n• " + string.Join("\n• ", issuedLines.Take(8)) : "")
                    + "\n\nWhy are they taken off?";
                if (!AskReason("Take trips off the statement", msg, out reason)) return false;
                removalReasonCache = reason;
                return true;
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); return true; }
        }

        private bool AskReason(string title, string message, out string reason)
        {
            reason = "";
            using var f = new Form { Text = title, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, ClientSize = new Size(Dpi(560), Dpi(380)), BackColor = AppTheme.Surface };
            var lbl = new Label { Dock = DockStyle.Top, Height = Dpi(250), Padding = new Padding(Dpi(16), Dpi(14), Dpi(16), 0), Text = message, Font = new Font("Segoe UI", 9.5F), ForeColor = AppTheme.TextPrimary };
            var tb = new TextBox { Dock = DockStyle.Top, Multiline = true, Height = Dpi(56), Font = new Font("Segoe UI", 10F), Margin = new Padding(Dpi(16)) };
            var host = new Panel { Dock = DockStyle.Top, Height = Dpi(70), Padding = new Padding(Dpi(16), Dpi(6), Dpi(16), Dpi(6)) };
            host.Controls.Add(tb);
            var ok = new Button { Text = "Take them off and save", DialogResult = DialogResult.None, Width = Dpi(200), Height = Dpi(36), Dock = DockStyle.Right };
            var no = new Button { Text = "Keep the trips", DialogResult = DialogResult.Cancel, Width = Dpi(140), Height = Dpi(36), Dock = DockStyle.Right };
            var bar = new Panel { Dock = DockStyle.Bottom, Height = Dpi(52), Padding = new Padding(Dpi(16), Dpi(8), Dpi(16), Dpi(8)) };
            bar.Controls.Add(ok); bar.Controls.Add(new Panel { Dock = DockStyle.Right, Width = Dpi(8) }); bar.Controls.Add(no);
            ok.Click += (s, e) =>
            {
                if (tb.Text.Trim().Length < MJdatabase.MinCancelReasonLength) { MessageBox.Show(f, $"Write why (at least {MJdatabase.MinCancelReasonLength} characters).", title, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                f.DialogResult = DialogResult.OK;
            };
            f.Controls.Add(bar); f.Controls.Add(host); f.Controls.Add(lbl);
            f.CancelButton = no;
            if (f.ShowDialog(FindForm()) != DialogResult.OK) return false;
            reason = tb.Text.Trim();
            return true;
        }

        private void CancelStatement(StatementOfAccount soa)
        {
            string why = MJdatabase.WhySoaCannotBeCancelled(soa);
            if (why.Length > 0)
            {
                if (MJdatabase.LiveReceiptCountForSoa(soa.Id) > 0)
                {
                    var go = MessageBox.Show(FindForm(), why + "\n\nOpen Finance History now?", "Cancel statement", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                    if (go == DialogResult.Yes) FinanceHubView.Of(this)?.ShowCompleted(soa.SoaNumber);
                }
                else QuietBox.Show(why, "Cancel statement", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int invoices = 0;
            try { invoices = MJdatabase.GetTripInvoices().Count(i => i.SoaId == soa.Id && i.Kind.Length > 0); } catch (Exception ex) { ErrLog.Swallowed(ex); }
            if (!Forms.CancelStatementDialog.Prompt(FindForm(), soa.SoaNumber, soa.ClientName, invoices, soa.TotalAmount, out string reason)) return;
            try
            {
                MJdatabase.CancelStatementOfAccount(soa.Id, reason);
                ToastHelper.ShowToast(this, MJdatabase.LastDeleteSummary, ToastType.Info);
                ClearForm();
                LoadData();
                SetFormVisibility(false);
            }
            catch (Exception ex)
            {
                ErrLog.Error("StatementOfAccountView", ex);
                MessageBox.Show($"The statement could not be cancelled: {ex.Message}", "Cancel statement", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void PrintSelectedSoa()
        {
            if (selectedSoa == null && gridSoa.SelectedRows.Count > 0 && gridSoa.SelectedRows[0].DataBoundItem is StatementOfAccount item)
            {
                selectedSoa = item;
            }

            if (selectedSoa != null)
            {
                PrintOfficialSoa(selectedSoa);
            }
            else
            {
                QuietBox.Show("Please select a Statement of Account from the table to print.", "Select SOA", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void PrintCurrentDraftSoa()
        {
            SortTripsByDateStoreReceived();   // Nov 17: printed oldest to latest
            var items = CollectItemsFromGrid();
            var soa = new StatementOfAccount
            {
                SoaNumber = string.IsNullOrWhiteSpace(txtSoaNumber.Text) ? "SOA-DRAFT" : txtSoaNumber.Text.Trim(),
                ClientName = cbClient.Text.Trim(),
                ClientAddress = txtClientAddress.Text.Trim(),
                ClientTin = txtClientTin.Text.Trim(),
                PeriodCovered = $"{Fmt.Date(dtpPeriodFrom.Value)} to {Fmt.Date(dtpPeriodTo.Value)}",
                IssueDate = dtpIssueDate.Value.Date,
                DeliveryType = MJdatabase.SoaTypeOfLines(items.Select(i => i.DeliveryType)),
                TotalSalesVatInc = numTotalSales.Value,
                VatAmount = numVat.Value,
                NetOfVat = numNetOfVat.Value,
                FuelSurchargeTotal = numFuelSurchargeTotal.Value,
                WithholdingTax = numWithholdingTax.Value,
                TotalAmount = numTotalAmountDue.Value,
                SalesInvoiceNo = txtSalesInvoiceNo.Text.Trim(),
                PreparedBy = txtPreparedBy.Text.Trim(),
                ReceivedBy1 = txtReceivedBy1.Text.Trim(),
                ReceivedBy2 = txtReceivedBy2.Text.Trim()
            };
            PrintHelper.PrintOfficialStatementOfAccount(soa, items);
        }

        private void PrintOfficialSoa(StatementOfAccount soa)
        {
            var items = MJdatabase.GetStatementOfAccountItems(soa.Id);
            PrintHelper.PrintOfficialStatementOfAccount(soa, items);
            MJdatabase.LogStatementIssued(soa.Id, soa.SoaNumber, soa.TotalAmount, "Printed"); // so a later change can warn that the client's copy is out of date
        }

        private void OpenLinkedInvoice()
        {
            if (selectedSoa == null && gridSoa.SelectedRows.Count > 0 && gridSoa.SelectedRows[0].DataBoundItem is StatementOfAccount item)
            {
                selectedSoa = item;
            }

            if (selectedSoa != null && !string.IsNullOrWhiteSpace(selectedSoa.SalesInvoiceNo))
            {
                for (Control? p = this.Parent; p != null; p = p.Parent)
                {
                    if (p is FinanceHubView hub)
                    {
                        hub.ShowInvoices(selectedSoa.SalesInvoiceNo);
                        return;
                    }
                }
                QuietBox.Show($"This Statement of Account is linked to Service Invoice #{selectedSoa.SalesInvoiceNo}.\nPlease open the Service Invoices tab to view it.", "Linked Invoice", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                QuietBox.Show("Please select an issued Statement of Account with a linked Sales Invoice.", "Select SOA", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { MJdatabase.ClientsChanged -= OnClientsChanged; DarkModeKit.StopAutoComplete(this); }
            DarkModeKit.RunWithoutFalseCrossThreadCheck(() => base.Dispose(disposing), nameof(StatementOfAccountView));
        }
    }
}
