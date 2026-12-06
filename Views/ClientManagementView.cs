using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views
{
    /// <summary>
    /// Clients: a full-width list of client companies, and a full-page client profile (same tab, back button at the
    /// top left) with the company details, its stores, its trips and its billing.
    /// </summary>
    public class ClientManagementView : UserControl, IRefreshable
    {
        private const int FormContentMaxWidth = 1100;
        private int Dpi(int v) => (int)Math.Round(v * DeviceDpi / 96f);
        // ------------------------------------------------------------------ State
        private List<ClientCompany> allClients = new List<ClientCompany>();
        private List<ClientRow> allRows = new List<ClientRow>();
        private ClientCompany? selectedClient = null;
        private List<ClientStore> currentStores = new List<ClientStore>();
        private bool isBinding = false;

        private bool isDirty = false;
        private bool isNewClient = false;
        // ------------------------------------------------------------------ List page
        private Panel pnlListPage = null!;
        private TextBox txtSearchClient = null!;
        private Button btnCustomizeList = null!;
        private Button btnAddClient = null!;
        private Label lblListCount = null!;
        private DataGridView gridClients = null!;

        private ChoiceChip cbStatusFilter = null!;
        private ChoiceChip cbInactiveAfter = null!;
        private const string InactiveAfterKey = "Clients.InactiveAfterDays";
        private int InactiveAfterDays => cbInactiveAfter?.SelectedIndex == 1 ? 180 : 90;
        // ------------------------------------------------------------------ Profile page
        private Panel pnlProfilePage = null!;
        private Panel pnlProfileHeader = null!;
        private Button btnBack = null!;
        private Label lblProfileTitle = null!;
        private Panel pnlProfileBody = null!;
        private Panel pnlProfileActions = null!;
        private TextBox txtClientName = null!;
        private TextBox txtClientTin = null!;
        private TextBox txtClientAddress = null!;
        private TextBox txtContactPerson = null!, txtAccountant1 = null!, txtAccountant2 = null!;
        private TextBox txtContactNumber = null!;
        private TextBox txtEmail = null!;
        private ComboBox cbClientType = null!;
        private Panel fldName = null!, fldTin = null!, fldEmail = null!, fldContact = null!, fldPhone = null!, fldAddress = null!, fldAcc1 = null!, fldAcc2 = null!;
        private bool IsIndividualType => string.Equals(cbClientType?.SelectedItem?.ToString(), ClientTypes.Individual, StringComparison.OrdinalIgnoreCase);
        private Button btnSave = null!;
        private Button btnDelete = null!;
        private Label lblSaveState = null!;
        private Panel pnlStoresCard = null!;
        private Label lblStoresTitle = null!;
        private Label lblStoresHint = null!;
        private Button btnAddBranch = null!;
        private Button btnCustomizeTable = null!;
        private Panel pnlBranchesHost = null!;
        private DataGridView gridBranches = null!;
        private ClientStoresRoutesPanel? storesRoutes;

        private Panel pnlTripsCard = null!;
        private FlowLayoutPanel flowTripTiles = null!;
        private DataGridView gridTrips = null!;
        private Panel pnlTripsHost = null!;
        private Panel pnlBillingCard = null!;
        private FlowLayoutPanel flowBillingTiles = null!;
        private DataGridView gridInvoices = null!;
        private Panel pnlInvoicesHost = null!;
        private readonly ToolTip tips = new ToolTip { InitialDelay = 400, ShowAlways = true };
        // ------------------------------------------------------------------ Table layouts
        private const string ClientsListKey = "Clients.List";
        private const string StoresKey = "Clients.Stores";
        private List<GridColumnPref> clientListDefaults = new List<GridColumnPref>();
        private List<GridColumnPref> clientListPrefs = new List<GridColumnPref>();
        private List<GridColumnPref> storeDefaults = new List<GridColumnPref>();
        private List<GridColumnPref> storePrefs = new List<GridColumnPref>();
        private Panel pnlCustomFields = null!;
        private readonly Dictionary<string, TextBox> customFieldBoxes = new Dictionary<string, TextBox>();
        private sealed class ClientRow
        {
            public ClientCompany Client { get; init; } = new ClientCompany();
            public string CompanyName => Client.CompanyName;
            public string TIN => string.IsNullOrWhiteSpace(Client.TIN) ? "—" : Client.TIN;
            public string Address => string.IsNullOrWhiteSpace(Client.Address) ? "—" : Client.Address;
            public string Contact { get; init; } = "";
            public int Stores { get; init; }
            public int CompletedTrips { get; init; }
            public string LastTrip { get; init; } = "—";
            public string Unpaid { get; init; } = "—";
            /// <summary>Active, or Inactive (deactivated, or no activity within the inactivity window).</summary>
            public string Status { get; init; } = "Active";
            public string StatusNote { get; init; } = "";
            public bool IsInactive => Status == "Inactive";
        }
        public ClientManagementView()
        {
            InitializeCustomComponent();
            InitializeTableLayouts();
            LoadClients();
            UIThemeHelper.ApplyTheme(this);
            StyleAfterTheme();
            ShowProfile(false);
        }

        public void RefreshData()
        {
            if (pnlProfilePage.Visible && isDirty) return; // don't overwrite unsaved edits
            LoadClients();
            if (pnlProfilePage.Visible && selectedClient != null && !isNewClient)
            {
                var fresh = allClients.FirstOrDefault(c => c.Id == selectedClient.Id) ?? selectedClient;
                BindClient(fresh);
            }
        }
        /// <summary>Opens a client's profile by name (used by the order forms' "Open client" link).</summary>
        public void OpenClientByName(string companyName, string? backLabel = null, Action? goBack = null)
        {
            if (pnlProfilePage.Visible && !CanLeaveWithoutLosing()) return;
            LoadClients();
            var c = allClients.FirstOrDefault(x => string.Equals(x.CompanyName.Trim(), (companyName ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (c == null) return;
            OpenClient(c);
            SetReturn(backLabel, goBack);
        }
        // Where the back button goes when the profile was opened from another screen (e.g. the order form).
        private Action? returnBack;
        private void SetReturn(string? label, Action? goBack)
        {
            returnBack = goBack;
            btnBack.Text = goBack != null && !string.IsNullOrWhiteSpace(label) ? "←  Back to " + label : "←  Back to clients";
            btnBack.AutoSize = true; btnBack.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnBack.MinimumSize = new Size(Dpi(170), btnBack.Height);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (pnlProfilePage.Visible)
            {
                if (keyData == Keys.Escape) { TryLeaveProfile(); return true; }
                if (keyData == (Keys.Control | Keys.S)) { SaveClient(); return true; }
            }
            else if (keyData == Keys.Enter && gridClients.Focused && gridClients.CurrentRow?.DataBoundItem is ClientRow row)
            {
                OpenClient(row.Client);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        // ------------------------------------------------------------------ Building blocks
        private Button MakeButton(string text, string role, int width = 0)
        {
            var b = new Button
            {
                Text = text,
                Height = Dpi(36),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold"),
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                Margin = new Padding(0)
            };
            if (width > 0) b.Width = width;
            else { b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink; b.Padding = new Padding(Dpi(12), 0, Dpi(12), 0); b.MinimumSize = new Size(0, Dpi(36)); }
            b.FlatAppearance.BorderSize = 0;
            UIThemeHelper.SetButtonRole(b, role);
            return b;
        }
        private DataGridView MakeGrid(bool readOnly)
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = AppTheme.Surface,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = readOnly,
                SelectionMode = readOnly ? DataGridViewSelectionMode.FullRowSelect : DataGridViewSelectionMode.CellSelect,
                MultiSelect = false,
                AutoGenerateColumns = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = Dpi(38),
                Font = new Font("Segoe UI", 9.5F),
                EnableHeadersVisualStyles = false
            };
            g.RowTemplate.Height = Dpi(36);
            return g;
        }
        private static DataGridViewTextBoxColumn TextCol(string prop, string header, int weight, int min, bool right = false) => new DataGridViewTextBoxColumn
        {
            DataPropertyName = prop,
            Name = prop,
            HeaderText = header,
            FillWeight = weight,
            MinimumWidth = min,
            DefaultCellStyle = right ? new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } : new DataGridViewCellStyle()
        };
        private Panel CreateSectionSpacer() => new Panel { Dock = DockStyle.Top, Height = Dpi(16), BackColor = AppTheme.Canvas };
        private Panel CreateSectionCard(int step, string title, string subtitle, params Control?[] contentTopToBottom)
            => CreateSectionCard(step, () => title, () => subtitle, contentTopToBottom);
        /// <summary>Nov 19: title and subtitle are read each time the header paints, so they can follow a Settings switch.</summary>
        private Panel CreateSectionCard(int step, Func<string> titleOf, Func<string> subtitleOf, params Control?[] contentTopToBottom)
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
                    TextRenderer.DrawText(g, titleOf(), tf, new Point(d + Dpi(12), 0), AppTheme.TextPrimary, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                using (var sf = new Font("Segoe UI", 9F))
                    TextRenderer.DrawText(g, subtitleOf(), sf, new Rectangle(d + Dpi(12), Dpi(24), header.Width - d - Dpi(12), Dpi(22)), AppTheme.TextMuted, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                using var pen = new Pen(AppTheme.Border);
                g.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };
            header.Resize += (s, e) => header.Invalidate();
            card.Controls.Add(new Panel { Dock = DockStyle.Top, Height = Dpi(10), BackColor = AppTheme.Surface });
            card.Controls.Add(header);
            return card;
        }
        private Panel Field(string label, Control input, int inputHeight = 0)
        {
            var pnl = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Surface, Margin = new Padding(0, 0, Dpi(16), 0) };
            var lbl = new Label { Text = label, Dock = DockStyle.Top, Height = Dpi(24), Font = new Font("Segoe UI Semibold", 9F), ForeColor = AppTheme.TextSecondary, TextAlign = ContentAlignment.BottomLeft };
            input.Dock = DockStyle.Top;
            if (inputHeight > 0) input.Height = inputHeight;
            pnl.Controls.Add(input);
            pnl.Controls.Add(new Panel { Dock = DockStyle.Top, Height = Dpi(4), BackColor = AppTheme.Surface });
            pnl.Controls.Add(lbl);
            return pnl;
        }
        private Panel Tile(string caption, string value, string sub, Color? valueColor = null)
        {
            var p = new Panel { Width = Dpi(196), Height = Dpi(82), BackColor = AppTheme.Surface, Margin = new Padding(0, 0, Dpi(12), Dpi(12)) };
            p.Paint += (s, e) =>
            {
                var g = e.Graphics;
                Gfx.HighQuality(g);
                using (var path = Gfx.RoundedRect(new Rectangle(0, 0, p.Width - 1, p.Height - 1), Dpi(8)))
                using (var b = new SolidBrush(AppTheme.SurfaceAlt))
                using (var pen = new Pen(AppTheme.Border))
                {
                    g.FillPath(b, path);
                    g.DrawPath(pen, path);
                }
                int x = Dpi(14);
                var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
                using var f1 = new Font("Segoe UI", 8.75F);
                using var f2 = new Font("Segoe UI Semibold", 14F);
                using var f3 = new Font("Segoe UI", 8.5F);
                TextRenderer.DrawText(g, caption, f1, new Rectangle(x, Dpi(9), p.Width - 2 * x, Dpi(18)), AppTheme.TextMuted, flags);
                TextRenderer.DrawText(g, value, f2, new Rectangle(x, Dpi(26), p.Width - 2 * x, Dpi(28)), valueColor ?? AppTheme.TextPrimary, flags);
                TextRenderer.DrawText(g, sub, f3, new Rectangle(x, Dpi(56), p.Width - 2 * x, Dpi(18)), AppTheme.TextMuted, flags);
            };
            tips.SetToolTip(p, $"{caption}: {value}  {sub}");
            return p;
        }
        // ------------------------------------------------------------------ Layout
        private void InitializeCustomComponent()
        {
            Dock = DockStyle.Fill;
            BackColor = AppTheme.Canvas;
            Font = new Font("Segoe UI", 9F);
            BuildListPage();
            BuildProfilePage();
            Controls.Add(pnlListPage);
            Controls.Add(pnlProfilePage);
        }
        private void BuildListPage()
        {
            pnlListPage = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Canvas, Padding = new Padding(Dpi(12)) };
            var card = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Surface, Padding = new Padding(Dpi(20), Dpi(16), Dpi(20), Dpi(16)) };
            card.Paint += (s, e) => { using var pen = new Pen(AppTheme.Border); e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1); };
            card.Resize += (s, e) => card.Invalidate();
            // Two rows: title and count with the main buttons, then search and filters underneath (nothing gets squeezed or cut off).
            var header = new TableLayoutPanel { Dock = DockStyle.Top, Height = Dpi(52) + Dpi(50), ColumnCount = 3, RowCount = 2, BackColor = AppTheme.Surface };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi(52)));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi(50)));
            var titleStack = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Surface };
            var lblTitle = new Label { Text = "Clients", Dock = DockStyle.Top, Height = Dpi(28), Font = new Font("Segoe UI Semibold", 14F), ForeColor = AppTheme.TextPrimary };
            lblListCount = new Label { Text = "", Dock = DockStyle.Top, Height = Dpi(20), Font = new Font("Segoe UI", 9F), ForeColor = AppTheme.TextMuted };
            titleStack.Controls.Add(lblListCount);
            titleStack.Controls.Add(lblTitle);
            txtSearchClient = new TextBox
            {
                Width = Dpi(320),
                Font = new Font("Segoe UI", 10F),
                PlaceholderText = "Search name, TIN, address or contact…",
                Margin = new Padding(0, Dpi(12), Dpi(12), 0)
            };

            txtSearchClient.TextChanged += (s, e) => FilterClients();
            // The same filter buttons as the other list pages (Dispatch, Order History) instead of plain drop-downs.
            cbStatusFilter = new ChoiceChip("Status", new[] { "All statuses", "Active", "Inactive" }) { Margin = new Padding(0, Dpi(6), Dpi(8), 0) };
            cbStatusFilter.SelectionChanged += (s, e) => FilterClients();
            tips.SetToolTip(cbStatusFilter, "Show all clients, only active ones, or only inactive ones. With All statuses, inactive clients are listed last.");
            cbInactiveAfter = new ChoiceChip("Inactive after", new[] { "90 days", "180 days" }) { Margin = new Padding(0, Dpi(6), Dpi(12), 0) };
            cbInactiveAfter.SetQuietly(MJdatabase.GetSystemSetting(InactiveAfterKey, "90") == "180" ? 1 : 0);
            cbInactiveAfter.SelectionChanged += (s, e) =>
            {
                try { MJdatabase.SetSystemSetting(InactiveAfterKey, InactiveAfterDays.ToString(), "Days without orders or invoices before a client counts as inactive"); } catch (System.Exception swx1) { ErrLog.Swallowed(swx1); }
                LoadClients();
            };
            tips.SetToolTip(cbInactiveAfter, "A client with no dispatch, loading order or invoice in this many days is shown as Inactive. Archived clients are listed under Master Data → Archive.");
            btnAddClient = MakeButton("＋  New client", "primary");
            btnAddClient.Margin = new Padding(0, Dpi(8), 0, 0);
            btnAddClient.Click += (s, e) => OpenNewClient();
            btnCustomizeList = MakeButton("⚙  Customize table", "secondary");
            btnCustomizeList.Margin = new Padding(0, Dpi(8), Dpi(8), 0);
            btnCustomizeList.Click += (s, e) => CustomizeClientList();
            tips.SetToolTip(btnCustomizeList, "Choose, rename, reorder and resize the columns, or add your own (e.g. Region, Payment terms)");
            var flowFilters = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = AppTheme.Surface, Margin = new Padding(0) };
            flowFilters.Controls.Add(txtSearchClient);
            flowFilters.Controls.Add(cbStatusFilter);
            flowFilters.Controls.Add(cbInactiveAfter);
            header.Controls.Add(titleStack, 0, 0);
            header.Controls.Add(btnCustomizeList, 1, 0);
            header.Controls.Add(btnAddClient, 2, 0);
            header.Controls.Add(flowFilters, 0, 1);
            header.SetColumnSpan(flowFilters, 3);
            var gap = new Panel { Dock = DockStyle.Top, Height = Dpi(12), BackColor = AppTheme.Surface };
            gridClients = MakeGrid(readOnly: true);
            gridClients.Columns.Add(TextCol("CompanyName", "Company", 170, Dpi(160)));
            gridClients.Columns.Add(TextCol("Status", "Status", 70, Dpi(90)));
            gridClients.Columns.Add(TextCol("TIN", "TIN", 90, Dpi(100)));
            gridClients.Columns.Add(TextCol("Address", "Address", 160, Dpi(120)));
            gridClients.Columns.Add(TextCol("Contact", "Contact", 130, Dpi(110)));
            gridClients.Columns.Add(TextCol("Stores", "Stores", 55, Dpi(60), right: true));
            gridClients.Columns.Add(TextCol("CompletedTrips", "Trips", 80, Dpi(90), right: true));
            gridClients.Columns.Add(TextCol("LastTrip", "Last trip", 80, Dpi(90)));
            gridClients.Columns.Add(TextCol("Unpaid", "Unpaid amount", 90, Dpi(100), right: true));
            gridClients.Columns["CompanyName"]!.DefaultCellStyle.Font = new Font("Segoe UI Semibold", 9.5F);
            gridClients.Cursor = Cursors.Hand;
            gridClients.DataBindingComplete += (s, e) => FillClientCustomCells();
            gridClients.CellToolTipTextNeeded += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && gridClients.Columns[e.ColumnIndex].Name == "Status" && gridClients.Rows[e.RowIndex].DataBoundItem is ClientRow r)
                    e.ToolTipText = r.StatusNote;
            };
            gridClients.RowPrePaint += (s, e) =>
            {
                if (e.RowIndex >= 0 && gridClients.Rows[e.RowIndex].DataBoundItem is ClientRow r && r.IsInactive)
                    gridClients.Rows[e.RowIndex].DefaultCellStyle.ForeColor = AppTheme.TextMuted;
            };
            gridClients.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && gridClients.Rows[e.RowIndex].DataBoundItem is ClientRow r) OpenClient(r.Client); };
            RowMenu.Attach(gridClients, (m, rows) =>
            {
                if (rows[0].DataBoundItem is not ClientRow r) return;
                var c = r.Client;
                m.Items.AddRange(RowMenu.Header($"🏢  {c.CompanyName}", $"{r.Stores} store{(r.Stores == 1 ? "" : "s")} · {r.CompletedTrips} completed trip{(r.CompletedTrips == 1 ? "" : "s")} · last trip {r.LastTrip} · outstanding {r.Unpaid}"));
                m.Items.Add(RowMenu.Item("Open client profile", () => OpenClient(c), "Enter"));
                if (c.IsActive) m.Items.Add(RowMenu.Danger("Archive client…", () => SetClientActive(c, false)));
                else m.Items.Add(RowMenu.Good("Restore client", () => SetClientActive(c, true)));
                if (Features.On(Features.DeliveryRoutes)) m.Items.Add(RowMenu.Item("Delivery routes", () => MainForm.Instance?.NavigateToMasterData("Routes")));   // Nov 19
                m.Items.Add(RowMenu.Sub("📂  Show records",
                    RowMenu.Item("Loading schedules & dispatches", () => MainForm.Instance?.NavigateToOperations("Dispatch")),
                    RowMenu.Item("Invoices", () => MainForm.Instance?.ShowFinanceRecords("Billing", c.CompanyName)),
                    RowMenu.Item("Statements of account", () => MainForm.Instance?.ShowFinanceRecords("StatementOfAccount", c.CompanyName))));
                m.Items.Add(RowMenu.Sep());
                m.Items.Add(RowMenu.CopySub(this, ("Company name", c.CompanyName), ("TIN", c.TIN), ("Address", c.Address), ("Contact person", c.ContactPerson), ("Contact number", c.ContactNumber), ("Email", c.Email),
                    ("Billing block", string.Join(Environment.NewLine, new[] { c.CompanyName, c.Address, string.IsNullOrWhiteSpace(c.TIN) ? "" : "TIN: " + c.TIN }.Where(x => !string.IsNullOrWhiteSpace(x))))));
                m.Items.Add(RowMenu.Item("Customize table…", () => CustomizeClientList()));
                m.Items.Add(RowMenu.ExportSub(gridClients, "Clients", "Client Companies", () => PrintHelper.PrintGridReport("Client Companies", gridClients, "Registered client companies.")));
            });
            var hint = new Label { Dock = DockStyle.Bottom, Height = Dpi(30), Text = "Double-click a client (or press Enter) to open its profile, stores, trips and billing.", Font = new Font("Segoe UI", 8.75F), ForeColor = AppTheme.TextMuted, TextAlign = ContentAlignment.BottomLeft };
            card.Controls.Add(gridClients);
            card.Controls.Add(hint);
            card.Controls.Add(gap);
            card.Controls.Add(header);
            pnlListPage.Controls.Add(card);
        }

        private void BuildProfilePage()
        {
            pnlProfilePage = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Canvas, Visible = false };
            // Header: back button at the upper left, then the client's name
            pnlProfileHeader = new Panel { Dock = DockStyle.Top, Height = Dpi(64), BackColor = AppTheme.Canvas };
            btnBack = MakeButton("←  Back to clients", "secondary", Dpi(170));
            btnBack.Dock = DockStyle.Left;
            VisibleChanged += (s, e) => { if (!Visible && returnBack != null) SetReturn(null, null); };
            btnBack.Click += (s, e) => TryLeaveProfile();
            var spacer = new Panel { Dock = DockStyle.Left, Width = Dpi(16), BackColor = AppTheme.Canvas };
            lblProfileTitle = new Label { Dock = DockStyle.Fill, Text = "Client", Font = new Font("Segoe UI Semibold", 15F), ForeColor = AppTheme.TextPrimary, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false };
            pnlProfileHeader.Controls.Add(lblProfileTitle);
            pnlProfileHeader.Controls.Add(spacer);
            pnlProfileHeader.Controls.Add(btnBack);
            pnlProfileBody = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = AppTheme.Canvas };
            // Bottom action bar
            pnlProfileActions = new Panel { Dock = DockStyle.Bottom, Height = Dpi(66), BackColor = AppTheme.Surface };
            pnlProfileActions.Paint += (s, e) => { using var pen = new Pen(AppTheme.Border); e.Graphics.DrawLine(pen, 0, 0, pnlProfileActions.Width, 0); };
            var flowActions = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = AppTheme.Surface };
            btnSave = MakeButton("💾  Save client", "primary", Dpi(170));
            btnSave.Height = Dpi(40);
            btnSave.Click += (s, e) => SaveClient();
            tips.SetToolTip(btnSave, "Save the company details (Ctrl+S)");
            btnDelete = MakeButton("🗄  Archive client", "danger", Dpi(170));
            btnDelete.Height = Dpi(40);
            btnDelete.Margin = new Padding(Dpi(10), 0, 0, 0);
            btnDelete.Click += (s, e) => DeleteClient();
            flowActions.Controls.Add(btnSave);
            flowActions.Controls.Add(btnDelete);
            lblSaveState = new Label { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5F), ForeColor = AppTheme.TextMuted, TextAlign = ContentAlignment.MiddleLeft, Text = "" };
            pnlProfileActions.Controls.Add(lblSaveState);
            pnlProfileActions.Controls.Add(flowActions);
            // Card 1: company details
            txtClientName = new TextBox { Font = new Font("Segoe UI", 10.5F), PlaceholderText = "Full registered company name", MaxLength = 150 };
            txtClientTin = new TextBox { Font = new Font("Segoe UI", 10.5F), PlaceholderText = "000-000-000-000", MaxLength = 15 };
            txtClientTin.TextChanged += TxtClientTin_TextChanged;
            txtClientAddress = new TextBox { Font = new Font("Segoe UI", 10.5F), Multiline = true, PlaceholderText = "Head office address", MaxLength = 250 };
            txtContactPerson = new TextBox { Font = new Font("Segoe UI", 10.5F), PlaceholderText = "e.g. Dela Cruz, Juan", MaxLength = 100 };
            txtAccountant1 = new TextBox { Font = new Font("Segoe UI", 10.5F), PlaceholderText = "e.g. Dela Cruz, Juan", MaxLength = 100 };   // Nov 28: the client's accountants who receive the Statement of Account
            txtAccountant2 = new TextBox { Font = new Font("Segoe UI", 10.5F), PlaceholderText = "e.g. Dela Cruz, Juan", MaxLength = 100 };
            txtContactNumber = new TextBox { Font = new Font("Segoe UI", 10.5F), PlaceholderText = "e.g. 09171234567", MaxLength = 11 };
            InputGuards.MobileNumber(txtContactNumber);   // Nov 17: 11 digits only
            txtEmail = new TextBox { Font = new Font("Segoe UI", 10.5F), PlaceholderText = "billing@company.com", MaxLength = 100 };
            foreach (var t in new[] { txtClientName, txtClientTin, txtClientAddress, txtContactPerson, txtContactNumber, txtEmail, txtAccountant1, txtAccountant2 })
                t.TextChanged += (s, e) => MarkDirty();
            // Nov 14: the client type, at the top. Corporate asks for every company detail; Individual is a person with one automatic store.
            cbClientType = new ComboBox { Font = new Font("Segoe UI", 10.5F), DropDownStyle = ComboBoxStyle.DropDownList };
            cbClientType.Items.AddRange(new object[] { ClientTypes.Corporate, ClientTypes.Individual });
            cbClientType.SelectedIndex = 0;
            cbClientType.SelectedIndexChanged += (s, e) => { ApplyClientTypeLayout(); MarkDirty(); };
            tips.SetToolTip(cbClientType, "Corporate: a company, all details required. Individual: a person, with one automatic store (the recipient). The type is chosen when the client is created.");
            var tblDetails = new TableLayoutPanel { Height = Dpi(66) * 4 + Dpi(92), ColumnCount = 3, RowCount = 5, BackColor = AppTheme.Surface, Margin = new Padding(0) };
            tblDetails.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
            tblDetails.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27.5F));
            tblDetails.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27.5F));
            tblDetails.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi(66)));
            tblDetails.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi(66)));
            tblDetails.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi(66)));
            tblDetails.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi(66)));
            tblDetails.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi(92)));
            tblDetails.Controls.Add(Field("Client type", cbClientType), 0, 0);
            fldName = Field("Company name", txtClientName);
            fldTin = Field("TIN", txtClientTin);
            fldEmail = Field("Email", txtEmail);
            fldContact = Field("Contact person", txtContactPerson);
            fldPhone = Field("Contact number", txtContactNumber);
            fldAddress = Field("Address", txtClientAddress, Dpi(56));
            tblDetails.Controls.Add(fldName, 0, 1);
            tblDetails.Controls.Add(fldTin, 1, 1);
            tblDetails.Controls.Add(fldEmail, 2, 1);
            tblDetails.Controls.Add(fldContact, 0, 2);
            tblDetails.Controls.Add(fldPhone, 1, 2);
            fldAcc1 = Field("Accountant 1 (optional)", txtAccountant1);
            fldAcc2 = Field("Accountant 2 (optional)", txtAccountant2);
            tips.SetToolTip(txtAccountant1, "The client's accountant who receives the Statement of Account. Filled into Received by 1 on a new statement.");
            tips.SetToolTip(txtAccountant2, "A second accountant, if any. Filled into Received by 2 on a new statement.");
            tblDetails.Controls.Add(fldAcc1, 0, 3);
            tblDetails.Controls.Add(fldAcc2, 1, 3);
            tblDetails.SetColumnSpan(fldAcc2, 2);
            tblDetails.Controls.Add(fldAddress, 0, 4);
            tblDetails.SetColumnSpan(fldAddress, 3);
            pnlCustomFields = new Panel { Height = 0, BackColor = AppTheme.Surface, Visible = false };
            var cardDetails = CreateSectionCard(1, "Company details", "Name, TIN and contact used on statements, invoices and receipts.", tblDetails, pnlCustomFields);
            // Card 2: stores & branches
            var bar = new TableLayoutPanel { Height = Dpi(46), ColumnCount = 3, RowCount = 1, BackColor = AppTheme.Surface, Margin = new Padding(0) };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            lblStoresTitle = new Label { Dock = DockStyle.Fill, Text = "🏪 Stores", Font = new Font("Segoe UI Semibold", 10.5F), ForeColor = AppTheme.TextPrimary, TextAlign = ContentAlignment.MiddleLeft };
            btnCustomizeTable = MakeButton("⚙  Customize table", "secondary");
            btnCustomizeTable.Margin = new Padding(0, 0, Dpi(8), 0);
            btnCustomizeTable.Click += (s, e) => CustomizeStoresTable();
            Features.Bind(btnCustomizeTable, () => btnCustomizeTable.Visible = false, Features.StoreTableEditHeader);   // Dec 6: the header "Customize table" never shows (the code behind it stays)
            tips.SetToolTip(btnCustomizeTable, "Choose, rename, reorder and resize the store columns, or add your own (e.g. Store manager, Contact #)");
            btnAddBranch = MakeButton("➕  Add store", "primary");
            btnAddBranch.Click += (s, e) => AddNewBranchRow();
            btnAddBranch.Visible = false;   // Dec 6: the header "+ Add store" never shows; the entry row has its own "+ Add store"

            var btnRoutes = MakeButton("🗺  Delivery routes", "secondary");
            btnRoutes.Margin = new Padding(0, 0, Dpi(8), 0);
            btnRoutes.Click += (s, e) => { if (CanLeaveWithoutLosing()) MainForm.Instance?.NavigateToMasterData("Routes"); };
            tips.SetToolTip(btnRoutes, "Open Master Data → Delivery Routes to add or reorder this client's routes");
            bar.ColumnCount = 4;
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.Controls.Add(lblStoresTitle, 0, 0);
            bar.Controls.Add(btnRoutes, 1, 0);
            bar.Controls.Add(btnCustomizeTable, 2, 0);
            bar.Controls.Add(btnAddBranch, 3, 0);
            btnCustomizeTable.Visible = false;
            lblStoresHint = new Label { Height = Dpi(26), Font = new Font("Segoe UI", 8.75F), ForeColor = AppTheme.TextMuted, TextAlign = ContentAlignment.TopLeft, AutoEllipsis = true };
            pnlBranchesHost = new Panel { Height = Dpi(260), BackColor = AppTheme.Surface };
            gridBranches = MakeGrid(readOnly: false);
            gridBranches.EditMode = DataGridViewEditMode.EditOnEnter;
            gridBranches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "StoreCode", Name = "StoreCode", HeaderText = "Store code", FillWeight = 70, MinimumWidth = Dpi(90) });
            gridBranches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "StoreName", Name = "StoreName", HeaderText = "Store name", FillWeight = 200, MinimumWidth = Dpi(160) });
            gridBranches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Address", Name = "Address", HeaderText = "Address", FillWeight = 220, MinimumWidth = Dpi(160) });
            gridBranches.Columns.Add(new DataGridViewComboBoxColumn
            {
                DataPropertyName = "DestinationRoute",
                Name = "DestinationRoute",
                HeaderText = "Destination",
                FillWeight = 150,
                MinimumWidth = Dpi(150),
                DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
                FlatStyle = FlatStyle.Flat
            });
            var colActions = new DataGridViewButtonColumn
            {
                Name = "Actions",
                HeaderText = "",
                Text = "Archive",
                UseColumnTextForButtonValue = true,
                FillWeight = 40,
                MinimumWidth = Dpi(80),
                FlatStyle = FlatStyle.Flat
            };

            colActions.DefaultCellStyle.ForeColor = AppTheme.TextSecondary;
            colActions.DefaultCellStyle.Font = new Font("Segoe UI Semibold", 9F);
            gridBranches.Columns.Add(colActions);
            GeneratedCodeDisplay.Attach(gridBranches, "StoreCode");   // a code the system made shows as (no code)
            gridBranches.DataError += (s, e) => { e.ThrowException = false; };
            gridBranches.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (gridBranches.IsCurrentCellDirty && gridBranches.CurrentCell is DataGridViewComboBoxCell)
                    gridBranches.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            gridBranches.CellValueChanged += (s, e) =>
            {
                if (isBinding || e.RowIndex < 0 || e.ColumnIndex < 0) return;
                string colName = gridBranches.Columns[e.ColumnIndex].Name;
                if (colName.StartsWith(GridLayoutStore.CustomPrefix, StringComparison.Ordinal) && e.RowIndex < currentStores.Count)
                {
                    var st = currentStores[e.RowIndex];
                    var values = GridLayoutStore.ReadValues(st.ExtraFieldsJson);
                    values[colName] = gridBranches.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString() ?? "";
                    st.ExtraFieldsJson = GridLayoutStore.WriteValues(values);
                }
                SaveStoreRow(e.RowIndex);
            };
            // Problems are shown on the row (and the row isn't saved) instead of locking the cell: cancelling here made
            // WinForms throw "cannot commit or quit a cell value change" when the page was left or hidden, for example
            // when an older store with a blank code was in the list.
            gridBranches.CellValidating += (s, e) =>
            {
                if (isBinding || e.RowIndex < 0 || e.RowIndex >= currentStores.Count) return;
                string col = gridBranches.Columns[e.ColumnIndex].Name;
                if (col != "StoreCode" && col != "StoreName") return;
                string typed = (e.FormattedValue?.ToString() ?? "").Trim();
                var row = gridBranches.Rows[e.RowIndex];
                row.ErrorText = "";
                if (typed.Length == 0)
                {
                    if (col == "StoreName") row.ErrorText = "Type the store name";   // Nov 14: the code may be left blank (one is made)
                    return;
                }
                if (col == "StoreCode")
                {
                    var other = currentStores.Where((st, i) => i != e.RowIndex).FirstOrDefault(st => string.Equals((st.StoreCode ?? "").Trim(), typed, StringComparison.OrdinalIgnoreCase));
                    if (other != null) row.ErrorText = $"Store code {typed} is already used by \"{other.StoreName}\"";
                }
            };





            gridBranches.CellContentClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && gridBranches.Columns[e.ColumnIndex].Name == "Actions") ArchiveBranchRow(e.RowIndex);
            };
            pnlBranchesHost.Controls.Add(gridBranches);
            // Rule 16c: two large tabs, company stores (code + name, no route) and the split-pane route builder.
            storesRoutes = new ClientStoresRoutesPanel(() => selectedClient?.CompanyName ?? "", gridBranches, () => { if (selectedClient != null) LoadClientBranches(selectedClient.CompanyName); });
            storesRoutes.SetPendingCheck(() => isNewClient || selectedClient == null); // Nov 6: stores and routes of a new client wait for Create client
            storesRoutes.PendingChanged += MarkDirty;
            storesRoutes.SetPendingNameSource(() => txtClientName.Text);   // a store saved without a code gets one starting with the first 3 letters of this name
            if (gridBranches.Columns["DestinationRoute"] is DataGridViewColumn destCol) destCol.Visible = false;
            // Nov 19: with delivery routes off (the default) the card is just "Stores" and says nothing about routes
            pnlStoresCard = CreateSectionCard(2, () => Features.On(Features.DeliveryRoutes) ? "Stores & delivery routes" : "Stores",
                () => Features.On(Features.DeliveryRoutes) ? "The client's stores (code and name), and which of its routes each store is on." : "The client's stores (code, name and address).", bar, lblStoresHint, storesRoutes);
            Features.Bind(pnlStoresCard, () => { pnlStoresCard.Invalidate(true); btnRoutes.Visible = Features.On(Features.DeliveryRoutes); }, Features.DeliveryRoutes);
            // Card 3: trips
            flowTripTiles = new FlowLayoutPanel { Height = Dpi(94), WrapContents = false, BackColor = AppTheme.Surface, Margin = new Padding(0) };
            pnlTripsHost = new Panel { Height = Dpi(240), BackColor = AppTheme.Surface };
            gridTrips = MakeGrid(readOnly: true);
            gridTrips.Columns.Add(TextCol("Date", "Date", 70, Dpi(90)));
            gridTrips.Columns.Add(TextCol("Dispatch", "Dispatch #", 110, Dpi(120)));
            gridTrips.Columns.Add(TextCol("Route", "Route", 150, Dpi(120)));
            Features.Bind(gridTrips, () => { if (gridTrips.Columns["Route"] is DataGridViewColumn rc) rc.Visible = Features.On(Features.DeliveryRoutes); }, Features.DeliveryRoutes);   // Nov 19: no Route column while routes are off
            gridTrips.Columns.Add(TextCol("Truck", "Truck", 90, Dpi(90)));
            gridTrips.Columns.Add(TextCol("Crates", "Crates", 50, Dpi(60), right: true));
            gridTrips.Columns.Add(TextCol("Status", "Status", 80, Dpi(100)));
            gridTrips.Cursor = Cursors.Hand;
            gridTrips.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && gridTrips.Rows[e.RowIndex].Tag is Delivery d) RecordDetailsDialog.ShowDetails(this, d);
            };
            RowMenu.Attach(gridTrips, (m, rows) =>
            {
                if (rows[0].Tag is not Delivery d) return;
                m.Items.AddRange(RowMenu.Header($"🚚  {d.DispatchNumber}", $"{Fmt.Date(d.DispatchDate)} · {d.TotalCrates} crates · {d.TruckInfo} · {StatusText.Display(d.Status)}"));
                m.Items.Add(RowMenu.Item("Open dispatch details", () => Forms.DispatchDetailsDialog.ShowFor(this, d)));
                if (RowMenu.Is(d.Status, "Completed")) m.Items.Add(RowMenu.Item("Trip report", () => { if (CanLeaveWithoutLosing()) MainForm.Instance?.OpenTripReportForDispatch(d); }));
                m.Items.Add(RowMenu.Item("Print delivery dossier", () => PrintHelper.PrintEndToEndDeliveryDossier(d.Id, d.DispatchNumber)));
                m.Items.Add(RowMenu.Sep());
                m.Items.Add(RowMenu.CopySub(this, ("Dispatch number", d.DispatchNumber), ("Summary", Forms.DispatchDetailsDialog.BuildSummaryText(d))));
            });
            pnlTripsHost.Controls.Add(gridTrips);
            var lblTripsHint = new Label { Height = Dpi(28), Text = "Most recent first. Double-click a trip to open its full order details.", Font = new Font("Segoe UI", 8.75F), ForeColor = AppTheme.TextMuted, TextAlign = ContentAlignment.BottomLeft };
            pnlTripsCard = CreateSectionCard(3, "Trips", "Every dispatch for this client.", flowTripTiles, pnlTripsHost, lblTripsHint);
            // Card 4: billing
            flowBillingTiles = new FlowLayoutPanel { Height = Dpi(94), WrapContents = false, BackColor = AppTheme.Surface, Margin = new Padding(0) };
            pnlInvoicesHost = new Panel { Height = Dpi(220), BackColor = AppTheme.Surface };
            gridInvoices = MakeGrid(readOnly: true);
            gridInvoices.Columns.Add(TextCol("Invoice", "Invoice #", 110, Dpi(110)));
            gridInvoices.Columns.Add(TextCol("Issued", "Issued", 70, Dpi(90)));
            gridInvoices.Columns.Add(TextCol("Due", "Due", 70, Dpi(90)));
            gridInvoices.Columns.Add(TextCol("Dispatch", "Dispatch #", 110, Dpi(110)));
            gridInvoices.Columns.Add(TextCol("Amount", "Net amount", 80, Dpi(100), right: true));
            gridInvoices.Columns.Add(TextCol("Status", "Status", 70, Dpi(90)));
            gridInvoices.Cursor = Cursors.Hand;
            gridInvoices.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && gridInvoices.Rows[e.RowIndex].Tag is Invoice inv) RecordDetailsDialog.ShowDetails(this, inv);
            };
            RowMenu.Attach(gridInvoices, (m, rows) =>
            {
                if (rows[0].Tag is not Invoice inv) return;
                m.Items.AddRange(RowMenu.Header($"🧾  Invoice {inv.InvoiceNumber}", $"{RowMenu.Money(inv.NetAmount)} · {StatusText.Billing(inv.Status, inv.NetAmount)} · due {Fmt.Date(inv.DueDate)}"));
                m.Items.Add(RowMenu.Item("Open details", () => RecordDetailsDialog.ShowDetails(this, inv)));
                m.Items.Add(RowMenu.Item("Show in Billing", () => { if (CanLeaveWithoutLosing()) MainForm.Instance?.ShowFinanceRecords("Billing", inv.InvoiceNumber); }));
                m.Items.Add(RowMenu.Item($"Open dispatch {inv.DispatchNumber}", () => RowMenu.OpenDispatch(this, inv.DeliveryId, inv.DispatchNumber), "", inv.DeliveryId > 0));
                m.Items.Add(RowMenu.Sep());
                m.Items.Add(RowMenu.CopySub(this, ("Invoice number", inv.InvoiceNumber), ("Amount", inv.NetAmount.ToString("N2"))));
            });
            pnlInvoicesHost.Controls.Add(gridInvoices);
            var billingBar = new FlowLayoutPanel { Height = Dpi(48), FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = AppTheme.Surface, Padding = new Padding(0, Dpi(10), 0, 0) };
            var btnOpenBilling = MakeButton("Open billing", "secondary");
            btnOpenBilling.Margin = new Padding(0, 0, Dpi(8), 0);
            btnOpenBilling.Click += (s, e) => { if (CanLeaveWithoutLosing()) MainForm.Instance?.NavigateToFinance("Billing"); };
            var btnOpenSoa = MakeButton("Statements of account", "secondary");
            btnOpenSoa.Click += (s, e) => { if (CanLeaveWithoutLosing()) MainForm.Instance?.NavigateToFinance("StatementOfAccount"); };
            billingBar.Controls.Add(btnOpenBilling);
            billingBar.Controls.Add(btnOpenSoa);
            pnlBillingCard = CreateSectionCard(4, "Billing & payments", "What has been billed to this client and what is still outstanding.", flowBillingTiles, pnlInvoicesHost, billingBar);
            pnlProfileBody.Controls.Add(pnlBillingCard);
            pnlProfileBody.Controls.Add(CreateSectionSpacer());
            pnlProfileBody.Controls.Add(pnlTripsCard);
            pnlProfileBody.Controls.Add(CreateSectionSpacer());
            pnlProfileBody.Controls.Add(pnlStoresCard);
            pnlProfileBody.Controls.Add(CreateSectionSpacer());
            pnlProfileBody.Controls.Add(cardDetails);
            pnlProfilePage.Controls.Add(pnlProfileBody);
            pnlProfilePage.Controls.Add(pnlProfileActions);
            pnlProfilePage.Controls.Add(pnlProfileHeader);
            pnlProfilePage.Resize += (s, e) => CenterProfileContent();
            UiZoom.OnApplied(this, "center", CenterProfileContent);
        }

        private void StyleAfterTheme()
        {
            UIThemeHelper.SetButtonRole(btnAddClient, "primary");
            UIThemeHelper.SetButtonRole(btnBack, "secondary");
            UIThemeHelper.SetButtonRole(btnSave, "primary");
            UIThemeHelper.SetButtonRole(btnDelete, "danger");
            UIThemeHelper.SetButtonRole(btnAddBranch, "primary");
            UIThemeHelper.SetButtonRole(btnCustomizeTable, "secondary");
            foreach (var p in new Control[] { pnlListPage, pnlProfilePage, pnlProfileHeader, pnlProfileBody, lblProfileTitle })
                p.BackColor = AppTheme.Canvas;
            lblProfileTitle.ForeColor = AppTheme.TextPrimary;
            CenterProfileContent();
        }
        private void CenterProfileContent()
        {
            if (pnlProfilePage == null || pnlProfilePage.Width <= 0) return;
            int side = Math.Max(Dpi(24), (pnlProfilePage.ClientSize.Width - (int)Math.Round(Dpi(FormContentMaxWidth) * UiZoom.Factor)) / 2);
            pnlProfileHeader.Padding = new Padding(side, Dpi(10), side, Dpi(14));
            pnlProfileBody.Padding = new Padding(side, 0, side + SystemInformation.VerticalScrollBarWidth / 2, Dpi(16));
            pnlProfileActions.Padding = new Padding(side, Dpi(12), side, Dpi(12));
        }
        private void ShowProfile(bool visible)
        {
            SuspendLayout();
            pnlProfilePage.Visible = visible;
            pnlListPage.Visible = !visible;
            ResumeLayout(true);
            if (visible)
            {
                CenterProfileContent();
                pnlProfileBody.AutoScrollPosition = new Point(0, 0);
            }
            MainForm.Instance?.NotifyDrawerToggled(visible);
        }
        // ------------------------------------------------------------------ List
        private void LoadClients()
        {
            allClients = MJdatabase.GetClients();
            List<Delivery> deliveries;
            List<Invoice> invoices;
            try { deliveries = MJdatabase.GetDeliveries(); } catch { deliveries = new List<Delivery>(); }
            try { invoices = MJdatabase.GetInvoices(); } catch { invoices = new List<Invoice>(); }
            var lastActivity = MJdatabase.GetClientLastActivity();
            int window = InactiveAfterDays;
            bool Same(string? a, string b) => string.Equals((a ?? "").Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
            // Archived clients live in Master Data → Archive, not in this list.
            allRows = allClients.Where(c => c.IsActive).Select(c =>
            {
                var mine = deliveries.Where(d => Same(d.ClientName, c.CompanyName)).ToList();
                var done = mine.Where(d => string.Equals(d.Status, "Completed", StringComparison.OrdinalIgnoreCase)).ToList();
                decimal unpaid = invoices.Where(i => Same(i.ClientName, c.CompanyName) && !string.Equals(i.Status, "Paid", StringComparison.OrdinalIgnoreCase) && !string.Equals(i.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)).Sum(i => i.NetAmount);
                int stores = 0;
                try { stores = MJdatabase.GetClientStores(c.CompanyName).Count; } catch (System.Exception swx2) { ErrLog.Swallowed(swx2); }
                string contact = string.Join("  ·  ", new[] { c.ContactPerson, c.ContactNumber }.Where(x => !string.IsNullOrWhiteSpace(x)));
                string status = "Active", note;
                lastActivity.TryGetValue(c.CompanyName.Trim(), out var lastAct);
                DateTime? since = lastAct == default ? c.CreatedAt : (c.CreatedAt.HasValue && c.CreatedAt > lastAct ? c.CreatedAt : lastAct);
                if (since.HasValue && (DateTime.Today - since.Value.Date).TotalDays > window)
                {
                    status = "Inactive";
                    note = $"No orders or invoices in {(int)(DateTime.Today - since.Value.Date).TotalDays} days (last activity {Fmt.Date(since)}; limit {window} days)";
                }
                else note = since.HasValue ? $"Last activity {Fmt.Date(since)}" : "New client — no activity yet";
                return new ClientRow
                {
                    Client = c,
                    Status = status,
                    StatusNote = note,
                    Contact = contact.Length == 0 ? "—" : contact,
                    Stores = stores,
                    CompletedTrips = done.Count,
                    LastTrip = mine.Count > 0 ? Fmt.Date(mine.Max(d => d.DispatchDate)) : "—",
                    Unpaid = unpaid > 0 ? $"₱{unpaid:N2}" : "—"
                };
            }).ToList();
            FilterClients();
        }

        private void FilterClients()
        {
            string q = txtSearchClient.Text.Trim();
            var filtered = string.IsNullOrWhiteSpace(q)
                ? allRows
                : allRows.Where(r =>
                    (r.Client.CompanyName ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (r.Client.TIN ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (r.Client.Address ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    r.Contact.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (r.Client.ExtraFieldsJson ?? "").Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            int statusPick = cbStatusFilter?.SelectedIndex ?? 0;
            if (statusPick == 1) filtered = filtered.Where(r => !r.IsInactive).ToList();
            else if (statusPick == 2) filtered = filtered.Where(r => r.IsInactive).ToList();
            // Deterministic order: active clients first, inactive ones sink to the bottom, then by name.
            filtered = filtered.OrderBy(r => r.IsInactive ? 1 : 0).ThenBy(r => r.CompanyName, StringComparer.OrdinalIgnoreCase).ToList();
            isBinding = true;
            gridClients.DataSource = null;
            gridClients.DataSource = filtered;
            isBinding = false;

            int inactiveCount = allRows.Count(r => r.IsInactive);
            lblListCount.Text = (filtered.Count == allRows.Count ? $"{allRows.Count} client companies" : $"Showing {filtered.Count} of {allRows.Count}") + $"  ·  {allRows.Count - inactiveCount} active, {inactiveCount} inactive";
            if (selectedClient != null)
            {
                foreach (DataGridViewRow row in gridClients.Rows)
                {
                    if (row.DataBoundItem is ClientRow r && r.Client.Id == selectedClient.Id)
                    {
                        gridClients.CurrentCell = row.Cells[0];
                        row.Selected = true;
                        break;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ Profile
        private void OpenClient(ClientCompany client)
        {
            isNewClient = false;
            BindClient(client);
            ShowProfile(true);
        }
        private static void SetFieldLabel(Panel field, string text)
        {
            var lbl = field.Controls.OfType<Label>().FirstOrDefault();
            if (lbl != null) lbl.Text = text;
        }
        /// <summary>
        /// Corporate: company name, TIN, contact person, contact number, email and address are all required. Individual: the person's full name,
        /// contact number and drop-off address are required; email and TIN are optional; the contact person box and the stores section are hidden.
        /// </summary>
        private void ApplyClientTypeLayout()
        {
            bool ind = IsIndividualType;
            SetFieldLabel(fldName, ind ? "Full name" : "Company name");
            txtClientName.PlaceholderText = ind ? "e.g. Dela Cruz, Juan" : "Full registered company name";
            SetFieldLabel(fldTin, ind ? "TIN (optional)" : "TIN");
            SetFieldLabel(fldEmail, ind ? "Email (optional)" : "Email");
            SetFieldLabel(fldAddress, ind ? "Drop-off address" : "Address");
            txtClientAddress.PlaceholderText = ind ? "Where the delivery is dropped off" : "Head office address";
            fldContact.Visible = !ind;
            if (pnlStoresCard != null) pnlStoresCard.Visible = !ind;
            if (btnAddBranch != null) ApplyProfileMode();
        }
        private void OpenNewClient()
        {
            isNewClient = true;
            selectedClient = null;
            isBinding = true;
            cbClientType.SelectedIndex = 0;
            ApplyClientTypeLayout();
            foreach (var t in new[] { txtClientName, txtClientTin, txtClientAddress, txtContactPerson, txtContactNumber, txtEmail, txtAccountant1, txtAccountant2 }) t.Text = "";
            foreach (var t in customFieldBoxes.Values) t.Text = "";
            isBinding = false;
            isDirty = false;
            currentStores = new List<ClientStore>();
            gridBranches.DataSource = null;
            storesRoutes?.ClearPending();
            LoadActivity(null);
            ApplyProfileMode();
            ShowProfile(true);
            txtClientName.Focus();
        }
        private void BindClient(ClientCompany client)
        {
            selectedClient = client;
            isBinding = true;
            cbClientType.SelectedItem = client.IsIndividual ? ClientTypes.Individual : ClientTypes.Corporate;
            ApplyClientTypeLayout();
            txtClientName.Text = client.CompanyName;
            txtClientTin.Text = client.TIN;
            txtClientAddress.Text = client.Address;

            txtContactPerson.Text = client.ContactPerson;
            txtContactNumber.Text = client.ContactNumber;
            txtEmail.Text = client.Email;
            txtAccountant1.Text = client.Accountant1;
            txtAccountant2.Text = client.Accountant2;
            var extra = GridLayoutStore.ReadValues(client.ExtraFieldsJson);
            foreach (var kv in customFieldBoxes) kv.Value.Text = extra.TryGetValue(kv.Key, out var v) ? v : "";
            isBinding = false;
            isDirty = false;
            LoadClientBranches(client.CompanyName);
            LoadActivity(client.CompanyName);
            ApplyProfileMode();
        }
        private void ApplyProfileMode()
        {
            lblProfileTitle.Text = isNewClient ? "New client" : (selectedClient?.CompanyName ?? "Client") + (selectedClient != null && !selectedClient.IsActive ? "   ·  Archived" : "");
            btnDelete.Visible = !isNewClient;
            bool deactivated = selectedClient != null && !selectedClient.IsActive;
            btnDelete.Text = deactivated ? "↩  Restore client" : "🗄  Archive client";
            UIThemeHelper.SetButtonRole(btnDelete, deactivated ? "secondary" : "danger");
            btnSave.Text = isNewClient ? "💾  Create client" : "💾  Save changes";
            bool hasClient = !isNewClient && selectedClient != null;
            cbClientType.Enabled = isNewClient;   // the type is chosen when the client is created
            pnlStoresCard.Visible = !IsIndividualType;   // an Individual client has one automatic store, so there is nothing to manage
            btnAddBranch.Enabled = hasClient;
            pnlTripsCard.Visible = hasClient;
            pnlBillingCard.Visible = hasClient;
            bool routesOn = Features.On(Features.DeliveryRoutes);   // Nov 19: no talk of routes while they are switched off
            lblStoresHint.Text = hasClient
                ? "Type each store's name; leave the code blank and one is made for you (it shows as (no code))." + (routesOn ? " Put stores on routes in tab 2." : "") + " Changes save automatically."
                : routesOn ? "Type the client's stores now (and its routes in tab 2). They are saved together with the client when you click Create client."
                           : "Type the client's stores now. They are saved together with the client when you click Create client.";
            UpdateSaveState();
        }
        private void MarkDirty()
        {
            if (isBinding) return;
            isDirty = true;
            UpdateSaveState();
        }
        private void UpdateSaveState()
        {
            lblSaveState.Text = isDirty ? "● Unsaved changes" : "";
            lblSaveState.ForeColor = isDirty ? AppTheme.WarningText : AppTheme.TextMuted;
        }
        private bool CanLeaveWithoutLosing()
        {
            if (!isDirty) return true;
            var r = MessageBox.Show("Save the changes to this client before leaving?", "Unsaved changes", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.Yes) return SaveClient(confirm: false);
            isDirty = false;
            return true;
        }
        private void TryLeaveProfile()
        {
            if (!CanLeaveWithoutLosing()) return;
            var go = returnBack;
            SetReturn(null, null);
            ShowProfile(false);
            LoadClients();
            if (go != null) BeginInvoke(go);
        }

        private void LoadClientBranches(string clientName)
        {
            var routes = MJdatabase.GetDeliveryRoutesByClient(clientName, activeOnly: false);
            currentStores = MJdatabase.GetClientStores(clientName);
            if (gridBranches.Columns["DestinationRoute"] is DataGridViewComboBoxColumn colDest)
            {
                colDest.Items.Clear();
                colDest.Items.Add("");
                foreach (var r in routes)
                {
                    string label = $"{r.RouteCode} - {r.RouteName}";
                    if (!colDest.Items.Contains(label)) colDest.Items.Add(label);
                }
                // Keep any value already saved on a store, so existing rows never show an error.
                foreach (var st in currentStores)
                    if (!string.IsNullOrWhiteSpace(st.DestinationRoute) && !colDest.Items.Contains(st.DestinationRoute)) colDest.Items.Add(st.DestinationRoute);
            }

            isBinding = true;
            gridBranches.DataSource = null;
            gridBranches.DataSource = currentStores;
            FillStoreCustomCells();
            isBinding = false;
            SizeStoresGrid();
            storesRoutes?.RefreshForClient();
            }
            private void SizeStoresGrid()
        {
            int rows = currentStores.Count;
            int h = Dpi(38) + Math.Max(3, rows) * Dpi(36) + Dpi(4);
            pnlBranchesHost.Height = Math.Clamp(h, Dpi(180), Dpi(540));
            lblStoresTitle.Text = rows == 0 ? "🏪 No stores yet" : $"🏪 {rows} store{(rows == 1 ? "" : "s")}";
        }

        private void LoadActivity(string? clientName)
        {
            flowTripTiles.Controls.Clear();
            flowBillingTiles.Controls.Clear();
            gridTrips.Rows.Clear();
            gridInvoices.Rows.Clear();
            if (string.IsNullOrWhiteSpace(clientName)) return;
            bool Same(string? a) => string.Equals((a ?? "").Trim(), clientName.Trim(), StringComparison.OrdinalIgnoreCase);
            List<Delivery> trips;
            List<Invoice> invoices;
            try { trips = MJdatabase.GetDeliveries().Where(d => Same(d.ClientName)).OrderByDescending(d => d.DispatchDate).ThenByDescending(d => d.Id).ToList(); } catch { trips = new List<Delivery>(); }
            try { invoices = MJdatabase.GetInvoices().Where(i => Same(i.ClientName)).OrderByDescending(i => i.IssueDate).ToList(); } catch { invoices = new List<Invoice>(); }
            var tripSum = SafeTripSummary(clientName);
            int active = trips.Count(d => !string.Equals(d.Status, "Completed", StringComparison.OrdinalIgnoreCase) && !string.Equals(d.Status, "Cancelled", StringComparison.OrdinalIgnoreCase));
            flowTripTiles.Controls.Add(Tile("Completed trips", $"{tripSum.CompletedCount:N0}", string.IsNullOrEmpty(tripSum.LatestCompletedDate) ? "None yet" : $"Latest {tripSum.LatestCompletedDate}", AppTheme.SuccessText));
            flowTripTiles.Controls.Add(Tile("Active orders", $"{active:N0}", "Scheduled or on the road", active > 0 ? AppTheme.InfoText : (Color?)null));
            // Nov 17: the "Special trips" tile was removed (special trips are hidden everywhere).
            flowTripTiles.Controls.Add(Tile("Cancelled", $"{tripSum.CancelledCount:N0}", "Orders called off", tripSum.CancelledCount > 0 ? AppTheme.DangerText : (Color?)null));
            foreach (var d in trips.Take(100))
            {
                int r = gridTrips.Rows.Add(Fmt.Date(d.DispatchDate), d.DispatchNumber, d.CleanRouteDisplay, d.TruckInfo, (d.TotalCrates > 0 ? d.TotalCrates : d.GCrate + d.ECrate).ToString("N0"), StatusText.Display(d.Status));
                gridTrips.Rows[r].Tag = d;
            }
            pnlTripsHost.Height = Math.Clamp(Dpi(38) + Math.Max(3, gridTrips.Rows.Count) * Dpi(36) + Dpi(4), Dpi(150), Dpi(420));
            decimal billed = invoices.Where(i => !string.Equals(i.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)).Sum(i => i.NetAmount);
            var openInv = invoices.Where(i => !string.Equals(i.Status, "Paid", StringComparison.OrdinalIgnoreCase) && !string.Equals(i.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)).ToList();
            decimal unpaid = openInv.Sum(i => i.NetAmount);
            int overdue = openInv.Count(i => i.DueDate.Date < DateTime.Today);
            ClientPaymentSummary? pay = null;
            try { pay = MJdatabase.GetClientPaymentSummary(clientName); } catch (System.Exception swx3) { ErrLog.Swallowed(swx3); }
            flowBillingTiles.Controls.Add(Tile("Total billed", $"₱{billed:N2}", $"{invoices.Count} invoice{(invoices.Count == 1 ? "" : "s")}"));
            flowBillingTiles.Controls.Add(Tile("Collected", $"₱{(pay?.TotalPaidAmount ?? 0):N2}", string.IsNullOrEmpty(pay?.LatestReceiptNumber) ? "No receipts yet" : $"Latest {pay!.LatestReceiptNumber}", AppTheme.SuccessText));
            flowBillingTiles.Controls.Add(Tile("Unpaid", $"₱{unpaid:N2}", $"{openInv.Count} open invoice{(openInv.Count == 1 ? "" : "s")}", unpaid > 0 ? AppTheme.WarningText : (Color?)null));
            flowBillingTiles.Controls.Add(Tile("Overdue", $"{overdue}", overdue > 0 ? "Past their due date" : "Nothing overdue", overdue > 0 ? AppTheme.DangerText : (Color?)null));
            foreach (var inv in invoices.Take(100))
            {
                int r = gridInvoices.Rows.Add(inv.InvoiceNumber, Fmt.Date(inv.IssueDate), Fmt.Date(inv.DueDate), string.IsNullOrWhiteSpace(inv.DispatchNumber) ? "—" : inv.DispatchNumber, $"₱{inv.NetAmount:N2}", inv.Status);
                gridInvoices.Rows[r].Tag = inv;
            }
            pnlInvoicesHost.Height = Math.Clamp(Dpi(38) + Math.Max(3, gridInvoices.Rows.Count) * Dpi(36) + Dpi(4), Dpi(150), Dpi(380));
        }

        private static ClientTripSummary SafeTripSummary(string name)
        {
            try { return MJdatabase.GetClientTripSummary(name); } catch { return new ClientTripSummary(); }
        }
        // ------------------------------------------------------------------ Saving
        private bool SaveClient() => SaveClient(confirm: true);
        private bool SaveClient(bool confirm)
        {
            string name = System.Text.RegularExpressions.Regex.Replace(txtClientName.Text.Trim(), @"\s+", " ");
            // Required fields cannot be empty or only spaces.
            // Nov 14: a Corporate client needs every company detail, the address too. An Individual client needs the person's full name,
            // a contact number and the drop-off address; email and TIN are optional.
            bool individual = IsIndividualType;
            var missing = new List<(string Label, TextBox Box)>();
            if (string.IsNullOrWhiteSpace(txtClientName.Text)) missing.Add((individual ? "Full name" : "Company name", txtClientName));
            if (!individual && string.IsNullOrWhiteSpace(txtContactPerson.Text)) missing.Add(("Contact person", txtContactPerson));
            if (string.IsNullOrWhiteSpace(txtContactNumber.Text)) missing.Add(("Contact number", txtContactNumber));
            if (!individual && string.IsNullOrWhiteSpace(txtEmail.Text)) missing.Add(("Email", txtEmail));
            if (string.IsNullOrWhiteSpace(txtClientAddress.Text)) missing.Add((individual ? "Drop-off address" : "Address", txtClientAddress));
            foreach (var t in new[] { txtClientName, txtContactPerson, txtContactNumber, txtEmail, txtClientAddress, txtClientTin }) { MissingInput.Clear(t); t.BackColor = AppTheme.InputBack; }
            if (missing.Count > 0)
            {
                // Dec 2: a bubble under the first empty box (no OK pop-up); every empty box gets the red outline
                foreach (var m in missing.Skip(1)) MissingInput.Mark(m.Box);
                MissingInput.Show(missing[0].Box, $"Please fill in the {missing[0].Label} (blank or spaces-only isn't accepted)." + (missing.Count > 1 ? $" Also needed: {string.Join(", ", missing.Skip(1).Select(m => m.Label))}." : ""), FindForm(), caption: "Check this field");
                return false;
            }
            var personBox = individual ? txtClientName : txtContactPerson;
            if (!InputRules.IsValidPersonName(personBox.Text))
            {
                personBox.BackColor = AppTheme.DangerSoft;
                MessageBox.Show(individual ? "The full name can only have letters, spaces, periods, hyphens and apostrophes (no digits)." : "The contact person's name can only have letters, spaces, periods, hyphens and apostrophes (no digits).", "Client", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                personBox.Focus();
                return false;
            }
            foreach (var accBox in new[] { txtAccountant1, txtAccountant2 })   // Nov 28: optional, the same name rule as the contact person
            {
                accBox.BackColor = AppTheme.InputBack;
                if (accBox.Text.Trim().Length > 0 && !InputRules.IsValidPersonName(accBox.Text))
                {
                    accBox.BackColor = AppTheme.DangerSoft;
                    MessageBox.Show("An accountant's name can only have letters, spaces, periods, hyphens and apostrophes (no digits).", "Client", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    accBox.Focus();
                    return false;
                }
            }
            string tinDigits = new string(txtClientTin.Text.Where(char.IsDigit).ToArray());
            if (!individual && tinDigits.Length == 0)
            {
                MissingInput.Show(txtClientTin, "The client's TIN is required (e.g. 006-896-371-000). It is printed on the statement and the invoice.", FindForm(), caption: "Check this field");
                return false;
            }
            string? tinProblem = InputRules.TinProblem(txtClientTin.Text);
            if (tinProblem != null)
            {
                MissingInput.Show(txtClientTin, tinProblem, FindForm(), caption: "Check this field", isFilled: () => InputRules.TinProblem(txtClientTin.Text) == null && !string.IsNullOrWhiteSpace(txtClientTin.Text));
                return false;
            }
            string email = txtEmail.Text.Trim();
            string? emailProblem = InputRules.EmailProblem(email);
            if (emailProblem != null)
            {
                MissingInput.Show(txtEmail, emailProblem, FindForm(), caption: "Check this field", isFilled: () => InputRules.EmailProblem(txtEmail.Text) == null && !string.IsNullOrWhiteSpace(txtEmail.Text));
                return false;
            }
            string phone = InputRules.Tidy(txtContactNumber.Text);
            string? phoneProblem = InputRules.PhoneProblem(phone);   // Nov 17: 11 digits starting with 09
            if (phoneProblem != null)
            {
                MissingInput.Show(txtContactNumber, phoneProblem, FindForm(), caption: "Check this field", isFilled: () => InputRules.PhoneProblem(txtContactNumber.Text) == null && !string.IsNullOrWhiteSpace(txtContactNumber.Text));
                return false;
            }
            var clash = allClients.FirstOrDefault(c => string.Equals(System.Text.RegularExpressions.Regex.Replace(c.CompanyName.Trim(), @"\s+", " "), name, StringComparison.OrdinalIgnoreCase) && (isNewClient || selectedClient == null || c.Id != selectedClient.Id));
            if (clash != null)
            {
                MessageBox.Show($"A client named \"{clash.CompanyName}\" already exists{(clash.IsActive ? "" : " (archived — restore it from Master Data → Archive instead)")}. Open that client instead, or use a different name.", "Client Already Exists", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtClientName.Focus();
                return false;
            }
            if (confirm)
            {
                string ask = isNewClient ? $"Are you sure you want to add the new client \"{name}\"?" : $"Are you sure you want to save the changes to \"{name}\"?";
                if (MessageBox.Show(ask, isNewClient ? "Add client" : "Update client", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
            }
            if (!ConfirmNoStoresOrRoutes(name, individual)) return false;   // Nov 17: asked last, after every field check passed
            if (!ConfirmStoresWithoutAddress(name, individual)) return false;   // Nov 17: stores with a blank address are listed
            try
            {
                if (!isNewClient && selectedClient != null && !string.Equals(selectedClient.CompanyName.Trim(), name, StringComparison.Ordinal))
                {
                    var renameOk = MessageBox.Show(
                        $"Rename \"{selectedClient.CompanyName}\" to \"{name}\"?\n\nIts stores, routes, orders, statements and invoices move to the new name too.",
                        "Rename client", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (renameOk != DialogResult.Yes) return false;
                    MJdatabase.RenameClient(selectedClient.CompanyName, name);
                }
                var client = isNewClient || selectedClient == null ? new ClientCompany() : selectedClient;
                client.CompanyName = name;
                client.TIN = txtClientTin.Text.Trim();
                client.Address = InputRules.Tidy(txtClientAddress.Text);
                client.ContactNumber = phone;
                client.Email = email;
                client.ContactPerson = InputRules.Tidy(individual ? name : txtContactPerson.Text);   // an Individual client is its own contact
                client.ClientType = individual ? ClientTypes.Individual : ClientTypes.Corporate;
                client.Accountant1 = InputRules.Tidy(txtAccountant1.Text);
                client.Accountant2 = InputRules.Tidy(txtAccountant2.Text);
                var extraValues = GridLayoutStore.ReadValues(client.ExtraFieldsJson);
                foreach (var kv in customFieldBoxes) extraValues[kv.Key] = kv.Value.Text.Trim();
                client.ExtraFieldsJson = GridLayoutStore.WriteValues(extraValues);
                var sp = NameHelper.SplitFullName(client.ContactPerson);
                client.ContactPersonLastName = sp.LastName;
                client.ContactPersonFirstName = sp.FirstName;
                client.ContactPersonMiddleName = sp.MiddleName;
                MJdatabase.SaveClient(client);
                bool wasNew = isNewClient;
                // Nov 6: the stores and routes typed for a new client are saved now, with the client.
                if (individual) storesRoutes?.ClearPending();   // an Individual client's one store is made by the save itself
                int pendStores = storesRoutes?.PendingStoreCount ?? 0, pendRoutes = storesRoutes?.PendingRouteCount ?? 0;
                string? pendErr = wasNew && storesRoutes != null && storesRoutes.HasPending ? storesRoutes.SavePending(name) : null;
                isDirty = false;
                LoadClients();
                var saved = allClients.FirstOrDefault(c => string.Equals(c.CompanyName.Trim(), name, StringComparison.OrdinalIgnoreCase)) ?? client;
                isNewClient = false;
                BindClient(saved);
                ToastHelper.ShowToast(this, wasNew ? $"Client \"{name}\" created" + (pendStores + pendRoutes > 0 ? (Features.On(Features.DeliveryRoutes) ? $" with {pendStores} store(s) and {pendRoutes} route(s)" : $" with {pendStores} store(s)") : "") : $"Client \"{name}\" saved", ToastType.Success);
                if (pendErr != null) MessageBox.Show($"The client was created, but some stores or routes could not be saved:\n\n{pendErr}\n\nAdd them again in Stores & delivery routes.", "Client", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return true;
            }
            catch (Exception ex)
            { ErrLog.Error("ClientManagementView", ex); 
                MessageBox.Show("Couldn't save the client: " + ex.Message, "Client", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }
        /// <summary>Nov 17: a Corporate client with no company stores and no delivery routes (and none waiting to be saved) cannot be used for dispatches
        /// and statements yet. Asks once; "No" is the default and sends the user back to the store entry. Returns true to carry on saving.</summary>
        private bool ConfirmNoStoresOrRoutes(string name, bool individual)
        {
            if (individual || storesRoutes == null) return true;   // an Individual client gets its one IND store from the save itself
            bool isNew = isNewClient || selectedClient == null;
            if (isNew)
            {
                if (storesRoutes.HasPending) return true;
            }
            else
            {
                try
                {
                    string existing = selectedClient!.CompanyName;
                    if (MJdatabase.GetClientStores(existing).Count > 0 || (Features.On(Features.DeliveryRoutes) && MJdatabase.GetDeliveryRoutesByClient(existing, true).Count > 0)) return true;   // Nov 19: routes only count while they are switched on
                }
                catch (Exception ex) { ErrLog.Swallowed(ex); return true; }   // cannot tell, so do not get in the way of the save
            }
            string shown = name.Length > 0 ? name : "This client";
            if (!Features.On(Features.DeliveryRoutes))
            {
                // Nov 19: delivery routes are off, so only stores are mentioned
                string msg2 = storesRoutes.HasTypedStore
                    ? $"{shown} has no company stores yet.\n\nA store was typed in the Stores section below but not added yet. Click \"+ Add store\" first so it is kept.\n\nSave the client without stores and add them later?"
                    : $"{shown} has no company stores yet.\n\nWe recommend adding the company stores now (in the Stores section below), so the client can be used for dispatches and statements.\n\nSave the client without stores and add them later?";
                if (MessageBox.Show(msg2, "No stores yet", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes) return true;
                storesRoutes.FocusStoreEntry();
                return false;
            }
            string msg = storesRoutes.HasTypedStore
                ? $"{shown} has no company stores and no delivery routes yet.\n\nA store was typed in the Stores and routes section below but not added yet. Click \"+ Add store\" first so it is kept.\n\nSave the client without stores and routes and add them later?"
                : $"{shown} has no company stores and no delivery routes yet.\n\nWe recommend adding the company stores and delivery routes now (in the Stores and routes section below), so the client can be used for dispatches and statements.\n\nSave the client without stores and routes and add them later?";
            if (MessageBox.Show(msg, "No stores or delivery routes yet", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes) return true;
            storesRoutes.FocusStoreEntry();
            return false;
        }
        /// <summary>
        /// Nov 17: a Corporate client with company stores that have no address lists them before saving. The address stays optional:
        /// Yes saves anyway, No (the default) goes back so the addresses can be typed in the store table.
        /// </summary>
        private bool ConfirmStoresWithoutAddress(string name, bool individual)
        {
            if (individual || storesRoutes == null) return true;   // an Individual client's one IND store uses the drop-off address
            List<string> missing;
            try
            {
                missing = isNewClient || selectedClient == null
                    ? storesRoutes.PendingStoresWithoutAddress()
                    : MJdatabase.GetClientStores(selectedClient.CompanyName).Where(s => string.IsNullOrWhiteSpace(s.Address))
                        .Select(s => (s.IsGeneratedCode || string.IsNullOrWhiteSpace(s.StoreCode) ? "(no code)" : s.StoreCode.Trim()) + " – " + (s.StoreName ?? "").Trim()).ToList();
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); return true; }   // cannot tell, so do not get in the way of the save
            if (missing.Count == 0) return true;
            string shown = name.Length > 0 ? name : "This client";
            string list = string.Join("\n", missing.Take(12).Select(m => "• " + m)) + (missing.Count > 12 ? $"\n• … and {missing.Count - 12} more" : "");
            string msg = $"{shown} has {missing.Count} store{(missing.Count == 1 ? "" : "s")} with no address:\n\n{list}\n\n" +
                         "The address is shown on trip reports and store details. Save anyway and type the address" + (missing.Count == 1 ? "" : "es") + " later in the store table?";
            if (MessageBox.Show(FindForm(), msg, "Stores without an address", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes) return true;
            lblSaveState.Text = "Not saved: type the store addresses in the store table, then save";
            lblSaveState.ForeColor = AppTheme.WarningText;
            return false;
        }

        private void DeleteClient()
        {
            if (selectedClient == null || isNewClient) return;
            SetClientActive(selectedClient, !selectedClient.IsActive);
        }
        /// <summary>Archive for clients: hides them from new orders but keeps every store, order, invoice and payment.</summary>
        private void SetClientActive(ClientCompany client, bool active)
        {
            string name = client.CompanyName;
            string msg = active
                ? $"Are you sure you want to restore \"{name}\"?\n\nIt will be offered again for new loading orders and dispatches."
                : $"Are you sure you want to archive \"{name}\"?\n\n{MJdatabase.DeletePolicyNote("Clients")}\nYou can restore it at any time.";
            if (MessageBox.Show(msg, active ? "Restore client" : "Archive client", MessageBoxButtons.YesNo, active ? MessageBoxIcon.Question : MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try
            {
                MJdatabase.SetClientActive(name, active);
                LoadClients();
                var fresh = allClients.FirstOrDefault(c => string.Equals(c.CompanyName, name, StringComparison.OrdinalIgnoreCase));
                if (pnlProfilePage.Visible && fresh != null && selectedClient != null && string.Equals(selectedClient.CompanyName, name, StringComparison.OrdinalIgnoreCase)) BindClient(fresh);
                ToastHelper.ShowToast(this, active ? $"\"{name}\" restored" : $"\"{name}\" archived — its history is kept", active ? ToastType.Success : ToastType.Info);
            }
            catch (Exception ex)
            { ErrLog.Error("ClientManagementView", ex); 
                MessageBox.Show("Couldn't change the client's status: " + ex.Message, "Client", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        // ------------------------------------------------------------------ Stores
        private void SaveStoreRow(int rowIndex)
        {
            if (isBinding || rowIndex < 0 || rowIndex >= currentStores.Count || selectedClient == null) return;
            var store = currentStores[rowIndex];
            store.ClientCompanyName = selectedClient.CompanyName;
            store.ClientId = selectedClient.Id;
            store.StoreCode = (store.StoreCode ?? "").Trim();
            if (string.Equals(store.StoreCode, MJdatabase.NoCodeText, StringComparison.OrdinalIgnoreCase)) store.StoreCode = "";
            store.StoreName = (store.StoreName ?? "").Trim();
            store.Address = MJdatabase.CleanStoreText(store.Address);
            if (store.StoreName.Length == 0)
            {
                lblSaveState.Text = "Type a store name to save this row";   // the code is optional: a blank one is made on save
                lblSaveState.ForeColor = AppTheme.WarningText;
                return;
            }
            var sameCode = store.StoreCode.Length == 0 ? null : currentStores.FirstOrDefault(o => !ReferenceEquals(o, store) && string.Equals((o.StoreCode ?? "").Trim(), store.StoreCode, StringComparison.OrdinalIgnoreCase));
            if (sameCode != null)
            {
                MessageBox.Show($"Store code {store.StoreCode} is already used by \"{sameCode.StoreName}\". Each store needs its own code.", "Stores", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            // Nov 17: the question lists what changes (old → new); nothing changed = nothing to ask or save.
            string changes = DescribeStoreChanges(store, out bool anyChange);
            if (!anyChange) { lblSaveState.Text = "No change to save"; lblSaveState.ForeColor = AppTheme.TextMuted; return; }
            string storeLabel = store.StoreCode.Length == 0 ? store.StoreName : store.StoreCode + " - " + store.StoreName;
            string noAddress = string.IsNullOrWhiteSpace(store.Address) ? "\n\n⚠ This store has no address. You can save it now and type the address later." : "";
            if (MessageBox.Show(FindForm(), $"Save the changes to store \"{storeLabel}\"?\n\n{changes}{noAddress}", "Confirm store change", MessageBoxButtons.YesNo,
                    noAddress.Length > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Question) != DialogResult.Yes)
            {
                BeginInvoke(new Action(() => LoadClientBranches(selectedClient.CompanyName)));
                lblSaveState.Text = "Store change not saved";
                lblSaveState.ForeColor = AppTheme.TextMuted;
                return;
            }
            try
            {
                string? routeProblem = MJdatabase.SaveClientStore(store);
                gridBranches.Invalidate();   // a blank code was made on save: show it as (no code)
                lblSaveState.Text = routeProblem ?? $"Store saved {DateTime.Now:hh:mm tt}";
                lblSaveState.ForeColor = routeProblem == null ? AppTheme.SuccessText : AppTheme.WarningText;
            }
            catch (Exception ex)
            { ErrLog.Error("ClientManagementView", ex); 
                MessageBox.Show("Couldn't save the store: " + ex.Message, "Stores", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LoadClientBranches(selectedClient.CompanyName);
            }
        }

        /// <summary>Nov 17: "Store code: 20000 → 20001" lines for what differs from the saved store (a new row lists what was typed).</summary>
        private string DescribeStoreChanges(ClientStore store, out bool anyChange)
        {
            ClientStore? saved = null;
            try { if (store.Id > 0 && selectedClient != null) saved = MJdatabase.GetClientStores(selectedClient.CompanyName).FirstOrDefault(s => s.Id == store.Id); }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
            string Show(string? v) => string.IsNullOrWhiteSpace(v) ? "(blank)" : v.Trim();
            string ShowCode(ClientStore s) => s.IsGeneratedCode || string.IsNullOrWhiteSpace(s.StoreCode) ? "(no code)" : s.StoreCode.Trim();
            var lines = new List<string>();
            if (saved == null)
            {
                lines.Add($"New store: {Show(store.StoreName)}" + (store.StoreCode.Length > 0 ? $" (code {store.StoreCode})" : ""));
                if (!string.IsNullOrWhiteSpace(store.Address)) lines.Add($"Address: {store.Address.Trim()}");
                anyChange = true;
                return string.Join("\n", lines);
            }
            string newCode = store.StoreCode.Length == 0 ? ShowCode(saved) : store.StoreCode;
            if (!string.Equals(ShowCode(saved), newCode, StringComparison.OrdinalIgnoreCase)) lines.Add($"Store code: {ShowCode(saved)} → {newCode}");
            if (!string.Equals((saved.StoreName ?? "").Trim(), store.StoreName, StringComparison.Ordinal)) lines.Add($"Store name: {Show(saved.StoreName)} → {Show(store.StoreName)}");
            if (!string.Equals(MJdatabase.CleanStoreText(saved.Address), store.Address ?? "", StringComparison.Ordinal)) lines.Add($"Address: {Show(saved.Address)} → {Show(store.Address)}");
            bool extra = !string.Equals(saved.ExtraFieldsJson ?? "", store.ExtraFieldsJson ?? "", StringComparison.Ordinal);
            if (extra && lines.Count == 0) lines.Add("Other store details were changed.");
            anyChange = lines.Count > 0;
            return string.Join("\n", lines);
        }

        private void AddNewBranchRow()
        {
            if (selectedClient == null || isNewClient)
            {
                QuietBox.Show("Create the client first, then add its stores.", "Stores", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // A blank row: nothing is saved (and no code is made up) until both the store code and the store name are typed.
            var blank = currentStores.FirstOrDefault(st => st.Id <= 0 && string.IsNullOrWhiteSpace(st.StoreCode) && string.IsNullOrWhiteSpace(st.StoreName));
            if (blank == null)
            {
                blank = new ClientStore { ClientId = selectedClient.Id, ClientCompanyName = selectedClient.CompanyName, StoreCode = "", StoreName = "", DestinationRoute = "" };
                // Bind a new list object: the table keeps a position tracker per list object, and one made when the list
                // was empty stays at position -1 (a plain list never tells it about the new row), which crashed here
                // ("Index -1 does not have a value") when adding the first store of a client.
                currentStores = new List<ClientStore>(currentStores) { blank };
                isBinding = true;
                gridBranches.DataSource = null;
                gridBranches.DataSource = currentStores;
                FillStoreCustomCells();
                isBinding = false;
                SizeStoresGrid();
            }
            int idx = currentStores.IndexOf(blank);
            if (idx >= 0 && idx < gridBranches.Rows.Count)
            {
                gridBranches.CurrentCell = gridBranches.Rows[idx].Cells["StoreCode"];
                gridBranches.BeginEdit(true);
            }
            lblSaveState.Text = "New store: type its name — it saves once the name is filled in (the code and the address are optional; a blank code is made for you)";
            lblSaveState.ForeColor = AppTheme.TextMuted;
        }

        /// <summary>Archives a store (never deletes it): it leaves this list and its route, and past orders keep its name.</summary>
        private void ArchiveBranchRow(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= currentStores.Count || selectedClient == null) return;
            var store = currentStores[rowIndex];

            if (store.Id <= 0)
            {
                // A new row that was never saved: just take it away.
                currentStores.RemoveAt(rowIndex);
                LoadClientBranches(selectedClient.CompanyName);
                return;
            }
            string label = string.IsNullOrWhiteSpace(store.StoreCode) ? store.StoreName : $"{store.StoreCode} - {store.StoreName}";
            var res = MessageBox.Show($"Are you sure you want to archive store \"{label}\"?\n\n{MJdatabase.DeletePolicyNote("ClientStores")}\nYou can restore it from Master Data → Archive.", "Archive store", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (res != DialogResult.Yes) return;
            try
            {
                MJdatabase.ArchiveClientStore(store.Id);
                ToastHelper.ShowToast(this, $"\"{store.StoreName}\" archived", ToastType.Info);
            }
            catch (Exception ex) { ErrLog.Error("ClientManagementView", ex); MessageBox.Show(ex.Message, "Archive store", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            LoadClientBranches(selectedClient.CompanyName);
        }

        // ------------------------------------------------------------------ Table customization
        private void InitializeTableLayouts()
        {
            clientListDefaults = GridLayoutStore.DefaultsFrom(gridClients, lockedKeys: new[] { "CompanyName" });
            clientListPrefs = GridLayoutStore.Load(ClientsListKey, clientListDefaults);
            GridLayoutStore.Apply(gridClients, clientListPrefs, p => new DataGridViewTextBoxColumn { HeaderText = p.Header, FillWeight = 100, MinimumWidth = Dpi(80), ReadOnly = true });
            storeDefaults = GridLayoutStore.DefaultsFrom(gridBranches, lockedKeys: new[] { "StoreName" }, excludeKeys: new[] { "Actions" });
            storePrefs = GridLayoutStore.Load(StoresKey, storeDefaults);
            GridLayoutStore.Apply(gridBranches, storePrefs, p => new DataGridViewTextBoxColumn
            {
                HeaderText = p.Header,
                FillWeight = 100,
                MinimumWidth = Dpi(90),
                DefaultCellStyle = new DataGridViewCellStyle { BackColor = Pal.C(254, 252, 232), ForeColor = Pal.C(15, 23, 42) }
            });
            RebuildCustomClientFields();
        }
        private void CustomizeClientList()
        {
            using var dlg = new TableCustomizeDialog("Customize the clients table",
                "Pick the columns to show, rename or reorder them, or add your own columns. Values for your own columns are filled in on each client's profile.",
                clientListPrefs, clientListDefaults, allowCustom: true);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            clientListPrefs = dlg.Result;
            GridLayoutStore.Save(ClientsListKey, clientListPrefs);
            GridLayoutStore.Apply(gridClients, clientListPrefs, p => new DataGridViewTextBoxColumn { HeaderText = p.Header, FillWeight = 100, MinimumWidth = Dpi(80), ReadOnly = true });
            FillClientCustomCells();
            RebuildCustomClientFields();
            ToastHelper.ShowToast(this, "Clients table layout saved", ToastType.Success);
        }
        private void CustomizeStoresTable()
        {
            if (!Features.On(Features.StoreTableEditHeader)) return; // the column edit header is switched off in Settings
            using var dlg = new TableCustomizeDialog("Customize the stores table",
                "Pick the columns to show, rename or reorder them, or add your own (e.g. Store manager, Contact #, Opening hours). Type values straight into the table.",
                storePrefs, storeDefaults, allowCustom: true);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            storePrefs = dlg.Result;
            GridLayoutStore.Save(StoresKey, storePrefs);
            isBinding = true;
            GridLayoutStore.Apply(gridBranches, storePrefs, p => new DataGridViewTextBoxColumn
            {
                HeaderText = p.Header,
                FillWeight = 100,
                MinimumWidth = Dpi(90),
                DefaultCellStyle = new DataGridViewCellStyle { BackColor = Pal.C(254, 252, 232), ForeColor = Pal.C(15, 23, 42) }
            });
            FillStoreCustomCells();
            isBinding = false;
            ToastHelper.ShowToast(this, "Stores table layout saved", ToastType.Success);
        }
        private void FillClientCustomCells()
        {
            var customCols = gridClients.Columns.Cast<DataGridViewColumn>().Where(c => c.Name.StartsWith(GridLayoutStore.CustomPrefix, StringComparison.Ordinal)).ToList();
            if (customCols.Count == 0) return;
            foreach (DataGridViewRow row in gridClients.Rows)
            {
                if (row.DataBoundItem is not ClientRow cr) continue;
                var values = GridLayoutStore.ReadValues(cr.Client.ExtraFieldsJson);
                foreach (var c in customCols) row.Cells[c.Index].Value = values.TryGetValue(c.Name, out var v) ? v : "";
            }
        }
        private void FillStoreCustomCells()
        {
            var customCols = gridBranches.Columns.Cast<DataGridViewColumn>().Where(c => c.Name.StartsWith(GridLayoutStore.CustomPrefix, StringComparison.Ordinal)).ToList();
            if (customCols.Count == 0) return;
            bool was = isBinding;
            isBinding = true;
            for (int i = 0; i < gridBranches.Rows.Count && i < currentStores.Count; i++)
            {
                var values = GridLayoutStore.ReadValues(currentStores[i].ExtraFieldsJson);
                foreach (var c in customCols) gridBranches.Rows[i].Cells[c.Index].Value = values.TryGetValue(c.Name, out var v) ? v : "";
            }
            isBinding = was;
        }
        /// <summary>The client's own custom fields (from the clients table layout) as inputs on the profile.</summary>
        private void RebuildCustomClientFields()
        {
            var custom = clientListPrefs.Where(p => p.Custom).ToList();
            var current = customFieldBoxes.ToDictionary(kv => kv.Key, kv => kv.Value.Text);
            pnlCustomFields.SuspendLayout();
            foreach (Control c in pnlCustomFields.Controls.Cast<Control>().ToList()) { pnlCustomFields.Controls.Remove(c); c.Dispose(); }
            customFieldBoxes.Clear();
            if (custom.Count == 0)
            {
                pnlCustomFields.Visible = false;
                pnlCustomFields.Height = 0;
                pnlCustomFields.ResumeLayout(true);
                return;
            }
            int cols = 3;
            int rows = (custom.Count + cols - 1) / cols;
            var lbl = new Label { Dock = DockStyle.Top, Height = Dpi(30), Text = "Your custom fields", Font = new Font("Segoe UI Semibold", 9.5F), ForeColor = AppTheme.TextPrimary, TextAlign = ContentAlignment.BottomLeft };
            var tbl = new TableLayoutPanel { Dock = DockStyle.Top, Height = rows * Dpi(66), ColumnCount = cols, RowCount = rows, BackColor = AppTheme.Surface };
            for (int c = 0; c < cols; c++) tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / cols));
            for (int r = 0; r < rows; r++) tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi(66)));
            for (int i = 0; i < custom.Count; i++)
            {
                var p = custom[i];
                var box = new TextBox { Font = new Font("Segoe UI", 10.5F), Text = current.TryGetValue(p.Key, out var v) ? v : "" };
                box.TextChanged += (s, e) => MarkDirty();
                customFieldBoxes[p.Key] = box;
                tbl.Controls.Add(Field(p.Header, box), i % cols, i / cols);
            }
            pnlCustomFields.Controls.Add(tbl);
            pnlCustomFields.Controls.Add(lbl);
            pnlCustomFields.Height = Dpi(30) + rows * Dpi(66);
            pnlCustomFields.Visible = true;
            pnlCustomFields.ResumeLayout(true);
            if (selectedClient != null && !isNewClient)
            {
                bool was = isBinding;
                isBinding = true;
                var extra = GridLayoutStore.ReadValues(selectedClient.ExtraFieldsJson);
                foreach (var kv in customFieldBoxes) kv.Value.Text = extra.TryGetValue(kv.Key, out var val) ? val : kv.Value.Text;
                isBinding = was;
            }
        }
        // ------------------------------------------------------------------ Helpers
        private void TxtClientTin_TextChanged(object? sender, EventArgs e) => InputRules.FormatTinBox(txtClientTin);

        private void CopyText(string text)
        {
            try
            {
                Clipboard.SetText(text);
                ToastHelper.ShowToast(this, "Copied", ToastType.Success);
            }
            catch (System.Exception swx4) { ErrLog.Swallowed(swx4); }
        }
    }
}
