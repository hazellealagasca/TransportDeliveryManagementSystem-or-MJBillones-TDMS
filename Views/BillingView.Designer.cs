namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views
{
    partial class BillingView
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        private void InitializeComponent()
        {
            this.tblMasterContent = new System.Windows.Forms.TableLayoutPanel();
            this.pnlForm = new System.Windows.Forms.Panel();
            this.pnlFormHeaderBar = new System.Windows.Forms.Panel();
            this.pnlFormActionsBar = new System.Windows.Forms.Panel();
            this.pnlFormBody = new System.Windows.Forms.Panel();
            this.pnlClientSpacer = new System.Windows.Forms.Panel();
            this.pnlAmountsSpacer = new System.Windows.Forms.Panel();
            this.pnlGrossCol = new System.Windows.Forms.Panel();
            this.pnlFuelCol = new System.Windows.Forms.Panel();
            this.pnlNetDueSpacer = new System.Windows.Forms.Panel();
            this.pnlSaveSpacer = new System.Windows.Forms.Panel();
            this.pnlUpdateSpacer = new System.Windows.Forms.Panel();
            this.lblFormHeader = new System.Windows.Forms.Label();
            this.lblInvoiceNumber = new System.Windows.Forms.Label();
            this.txtInvoiceNumber = new System.Windows.Forms.TextBox();
            this.lblDel = new System.Windows.Forms.Label();
            this.cbDelivery = new System.Windows.Forms.ComboBox();
            this.lblLoadingSchedule = new System.Windows.Forms.Label();
            this.txtLoadingSchedule = new System.Windows.Forms.TextBox();
            this.lblClient = new System.Windows.Forms.Label();
            this.cbClient = new System.Windows.Forms.ComboBox();
            this.tblAmounts = new System.Windows.Forms.TableLayoutPanel();
            this.lblGross = new System.Windows.Forms.Label();
            this.lblFuel = new System.Windows.Forms.Label();
            this.numTotalAmount = new System.Windows.Forms.NumericUpDown();
            this.numFuel = new System.Windows.Forms.NumericUpDown();
            this.pnlNetDue = new System.Windows.Forms.Panel();
            this.lblNetAmount = new System.Windows.Forms.Label();
            this.lblDueDate = new System.Windows.Forms.Label();
            this.btnSave = new System.Windows.Forms.Button();
            this.tblUpdateDelete = new System.Windows.Forms.TableLayoutPanel();
            this.btnUpdate = new System.Windows.Forms.Button();
            this.btnDelete = new System.Windows.Forms.Button();
            this.btnClear = new System.Windows.Forms.Button();
            this.pnlGridCard = new System.Windows.Forms.Panel();
            this.pnlGridHeaderBar = new System.Windows.Forms.Panel();
            this.lblGridHeader = new System.Windows.Forms.Label();
            this.pnlGridActionsFlow = new System.Windows.Forms.FlowLayoutPanel();
            this.txtGridSearch = new System.Windows.Forms.TextBox();
            this.btnClearSearch = new System.Windows.Forms.Button();
            this.btnPrint = new System.Windows.Forms.Button();
            this.gridInvoices = new System.Windows.Forms.DataGridView();
            this.pnlSummary = new System.Windows.Forms.Panel();
            this.lblSummary = new System.Windows.Forms.Label();
            this.lblTariffMatch = new System.Windows.Forms.Label();
            this.tblMasterContent.SuspendLayout();
            this.pnlForm.SuspendLayout();
            this.pnlFormHeaderBar.SuspendLayout();
            this.pnlFormActionsBar.SuspendLayout();
            this.pnlFormBody.SuspendLayout();
            this.tblAmounts.SuspendLayout();
            this.pnlGrossCol.SuspendLayout();
            this.pnlFuelCol.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numTotalAmount)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numFuel)).BeginInit();
            this.pnlNetDue.SuspendLayout();
            this.tblUpdateDelete.SuspendLayout();
            this.pnlGridCard.SuspendLayout();
            this.pnlGridHeaderBar.SuspendLayout();
            this.pnlGridActionsFlow.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridInvoices)).BeginInit();
            this.pnlSummary.SuspendLayout();
            this.SuspendLayout();

            this.AutoScroll = false;
            this.AutoScrollMinSize = System.Drawing.Size.Empty;
            this.BackColor = System.Drawing.Color.FromArgb(241, 245, 249);
            this.Font = new System.Drawing.Font("Segoe UI", 10F);
            this.Padding = new System.Windows.Forms.Padding(16);
            this.Size = new System.Drawing.Size(1420, 820);

            this.tblMasterContent.ColumnCount = 2;
            this.tblMasterContent.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 600F));
            this.tblMasterContent.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tblMasterContent.Controls.Add(this.pnlForm, 0, 0);
            this.tblMasterContent.Controls.Add(this.pnlGridCard, 1, 0);
            this.tblMasterContent.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tblMasterContent.Location = new System.Drawing.Point(16, 16);
            this.tblMasterContent.Name = "tblMasterContent";
            this.tblMasterContent.RowCount = 1;
            this.tblMasterContent.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tblMasterContent.Size = new System.Drawing.Size(1388, 788);
            this.tblMasterContent.TabIndex = 1;

            this.pnlForm.AutoScroll = false;
            this.pnlForm.BackColor = System.Drawing.Color.White;
            this.pnlForm.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlForm.Location = new System.Drawing.Point(0, 0);
            this.pnlForm.Margin = new System.Windows.Forms.Padding(0, 0, 12, 0);
            this.pnlForm.Name = "pnlForm";
            this.pnlForm.Padding = new System.Windows.Forms.Padding(0);
            this.pnlForm.Size = new System.Drawing.Size(600, 788);
            this.pnlForm.TabIndex = 0;

            this.pnlFormHeaderBar.Controls.Add(this.lblFormHeader);
            this.pnlFormHeaderBar.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlFormHeaderBar.Location = new System.Drawing.Point(16, 16);
            this.pnlFormHeaderBar.Margin = new System.Windows.Forms.Padding(0, 0, 0, 10);
            this.pnlFormHeaderBar.Name = "pnlFormHeaderBar";
            this.pnlFormHeaderBar.Size = new System.Drawing.Size(600, 36);
            this.pnlFormHeaderBar.TabIndex = 0;

            this.lblFormHeader.AutoSize = true;
            this.lblFormHeader.Dock = System.Windows.Forms.DockStyle.Left;
            this.lblFormHeader.Font = new System.Drawing.Font("Segoe UI Semibold", 12F, System.Drawing.FontStyle.Bold);
            this.lblFormHeader.ForeColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.lblFormHeader.Location = new System.Drawing.Point(0, 6);
            this.lblFormHeader.Name = "lblFormHeader";
            this.lblFormHeader.Size = new System.Drawing.Size(185, 21);
            this.lblFormHeader.TabIndex = 0;
            this.lblFormHeader.Text = "Generate Service Invoice";

            this.lblInvoiceNumber.AutoSize = true;
            this.lblInvoiceNumber.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblInvoiceNumber.Font = new System.Drawing.Font("Segoe UI Semibold", 8.5F, System.Drawing.FontStyle.Bold);
            this.lblInvoiceNumber.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblInvoiceNumber.Location = new System.Drawing.Point(16, 4);
            this.lblInvoiceNumber.Name = "lblInvoiceNumber";
            this.lblInvoiceNumber.Padding = new System.Windows.Forms.Padding(0, 3, 0, 4);
            this.lblInvoiceNumber.Size = new System.Drawing.Size(185, 23);
            this.lblInvoiceNumber.TabIndex = 0;
            this.lblInvoiceNumber.Text = "Service Invoice No. *";

            this.txtInvoiceNumber.Dock = System.Windows.Forms.DockStyle.Top;
            this.txtInvoiceNumber.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.txtInvoiceNumber.Location = new System.Drawing.Point(16, 27);
            this.txtInvoiceNumber.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            this.txtInvoiceNumber.Name = "txtInvoiceNumber";
            this.txtInvoiceNumber.PlaceholderText = "Type the SI No. from the printed invoice (e.g. 2451)";
            this.txtInvoiceNumber.Size = new System.Drawing.Size(378, 27);
            this.txtInvoiceNumber.TabIndex = 1;

            this.lblDel.AutoSize = true;
            this.lblDel.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblDel.Font = new System.Drawing.Font("Segoe UI Semibold", 9.5F, System.Drawing.FontStyle.Bold);
            this.lblDel.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblDel.Location = new System.Drawing.Point(16, 44);
            this.lblDel.Name = "lblDel";
            this.lblDel.Padding = new System.Windows.Forms.Padding(0, 4, 0, 4);
            this.lblDel.Size = new System.Drawing.Size(167, 23);
            this.lblDel.TabIndex = 1;
            this.lblDel.Text = "Completed Delivery Trip *:";

            this.cbDelivery.Dock = System.Windows.Forms.DockStyle.Top;
            this.cbDelivery.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cbDelivery.Font = new System.Drawing.Font("Segoe UI", 9.5F);
            this.cbDelivery.FormattingEnabled = true;
            this.cbDelivery.Location = new System.Drawing.Point(16, 67);
            this.cbDelivery.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            this.cbDelivery.Name = "cbDelivery";
            this.cbDelivery.Size = new System.Drawing.Size(436, 25);
            this.cbDelivery.TabIndex = 2;
            this.cbDelivery.SelectedIndexChanged += new System.EventHandler(this.CbDelivery_SelectedIndexChanged);

            this.lblLoadingSchedule.AutoSize = true;
            this.lblLoadingSchedule.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblLoadingSchedule.Font = new System.Drawing.Font("Segoe UI Semibold", 9.5F, System.Drawing.FontStyle.Bold);
            this.lblLoadingSchedule.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblLoadingSchedule.Location = new System.Drawing.Point(16, 100);
            this.lblLoadingSchedule.Name = "lblLoadingSchedule";
            this.lblLoadingSchedule.Padding = new System.Windows.Forms.Padding(0, 4, 0, 4);
            this.lblLoadingSchedule.Size = new System.Drawing.Size(220, 23);
            this.lblLoadingSchedule.TabIndex = 3;
            this.lblLoadingSchedule.Text = "Completed trip report:";

            this.txtLoadingSchedule.Dock = System.Windows.Forms.DockStyle.Top;
            this.txtLoadingSchedule.Font = new System.Drawing.Font("Segoe UI", 9.5F);
            this.txtLoadingSchedule.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.txtLoadingSchedule.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.txtLoadingSchedule.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.txtLoadingSchedule.ReadOnly = true;
            this.txtLoadingSchedule.Location = new System.Drawing.Point(16, 123);
            this.txtLoadingSchedule.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            this.txtLoadingSchedule.Name = "txtLoadingSchedule";
            this.txtLoadingSchedule.PlaceholderText = "The completed trip report of the picked trip...";
            this.txtLoadingSchedule.Size = new System.Drawing.Size(436, 25);
            this.txtLoadingSchedule.TabIndex = 4;

            this.lblClient.AutoSize = true;
            this.lblClient.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblClient.Font = new System.Drawing.Font("Segoe UI Semibold", 9.5F, System.Drawing.FontStyle.Bold);
            this.lblClient.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblClient.Location = new System.Drawing.Point(16, 156);
            this.lblClient.Name = "lblClient";
            this.lblClient.Padding = new System.Windows.Forms.Padding(0, 4, 0, 4);
            this.lblClient.Size = new System.Drawing.Size(183, 23);
            this.lblClient.TabIndex = 5;
            this.lblClient.Text = "Billed Client / Client Name *:";

            this.cbClient.Dock = System.Windows.Forms.DockStyle.Top;
            this.cbClient.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDown;
            this.cbClient.Font = new System.Drawing.Font("Segoe UI", 9.5F);
            this.cbClient.FormattingEnabled = true;
            this.cbClient.Items.AddRange(new object[] {
            "Red Ribbon Bakeshop Inc.",
            "Red Ribbon Bakeshop",
            "Millenium FoodBite Corp.",
            "BCS Group of Companies",
            "Bestbake Inc.",
            "Richbake Inc."});
            this.cbClient.Location = new System.Drawing.Point(16, 179);
            this.cbClient.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            this.cbClient.Name = "cbClient";
            this.cbClient.Size = new System.Drawing.Size(436, 25);
            this.cbClient.TabIndex = 4;

            this.pnlClientSpacer.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlClientSpacer.Location = new System.Drawing.Point(16, 148);
            this.pnlClientSpacer.Name = "pnlClientSpacer";
            this.pnlClientSpacer.Size = new System.Drawing.Size(436, 8);
            this.pnlClientSpacer.TabIndex = 5;
            this.tblAmounts.AutoSize = true;
            this.tblAmounts.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.tblAmounts.ColumnCount = 2;
            this.tblAmounts.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.tblAmounts.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.tblAmounts.Controls.Add(this.pnlGrossCol, 0, 0);
            this.tblAmounts.Controls.Add(this.pnlFuelCol, 1, 0);
            this.tblAmounts.Dock = System.Windows.Forms.DockStyle.Top;
            this.tblAmounts.Location = new System.Drawing.Point(16, 156);
            this.tblAmounts.Margin = new System.Windows.Forms.Padding(0);
            this.tblAmounts.Name = "tblAmounts";
            this.tblAmounts.RowCount = 1;
            this.tblAmounts.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.tblAmounts.Size = new System.Drawing.Size(436, 68);
            this.tblAmounts.TabIndex = 6;
            this.pnlGrossCol.AutoSize = true;
            this.pnlGrossCol.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.pnlGrossCol.Controls.Add(this.numTotalAmount);
            this.pnlGrossCol.Controls.Add(this.lblGross);
            this.pnlGrossCol.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlGrossCol.Location = new System.Drawing.Point(0, 0);
            this.pnlGrossCol.Margin = new System.Windows.Forms.Padding(0, 0, 4, 0);
            this.pnlGrossCol.Name = "pnlGrossCol";
            this.pnlGrossCol.Size = new System.Drawing.Size(214, 68);
            this.pnlGrossCol.TabIndex = 0;
            this.lblGross.AutoSize = true;
            this.lblGross.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblGross.Font = new System.Drawing.Font("Segoe UI Semibold", 9.5F, System.Drawing.FontStyle.Bold);
            this.lblGross.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblGross.Location = new System.Drawing.Point(0, 0);
            this.lblGross.Margin = new System.Windows.Forms.Padding(0);
            this.lblGross.Name = "lblGross";
            this.lblGross.Padding = new System.Windows.Forms.Padding(0, 2, 0, 5);
            this.lblGross.Size = new System.Drawing.Size(142, 23);
            this.lblGross.TabIndex = 0;
            this.lblGross.Text = "Amount / freight tariff (₱) *:";
            this.numTotalAmount.DecimalPlaces = 2;
            this.numTotalAmount.Dock = System.Windows.Forms.DockStyle.Top;
            this.numTotalAmount.Font = new System.Drawing.Font("Segoe UI", 9.5F);
            this.numTotalAmount.Location = new System.Drawing.Point(0, 23);
            this.numTotalAmount.Margin = new System.Windows.Forms.Padding(0);
            this.numTotalAmount.Maximum = new decimal(new int[] { 100000000, 0, 0, 0 });
            this.numTotalAmount.Name = "numTotalAmount";
            this.numTotalAmount.Size = new System.Drawing.Size(214, 25);
            this.numTotalAmount.TabIndex = 1;
            this.numTotalAmount.ThousandsSeparator = true;
            this.numTotalAmount.ValueChanged += new System.EventHandler(this.RecalculateNet);
            this.pnlFuelCol.AutoSize = true;
            this.pnlFuelCol.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.pnlFuelCol.Controls.Add(this.numFuel);
            this.pnlFuelCol.Controls.Add(this.lblFuel);
            this.pnlFuelCol.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlFuelCol.Location = new System.Drawing.Point(218, 0);
            this.pnlFuelCol.Margin = new System.Windows.Forms.Padding(4, 0, 0, 0);
            this.pnlFuelCol.Name = "pnlFuelCol";
            this.pnlFuelCol.Size = new System.Drawing.Size(218, 68);
            this.pnlFuelCol.TabIndex = 1;
            this.lblFuel.AutoSize = true;
            this.lblFuel.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblFuel.Font = new System.Drawing.Font("Segoe UI Semibold", 9.5F, System.Drawing.FontStyle.Bold);
            this.lblFuel.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblFuel.Location = new System.Drawing.Point(0, 0);
            this.lblFuel.Margin = new System.Windows.Forms.Padding(0);
            this.lblFuel.Name = "lblFuel";
            this.lblFuel.Padding = new System.Windows.Forms.Padding(0, 2, 0, 5);
            this.lblFuel.Size = new System.Drawing.Size(167, 23);
            this.lblFuel.TabIndex = 0;
            this.lblFuel.Text = "Fuel surcharge (₱):";
            this.numFuel.DecimalPlaces = 2;
            this.numFuel.Dock = System.Windows.Forms.DockStyle.Top;
            this.numFuel.Font = new System.Drawing.Font("Segoe UI", 9.5F);
            this.numFuel.Location = new System.Drawing.Point(0, 23);
            this.numFuel.Margin = new System.Windows.Forms.Padding(0);
            this.numFuel.Maximum = new decimal(new int[] { 100000000, 0, 0, 0 });
            this.numFuel.Name = "numFuel";
            this.numFuel.Size = new System.Drawing.Size(218, 25);
            this.numFuel.TabIndex = 1;
            this.numFuel.ThousandsSeparator = true;
            this.numFuel.ValueChanged += new System.EventHandler(this.RecalculateNet);
            this.pnlAmountsSpacer.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlAmountsSpacer.Location = new System.Drawing.Point(16, 212);
            this.pnlAmountsSpacer.Name = "pnlAmountsSpacer";
            this.pnlAmountsSpacer.Size = new System.Drawing.Size(436, 8);
            this.pnlAmountsSpacer.TabIndex = 7;

            this.pnlNetDue.BackColor = System.Drawing.Color.FromArgb(238, 242, 255);
            this.pnlNetDue.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.pnlNetDue.Controls.Add(this.lblDueDate);
            this.pnlNetDue.Controls.Add(this.lblNetAmount);
            this.pnlNetDue.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlNetDue.Location = new System.Drawing.Point(16, 218);
            this.pnlNetDue.Margin = new System.Windows.Forms.Padding(0, 4, 0, 8);
            this.pnlNetDue.Name = "pnlNetDue";
            this.pnlNetDue.Padding = new System.Windows.Forms.Padding(12, 8, 12, 8);
            this.pnlNetDue.Size = new System.Drawing.Size(436, 66);
            this.pnlNetDue.TabIndex = 6;

            this.lblNetAmount.AutoSize = true;
            this.lblNetAmount.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblNetAmount.Font = new System.Drawing.Font("Segoe UI Semibold", 10.5F, System.Drawing.FontStyle.Bold);
            this.lblNetAmount.ForeColor = System.Drawing.Color.FromArgb(30, 64, 175);
            this.lblNetAmount.Location = new System.Drawing.Point(10, 6);
            this.lblNetAmount.Name = "lblNetAmount";
            this.lblNetAmount.Size = new System.Drawing.Size(216, 19);
            this.lblNetAmount.TabIndex = 0;
            this.lblNetAmount.Text = "Net Due Amount: PHP 8,500.00";

            this.lblDueDate.AutoSize = true;
            this.lblDueDate.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblDueDate.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Italic);
            this.lblDueDate.ForeColor = System.Drawing.Color.FromArgb(71, 85, 105);
            this.lblDueDate.Location = new System.Drawing.Point(10, 25);
            this.lblDueDate.Name = "lblDueDate";
            this.lblDueDate.Padding = new System.Windows.Forms.Padding(0, 2, 0, 0);
            this.lblDueDate.Size = new System.Drawing.Size(232, 17);
            this.lblDueDate.TabIndex = 1;
            this.lblDueDate.Text = "Payment Due Date (15 Days): 08/25/2026";

            this.pnlNetDueSpacer.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlNetDueSpacer.Location = new System.Drawing.Point(16, 274);
            this.pnlNetDueSpacer.Name = "pnlNetDueSpacer";
            this.pnlNetDueSpacer.Size = new System.Drawing.Size(436, 10);
            this.pnlNetDueSpacer.TabIndex = 7;

            this.btnSave.BackColor = System.Drawing.Color.FromArgb(13, 110, 253);
            this.btnSave.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnSave.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnSave.FlatAppearance.BorderSize = 0;
            this.btnSave.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnSave.Font = Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions.UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold);
            this.btnSave.ForeColor = System.Drawing.Color.White;
            this.btnSave.Location = new System.Drawing.Point(0, 0);
            this.btnSave.Margin = new System.Windows.Forms.Padding(0, 0, 3, 0);
            this.btnSave.Name = "btnSave";
            this.btnSave.Size = new System.Drawing.Size(190, 32);
            this.btnSave.TabIndex = 0;
            this.btnSave.Text = "📄 Issue invoice";
            this.btnSave.UseVisualStyleBackColor = false;
            this.btnSave.Click += new System.EventHandler(this.BtnSave_Click);

            this.pnlSaveSpacer.Size = new System.Drawing.Size(0, 0);
            this.pnlSaveSpacer.Visible = false;

            this.tblUpdateDelete.ColumnCount = 2;
            this.tblUpdateDelete.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.tblUpdateDelete.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.tblUpdateDelete.Controls.Add(this.btnSave, 0, 0);
            this.tblUpdateDelete.Controls.Add(this.btnUpdate, 1, 0);
            this.tblUpdateDelete.Dock = System.Windows.Forms.DockStyle.Top;
            this.tblUpdateDelete.Location = new System.Drawing.Point(12, 5);
            this.tblUpdateDelete.Margin = new System.Windows.Forms.Padding(0);
            this.tblUpdateDelete.Name = "tblUpdateDelete";
            this.tblUpdateDelete.RowCount = 1;
            this.tblUpdateDelete.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32F));
            this.tblUpdateDelete.Size = new System.Drawing.Size(386, 32);
            this.tblUpdateDelete.TabIndex = 0;

            this.btnUpdate.BackColor = System.Drawing.Color.FromArgb(25, 135, 84);
            this.btnUpdate.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnUpdate.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnUpdate.FlatAppearance.BorderSize = 0;
            this.btnUpdate.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnUpdate.Font = Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions.UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold);
            this.btnUpdate.ForeColor = System.Drawing.Color.White;
            this.btnUpdate.Location = new System.Drawing.Point(196, 0);
            this.btnUpdate.Margin = new System.Windows.Forms.Padding(3, 0, 0, 0);
            this.btnUpdate.Name = "btnUpdate";
            this.btnUpdate.Size = new System.Drawing.Size(190, 32);
            this.btnUpdate.TabIndex = 1;
            this.btnUpdate.Text = "✏️ Update invoice";
            this.btnUpdate.UseVisualStyleBackColor = false;
            this.btnUpdate.Click += new System.EventHandler(this.BtnUpdate_Click);

            this.btnDelete.Location = new System.Drawing.Point(0, 0);
            this.btnDelete.Name = "btnDelete";
            this.btnDelete.Size = new System.Drawing.Size(0, 0);
            this.btnDelete.TabIndex = 99;
            this.btnDelete.Visible = false;
            this.btnDelete.Click += new System.EventHandler(this.BtnDelete_Click);

            this.pnlUpdateSpacer.Size = new System.Drawing.Size(0, 0);
            this.pnlUpdateSpacer.Visible = false;

            this.btnClear.BackColor = System.Drawing.Color.FromArgb(241, 245, 249);
            this.btnClear.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnClear.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.btnClear.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(203, 213, 225);
            this.btnClear.FlatAppearance.BorderSize = 1;
            this.btnClear.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnClear.Font = Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions.UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold);
            this.btnClear.ForeColor = System.Drawing.Color.FromArgb(71, 85, 105);
            this.btnClear.Location = new System.Drawing.Point(12, 39);
            this.btnClear.Margin = new System.Windows.Forms.Padding(0);
            this.btnClear.Name = "btnClear";
            this.btnClear.Size = new System.Drawing.Size(386, 28);
            this.btnClear.TabIndex = 1;
            this.btnClear.Text = "🧹 Clear form";
            this.btnClear.UseVisualStyleBackColor = false;
            this.btnClear.Click += new System.EventHandler(this.BtnClear_Click);

            this.lblTariffMatch.AutoSize = true;
            this.lblTariffMatch.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblTariffMatch.Font = new System.Drawing.Font("Segoe UI Semibold", 8.5F, System.Drawing.FontStyle.Bold);
            this.lblTariffMatch.ForeColor = System.Drawing.Color.FromArgb(16, 185, 129);
            this.lblTariffMatch.Location = new System.Drawing.Point(16, 230);
            this.lblTariffMatch.Margin = new System.Windows.Forms.Padding(0, 2, 0, 4);
            this.lblTariffMatch.Name = "lblTariffMatch";
            this.lblTariffMatch.Padding = new System.Windows.Forms.Padding(4, 2, 4, 2);
            this.lblTariffMatch.Size = new System.Drawing.Size(448, 20);
            this.lblTariffMatch.TabIndex = 15;
            this.lblTariffMatch.Visible = false;

            this.pnlFormActionsBar.BackColor = System.Drawing.Color.White;
            this.pnlFormActionsBar.Controls.Add(this.btnClear);
            this.pnlFormActionsBar.Controls.Add(this.tblUpdateDelete);
            this.pnlFormActionsBar.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.pnlFormActionsBar.Location = new System.Drawing.Point(0, 714);
            this.pnlFormActionsBar.Name = "pnlFormActionsBar";
            this.pnlFormActionsBar.Padding = new System.Windows.Forms.Padding(12, 5, 12, 7);
            this.pnlFormActionsBar.Size = new System.Drawing.Size(600, 74);
            this.pnlFormActionsBar.TabIndex = 2;

            this.pnlFormBody.AutoScroll = true;
            this.pnlFormBody.BackColor = System.Drawing.Color.White;
            this.pnlFormBody.Controls.Add(this.lblTariffMatch);
            this.pnlFormBody.Controls.Add(this.pnlNetDueSpacer);
            this.pnlFormBody.Controls.Add(this.pnlNetDue);
            this.pnlFormBody.Controls.Add(this.pnlAmountsSpacer);
            this.pnlFormBody.Controls.Add(this.tblAmounts);
            this.pnlFormBody.Controls.Add(this.pnlClientSpacer);
            this.pnlFormBody.Controls.Add(this.cbClient);
            this.pnlFormBody.Controls.Add(this.lblClient);
            this.pnlFormBody.Controls.Add(this.txtLoadingSchedule);
            this.pnlFormBody.Controls.Add(this.lblLoadingSchedule);
            this.pnlFormBody.Controls.Add(this.cbDelivery);
            this.pnlFormBody.Controls.Add(this.lblDel);
            this.pnlFormBody.Controls.Add(this.txtInvoiceNumber);
            this.pnlFormBody.Controls.Add(this.lblInvoiceNumber);
            this.pnlFormBody.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlFormBody.Location = new System.Drawing.Point(0, 36);
            this.pnlFormBody.Name = "pnlFormBody";
            this.pnlFormBody.Padding = new System.Windows.Forms.Padding(16, 4, 16, 8);
            this.pnlFormBody.Size = new System.Drawing.Size(600, 678);
            this.pnlFormBody.TabIndex = 1;

            this.pnlForm.Controls.Add(this.pnlFormBody);
            this.pnlForm.Controls.Add(this.pnlFormActionsBar);
            this.pnlForm.Controls.Add(this.pnlFormHeaderBar);

            this.pnlGridCard.BackColor = System.Drawing.Color.White;
            this.pnlGridCard.Controls.Add(this.pnlSummary);
            this.pnlGridCard.Controls.Add(this.gridInvoices);
            this.pnlGridCard.Controls.Add(this.pnlGridHeaderBar);
            this.pnlGridCard.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlGridCard.Location = new System.Drawing.Point(410, 0);
            this.pnlGridCard.Margin = new System.Windows.Forms.Padding(0);
            this.pnlGridCard.MinimumSize = new System.Drawing.Size(480, 300);
            this.pnlGridCard.Name = "pnlGridCard";
            this.pnlGridCard.Padding = new System.Windows.Forms.Padding(16);
            this.pnlGridCard.Size = new System.Drawing.Size(978, 788);
            this.pnlGridCard.TabIndex = 1;

            this.pnlGridHeaderBar.AutoSize = true;
            this.pnlGridHeaderBar.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.pnlGridHeaderBar.Controls.Add(this.pnlGridActionsFlow);
            this.pnlGridHeaderBar.Controls.Add(this.lblGridHeader);
            this.pnlGridHeaderBar.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlGridHeaderBar.Location = new System.Drawing.Point(16, 16);
            this.pnlGridHeaderBar.Name = "pnlGridHeaderBar";
            this.pnlGridHeaderBar.Padding = new System.Windows.Forms.Padding(0, 0, 0, 10);
            this.pnlGridHeaderBar.Size = new System.Drawing.Size(876, 72);
            this.pnlGridHeaderBar.TabIndex = 0;

            this.lblGridHeader.AutoSize = true;
            this.lblGridHeader.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblGridHeader.Font = new System.Drawing.Font("Segoe UI Semibold", 11F, System.Drawing.FontStyle.Bold);
            this.lblGridHeader.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblGridHeader.Location = new System.Drawing.Point(0, 0);
            this.lblGridHeader.Name = "lblGridHeader";
            this.lblGridHeader.Padding = new System.Windows.Forms.Padding(0, 0, 0, 8);
            this.lblGridHeader.Size = new System.Drawing.Size(227, 28);
            this.lblGridHeader.TabIndex = 0;
            this.lblGridHeader.Text = "Issued Service Invoices Register";

            this.pnlGridActionsFlow.AutoSize = true;
            this.pnlGridActionsFlow.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.pnlGridActionsFlow.Controls.Add(this.txtGridSearch);
            this.pnlGridActionsFlow.Controls.Add(this.btnClearSearch);
            this.pnlGridActionsFlow.Controls.Add(this.btnPrint);
            this.pnlGridActionsFlow.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlGridActionsFlow.FlowDirection = System.Windows.Forms.FlowDirection.LeftToRight;
            this.pnlGridActionsFlow.Location = new System.Drawing.Point(0, 28);
            this.pnlGridActionsFlow.Margin = new System.Windows.Forms.Padding(0);
            this.pnlGridActionsFlow.Name = "pnlGridActionsFlow";
            this.pnlGridActionsFlow.Size = new System.Drawing.Size(876, 36);
            this.pnlGridActionsFlow.TabIndex = 1;
            this.pnlGridActionsFlow.WrapContents = true;

            this.txtGridSearch.Font = new System.Drawing.Font("Segoe UI", 9.5F);
            this.txtGridSearch.Location = new System.Drawing.Point(0, 4);
            this.txtGridSearch.Margin = new System.Windows.Forms.Padding(0, 4, 4, 4);
            this.txtGridSearch.MaxLength = 100;
            this.txtGridSearch.Name = "txtGridSearch";
            this.txtGridSearch.PlaceholderText = "🔍 Search SOA, invoice, client...";
            this.txtGridSearch.Size = new System.Drawing.Size(190, 24);
            this.txtGridSearch.TabIndex = 0;
            this.txtGridSearch.TextChanged += new System.EventHandler(this.TxtGridSearch_TextChanged);

            this.btnClearSearch.BackColor = System.Drawing.Color.FromArgb(241, 245, 249);
            this.btnClearSearch.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnClearSearch.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(203, 213, 225);
            this.btnClearSearch.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnClearSearch.Font = Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions.UITheme.ButtonFont("Segoe UI", FontStyle.Bold);
            this.btnClearSearch.ForeColor = System.Drawing.Color.FromArgb(100, 116, 139);
            this.btnClearSearch.Location = new System.Drawing.Point(198, 4);
            this.btnClearSearch.Margin = new System.Windows.Forms.Padding(4, 4, 8, 4);
            this.btnClearSearch.Name = "btnClearSearch";
            this.btnClearSearch.Size = new System.Drawing.Size(34, 28);
            this.btnClearSearch.TabIndex = 1;
            this.btnClearSearch.Text = "✖";
            this.btnClearSearch.UseVisualStyleBackColor = false;
            this.btnClearSearch.Click += new System.EventHandler(this.BtnClearSearch_Click);


            this.btnPrint.BackColor = System.Drawing.Color.FromArgb(71, 85, 105);
            this.btnPrint.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnPrint.FlatAppearance.BorderSize = 0;
            this.btnPrint.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnPrint.Font = Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions.UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold);
            this.btnPrint.ForeColor = System.Drawing.Color.White;
            this.btnPrint.Location = new System.Drawing.Point(396, 4);
            this.btnPrint.Margin = new System.Windows.Forms.Padding(4, 4, 0, 4);
            this.btnPrint.Name = "btnPrint";
            this.btnPrint.Size = new System.Drawing.Size(130, 28);
            this.btnPrint.TabIndex = 3;
            this.btnPrint.Text = "🖨️ Print report";
            this.btnPrint.UseVisualStyleBackColor = false;
            this.btnPrint.Click += new System.EventHandler(this.BtnPrint_Click);

            this.gridInvoices.AllowUserToAddRows = false;
            this.gridInvoices.AllowUserToDeleteRows = false;
            this.gridInvoices.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this.gridInvoices.BackgroundColor = System.Drawing.Color.White;
            this.gridInvoices.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.gridInvoices.ColumnHeadersHeight = 36;
            this.gridInvoices.Dock = System.Windows.Forms.DockStyle.Fill;
            this.gridInvoices.EnableHeadersVisualStyles = false;
            this.gridInvoices.Location = new System.Drawing.Point(16, 60);
            this.gridInvoices.MultiSelect = false;
            this.gridInvoices.Name = "gridInvoices";
            this.gridInvoices.ReadOnly = true;
            this.gridInvoices.RowHeadersVisible = false;
            this.gridInvoices.RowTemplate.Height = 32;
            this.gridInvoices.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.gridInvoices.Size = new System.Drawing.Size(876, 626);
            this.gridInvoices.TabIndex = 1;
            this.gridInvoices.SelectionChanged += new System.EventHandler(this.GridInvoices_SelectionChanged);

            this.pnlSummary.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.pnlSummary.Controls.Add(this.lblSummary);
            this.pnlSummary.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.pnlSummary.Location = new System.Drawing.Point(16, 694);
            this.pnlSummary.Name = "pnlSummary";
            this.pnlSummary.Padding = new System.Windows.Forms.Padding(12, 8, 12, 8);
            this.pnlSummary.Size = new System.Drawing.Size(876, 38);
            this.pnlSummary.TabIndex = 2;

            this.lblSummary.AutoSize = false;
            this.lblSummary.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblSummary.Font = new System.Drawing.Font("Segoe UI Semibold", 9.5F, System.Drawing.FontStyle.Bold);
            this.lblSummary.ForeColor = System.Drawing.Color.FromArgb(51, 65, 85);
            this.lblSummary.Location = new System.Drawing.Point(12, 8);
            this.lblSummary.Name = "lblSummary";
            this.lblSummary.Size = new System.Drawing.Size(852, 22);
            this.lblSummary.TabIndex = 0;
            this.lblSummary.Text = "Ready";
            this.lblSummary.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.Controls.Add(this.tblMasterContent);
            this.Name = "BillingView";
            this.pnlFormActionsBar.ResumeLayout(false);
            this.pnlFormBody.ResumeLayout(false);
            this.pnlFormBody.PerformLayout();
            this.tblMasterContent.ResumeLayout(false);
            this.pnlForm.ResumeLayout(false);
            this.pnlForm.PerformLayout();
            this.pnlFormHeaderBar.ResumeLayout(false);
            this.pnlFormHeaderBar.PerformLayout();
            this.tblAmounts.ResumeLayout(false);
            this.tblAmounts.PerformLayout();
            this.pnlGrossCol.ResumeLayout(false);
            this.pnlGrossCol.PerformLayout();
            this.pnlFuelCol.ResumeLayout(false);
            this.pnlFuelCol.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numTotalAmount)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numFuel)).EndInit();
            this.pnlNetDue.ResumeLayout(false);
            this.pnlNetDue.PerformLayout();
            this.tblUpdateDelete.ResumeLayout(false);
            this.pnlGridCard.ResumeLayout(false);
            this.pnlGridCard.PerformLayout();
            this.pnlGridHeaderBar.ResumeLayout(false);
            this.pnlGridHeaderBar.PerformLayout();
            this.pnlGridActionsFlow.ResumeLayout(false);
            this.pnlGridActionsFlow.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridInvoices)).EndInit();
            this.pnlSummary.ResumeLayout(false);
            this.pnlSummary.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel tblMasterContent;
        private System.Windows.Forms.Panel pnlForm;
        private System.Windows.Forms.Panel pnlFormHeaderBar;
        private System.Windows.Forms.Panel pnlFormActionsBar;
        private System.Windows.Forms.Panel pnlFormBody;
        private System.Windows.Forms.Panel pnlClientSpacer;
        private System.Windows.Forms.Panel pnlAmountsSpacer;
        private System.Windows.Forms.Panel pnlGrossCol;
        private System.Windows.Forms.Panel pnlFuelCol;
        private System.Windows.Forms.Panel pnlNetDueSpacer;
        private System.Windows.Forms.Panel pnlSaveSpacer;
        private System.Windows.Forms.Panel pnlUpdateSpacer;
        private System.Windows.Forms.Label lblFormHeader;
        private System.Windows.Forms.Label lblInvoiceNumber;
        private System.Windows.Forms.TextBox txtInvoiceNumber;
        private System.Windows.Forms.Label lblDel;
        private System.Windows.Forms.ComboBox cbDelivery;
        private System.Windows.Forms.Label lblLoadingSchedule;
        private System.Windows.Forms.TextBox txtLoadingSchedule;
        private System.Windows.Forms.Label lblClient;
        private System.Windows.Forms.ComboBox cbClient;
        private System.Windows.Forms.TableLayoutPanel tblAmounts;
        private System.Windows.Forms.Label lblGross;
        private System.Windows.Forms.Label lblFuel;
        private System.Windows.Forms.NumericUpDown numTotalAmount;
        private System.Windows.Forms.NumericUpDown numFuel;
        private System.Windows.Forms.Panel pnlNetDue;
        private System.Windows.Forms.Label lblNetAmount;
        private System.Windows.Forms.Label lblDueDate;
        private System.Windows.Forms.Button btnSave;
        private System.Windows.Forms.TableLayoutPanel tblUpdateDelete;
        private System.Windows.Forms.Button btnUpdate;
        private System.Windows.Forms.Button btnDelete;
        private System.Windows.Forms.Button btnClear;
        private System.Windows.Forms.Label lblTariffMatch;
        private System.Windows.Forms.Panel pnlGridCard;
        private System.Windows.Forms.Panel pnlGridHeaderBar;
        private System.Windows.Forms.Label lblGridHeader;
        private System.Windows.Forms.FlowLayoutPanel pnlGridActionsFlow;
        private System.Windows.Forms.TextBox txtGridSearch;
        private System.Windows.Forms.Button btnClearSearch;
        private System.Windows.Forms.Button btnPrint;
        private System.Windows.Forms.DataGridView gridInvoices;
        private System.Windows.Forms.Panel pnlSummary;
        private System.Windows.Forms.Label lblSummary;
    }
}
