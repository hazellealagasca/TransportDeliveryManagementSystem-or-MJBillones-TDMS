using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Forms
{
    public class RescheduleDeliveryDialog : Form
    {
        private readonly Delivery? delivery;
        private readonly SpecialTrip? specialTrip;
        private readonly bool isSpecialTrip;

        private DateTimePicker dtpNewDate = null!;
        private TextBox txtNewTime = null!;
        private Button btnPickTime = null!;
        private ComboBox cbTruck = null!;
        private ComboBox cbDriver = null!;
        private ComboBox cbAide = null!;
        private ComboBox cbReason = null!;
        private TextBox txtNotes = null!;
        private Button btnConfirm = null!;
        private Button btnCancel = null!;

        private List<Truck> availableTrucks = new List<Truck>();
        private List<Crew> availableDrivers = new List<Crew>();
        private List<Crew> availableAides = new List<Crew>();

        private Button btnAides = null!;
        private readonly ToolTip aideTip = new ToolTip { InitialDelay = 300, ShowAlways = true };
        /// <summary>Aides ticked in the picker; empty = keep the current aides.</summary>
        private readonly List<Crew> chosenAides = new List<Crew>();
        private void ShowAidePicker()
        {
            var list = new CheckedListBox { CheckOnClick = true, BorderStyle = BorderStyle.None, IntegralHeight = false, Font = new Font("Segoe UI", 9.5F), BackColor = AppTheme.Surface, ForeColor = AppTheme.TextPrimary, Width = Math.Max(btnAides.Width, (int)(260 * DeviceDpi / 96f)), Height = (int)(Math.Min(10, Math.Max(3, availableAides.Count)) * 24 * DeviceDpi / 96f) };
            var current = new HashSet<int>(chosenAides.Select(a => a.Id));
            if (current.Count == 0)
            {
                if (isSpecialTrip) foreach (var id in specialTrip!.AllAideIds) current.Add(id);
                else foreach (var c in MJdatabase.GetDeliveryCrewIds(delivery!)) if (c.CrewId != delivery!.DriverId) current.Add(c.CrewId);
            }
            foreach (var a in availableAides) list.Items.Add(a.FullName, current.Contains(a.Id));
            var host = new ToolStripControlHost(list) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = list.Size };
            var drop = new ToolStripDropDown { Padding = new Padding(1), AutoClose = true, BackColor = AppTheme.Border };
            drop.Items.Add(host);
            drop.Closed += (s, e) =>
            {
                chosenAides.Clear();
                for (int i = 0; i < list.Items.Count; i++) if (list.GetItemChecked(i)) chosenAides.Add(availableAides[i]);
                var keep = new HashSet<int>(isSpecialTrip ? specialTrip!.AllAideIds : MJdatabase.GetDeliveryCrewIds(delivery!).Where(c => c.CrewId != delivery!.DriverId).Select(c => c.CrewId));
                if (chosenAides.Count == 0 || keep.SetEquals(chosenAides.Select(a => a.Id))) { chosenAides.Clear(); btnAides.Text = "Keep current aides  ▾"; }
                else btnAides.Text = chosenAides.Count == 1 ? $"{chosenAides[0].FullName}  ▾" : $"{chosenAides.Count} aides selected  ▾";
                aideTip.SetToolTip(btnAides, chosenAides.Count == 0 ? "Keeps the aides already on this order" : string.Join("\n", chosenAides.Select(a => a.FullName)));
            };
            drop.Show(btnAides, new Point(0, btnAides.Height));
        }
        public DateTime RescheduledDate { get; private set; }
        public string RescheduledTime { get; private set; } = "";
        public string RescheduledStatus => "Rescheduled";
        public int? RescheduledTruckId { get; private set; }
        public string? RescheduledTruckInfo { get; private set; }
        public int? RescheduledDriverId { get; private set; }
        public string? RescheduledDriverName { get; private set; }
        public int? RescheduledAideId { get; private set; }
        public string? RescheduledAideName { get; private set; }

        public RescheduleDeliveryDialog(Delivery targetDelivery)
        {
            delivery = targetDelivery ?? throw new ArgumentNullException(nameof(targetDelivery));
            specialTrip = null;
            isSpecialTrip = false;
            InitializeCustomComponent();
            LoadResources();
            UIThemeHelper.ApplyTheme(this);
        }

        public RescheduleDeliveryDialog(SpecialTrip targetSpecialTrip)
        {
            specialTrip = targetSpecialTrip ?? throw new ArgumentNullException(nameof(targetSpecialTrip));
            delivery = null;
            isSpecialTrip = true;
            InitializeCustomComponent();
            LoadResources();
            UIThemeHelper.ApplyTheme(this);
        }

        private void InitializeCustomComponent()
        {
            string orderRef = isSpecialTrip ? specialTrip!.OrderReference : delivery!.DispatchNumber;
            string clientName = isSpecialTrip ? (specialTrip!.Company ?? "") : (delivery!.ClientName ?? "");

            this.Text = isSpecialTrip ? $"Reschedule special trip {orderRef}" : $"Reschedule dispatch #{orderRef}";
            // Laid out in 96-dpi pixels: let Windows scale the whole window on high-DPI screens so nothing is cut off.
            this.AutoScaleMode = AutoScaleMode.None;
            this.Size = new Size(740, 800);
            this.MinimumSize = new Size(700, 520);
            // Never taller than the screen; the body scrolls if needed.
            this.Load += (s, e) =>
            {
                float k = DeviceDpi / 96f;
                if (k > 1.01f) { MinimumSize = Size.Empty; Scale(new SizeF(k, k)); }
                var wa = Screen.FromControl(this).WorkingArea;
                if (Height > wa.Height - 16) Height = wa.Height - 16;
                if (Width > wa.Width - 16) Width = wa.Width - 16;
                Top = Math.Max(wa.Top + 8, Top);
            };
            // Centring happens after Load, so keep the whole window (and its buttons) above the taskbar once it is shown.
            this.Shown += (s, e) =>
            {
                var wa = Screen.FromControl(this).WorkingArea;
                if (Height > wa.Height - 16) Height = wa.Height - 16;
                if (Bottom > wa.Bottom - 8) Top = Math.Max(wa.Top + 8, wa.Bottom - 8 - Height);
                if (Top < wa.Top + 8) Top = wa.Top + 8;
                if (Right > wa.Right - 8) Left = Math.Max(wa.Left + 8, wa.Right - 8 - Width);
            };
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Pal.C(248, 250, 252);
            this.Font = new Font("Segoe UI", 9F);

            Panel pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = Pal.C(15, 23, 42),
                Padding = new Padding(24, 14, 24, 14)
            };

            Label lblTitle = new Label
            {
                Text = isSpecialTrip ? "📅 Reschedule special trip" : "📅 Reschedule dispatch order",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = Pal.White,
                Location = new Point(20, 12),
                AutoSize = true
            };

            Label lblSubtitle = new Label
            {
                Text = $"Change the date, departure time, truck or crew for {clientName}.",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Pal.C(148, 163, 184),
                Location = new Point(20, 40),
                AutoSize = true
            };

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSubtitle);

            Panel pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24, 14, 24, 14),
                AutoScroll = true
            };

            Panel pnlInfo = new Panel
            {
                Location = new Point(24, 10),
                Size = new Size(670, 142),
                BackColor = Pal.C(241, 245, 249),
                BorderStyle = BorderStyle.FixedSingle
            };

            Label lblInfoOrder = new Label
            {
                Text = isSpecialTrip
                    ? $"Special Trip: {specialTrip!.OrderReference}   |   Service Type: {specialTrip.ServiceType}"
                    : $"Dispatch Order: #{delivery!.DispatchNumber}",
                Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold),
                ForeColor = Pal.C(15, 23, 42),
                Location = new Point(14, 10),
                MaximumSize = new Size(640, 22),
                AutoEllipsis = true,
                AutoSize = true
            };

            Label lblInfoClient = new Label
            {
                Text = isSpecialTrip
                    ? $"Company / Client: {specialTrip!.Company}   |   Destination: {specialTrip.Address}"
                    : $"Client: {delivery!.ClientName}" + (Features.On(Features.DeliveryRoutes) ? $"   |   Route: {delivery.CleanRouteDisplay}" : ""),   // Nov 19: no route while delivery routes are off
                Font = new Font("Segoe UI", 9F),
                ForeColor = Pal.C(51, 65, 85),
                Location = new Point(14, 34),
                MaximumSize = new Size(640, 22),
                AutoEllipsis = true,
                AutoSize = true
            };

            Label lblInfoCargo = new Label
            {
                Text = isSpecialTrip
                    ? $"Assigned Truck: {(!string.IsNullOrWhiteSpace(specialTrip!.TruckPlate) ? specialTrip.TruckPlate : "Unassigned")}"
                    : $"Crates: {delivery!.TotalCrates:N0} ({delivery.CargoType})   |   Truck: {(!string.IsNullOrWhiteSpace(delivery.TruckInfo) ? delivery.TruckInfo : "Unassigned")}",
                Font = new Font("Segoe UI", 9F),
                ForeColor = Pal.C(51, 65, 85),
                Location = new Point(14, 58),
                MaximumSize = new Size(640, 22),
                AutoEllipsis = true,
                AutoSize = true
            };

            DateTime curDate = isSpecialTrip ? specialTrip!.DispatchDate : delivery!.DispatchDate;
            string curTime = isSpecialTrip ? (specialTrip!.DepartureTime ?? "") : (delivery!.DepartureTime ?? "");

            Label lblInfoCurDate = new Label
            {
                Text = $"Now scheduled: {Fmt.Date(curDate)} at {curTime}",
                Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold),
                ForeColor = Pal.C(194, 65, 12),
                Location = new Point(14, 82),
                MaximumSize = new Size(640, 22),
                AutoEllipsis = true,
                AutoSize = true
            };

            string curStatus = isSpecialTrip ? specialTrip!.Status : delivery!.Status;
            string curDriver = isSpecialTrip ? (specialTrip!.DriverName ?? "") : (delivery!.DriverName ?? "");
            string curAide = isSpecialTrip ? (specialTrip!.AideName ?? "") : (delivery!.AideName ?? "");

            Label lblInfoStatus = new Label
            {
                Text = $"Status: {curStatus}   |   Driver: {(!string.IsNullOrWhiteSpace(curDriver) ? curDriver : "Unassigned")}   |   Aide: {(!string.IsNullOrWhiteSpace(curAide) ? curAide : "Unassigned")}",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Italic),
                ForeColor = Pal.C(100, 116, 139),
                Location = new Point(14, 108),
                MaximumSize = new Size(640, 22),
                AutoEllipsis = true,
                AutoSize = true
            };

            pnlInfo.Controls.AddRange(new Control[] { lblInfoOrder, lblInfoClient, lblInfoCargo, lblInfoCurDate, lblInfoStatus });

            Label lblNewDate = new Label
            {
                Text = "New date *",
                Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold),
                ForeColor = Pal.C(30, 41, 59),
                Location = new Point(24, 164),
                AutoSize = true
            };

            dtpNewDate = new DateTimePicker
            {
                Location = new Point(24, 188),
                Size = new Size(260, 28),
                Format = DateTimePickerFormat.Custom, CustomFormat = Fmt.DateFormat,
                Font = new Font("Segoe UI", 9.5F),
                Value = curDate > DateTime.MinValue ? curDate : DateTime.Today
            };

            Label lblNewTime = new Label
            {
                Text = "New departure time *",
                Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold),
                ForeColor = Pal.C(30, 41, 59),
                Location = new Point(300, 164),
                AutoSize = true
            };

            txtNewTime = new TextBox
            {
                Location = new Point(300, 188),
                Size = new Size(260, 28),
                Font = new Font("Segoe UI", 9.5F),
                MaxLength = 20,
                Text = curTime
            };

            btnPickTime = new Button
            {
                Text = "⏰ Time picker",
                Location = new Point(570, 187),
                Size = new Size(124, 30),
                BackColor = Pal.C(30, 58, 138),
                ForeColor = Pal.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnPickTime.FlatAppearance.BorderSize = 0;
            try { UIThemeHelper.SetButtonRole(btnPickTime, "secondary"); } catch (Exception ex) { ErrLog.Swallowed(ex); }
            btnPickTime.Click += (s, e) =>
            {
                string? picked = AnalogClockTimePickerDialog.ShowTimePicker(this, txtNewTime.Text);
                if (!string.IsNullOrEmpty(picked))
                {
                    txtNewTime.Text = picked;
                }
            };

            Panel pnlResources = new Panel
            {
                Location = new Point(24, 228),
                Size = new Size(670, 136),
                BackColor = Pal.C(248, 250, 252),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(12)
            };

            Label lblResTitle = new Label
            {
                Text = "🚚 Truck and crew (optional: leave as “Keep current” to keep them)",
                Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold),
                ForeColor = Pal.C(30, 41, 59),
                Location = new Point(12, 10),
                AutoSize = true
            };

            Label lblTrk = new Label
            {
                Text = "Truck",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Pal.C(71, 85, 105),
                Location = new Point(12, 38),
                AutoSize = true
            };

            cbTruck = new ComboBox
            {
                Location = new Point(12, 60),
                Size = new Size(204, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9F)
            };

            Label lblDrv = new Label
            {
                Text = "Driver",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Pal.C(71, 85, 105),
                Location = new Point(230, 38),
                AutoSize = true
            };

            cbDriver = new ComboBox
            {
                Location = new Point(230, 60),
                Size = new Size(204, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9F)
            };

            Label lblAid = new Label
            {
                Text = "Aides",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Pal.C(71, 85, 105),
                Location = new Point(446, 38),
                AutoSize = true
            };

            cbAide = new ComboBox
            {
                Location = new Point(446, 60),
                Size = new Size(208, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9F)
            };

            Label lblResHint = new Label
            {
                Text = "Note: Selecting a specific truck, driver, or aide will update that assignment upon confirmation.",
                Font = new Font("Segoe UI", 8F, FontStyle.Italic),
                ForeColor = Pal.C(100, 116, 139),
                Location = new Point(12, 98),
                AutoSize = true
            };

            // Several aides can ride on one trip: a button opens a tick list instead of a single-choice box.
            lblAid.Text = "Aides (one or more)";
            cbAide.Visible = false;
            btnAides = new Button { Location = cbAide.Location, Size = new Size(cbAide.Width, cbAide.Height + 2), Text = "Keep current aides  ▾", TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, Font = UITheme.ButtonFont("Segoe UI"), Cursor = Cursors.Hand, UseMnemonic = false, AutoEllipsis = true };
            btnAides.FlatAppearance.BorderColor = Pal.C(203, 213, 225);
            btnAides.Click += (s, e) => ShowAidePicker();
            lblResHint.Text = "Picking another truck, driver or aides changes them when you confirm. Type in the truck or driver box to search.";
            // Type to search (item 0 is "Keep current"; item n is availableTrucks[n - 1] / availableDrivers[n - 1]). Items and order are untouched.
            SearchPicker.Attach(cbTruck, i => i == 0 ? (cbTruck.Items.Count > 0 ? cbTruck.Items[0]?.ToString() ?? "" : "") : i - 1 < availableTrucks.Count ? $"{availableTrucks[i - 1].PlateNumber} {availableTrucks[i - 1].TruckType}" : "");
            SearchPicker.Attach(cbDriver, i => i == 0 ? (cbDriver.Items.Count > 0 ? cbDriver.Items[0]?.ToString() ?? "" : "") : i - 1 < availableDrivers.Count ? availableDrivers[i - 1].FullName : "");
            pnlResources.Controls.AddRange(new Control[]
            {
                lblResTitle,
                lblTrk, cbTruck,
                lblDrv, cbDriver,
                lblAid, cbAide, btnAides,
                lblResHint
            });

            Label lblReason = new Label
            {
                Text = "Reason for rescheduling *",
                Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold),
                ForeColor = Pal.C(30, 41, 59),
                Location = new Point(24, 376),
                AutoSize = true
            };

            cbReason = new ComboBox
            {
                Location = new Point(24, 400),
                Size = new Size(670, 28),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5F)
            };
            cbReason.Items.AddRange(new object[]
            {
                "Adverse Weather / Typhoon Advisory",
                "Vehicle Mechanical Breakdown / Repair",
                "Client Request / Store Postponement",
                "Driver / Crew Emergency or Sickness",
                "Road Closure / Route Inaccessible",
                "Crate Loading Delay / Depot Congestion",
                "Customer Delivery Window Shift",
                "Other Reason (Specify in notes below)"
            });
            cbReason.SelectedIndex = 0;

            Label lblNotes = new Label
            {
                Text = "Remarks (optional)",
                Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold),
                ForeColor = Pal.C(30, 41, 59),
                Location = new Point(24, 440),
                AutoSize = true
            };

            txtNotes = new TextBox
            {
                Location = new Point(24, 464),
                Size = new Size(670, 80),
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Segoe UI", 9.5F),
                MaxLength = 500
            };

            pnlBody.Controls.AddRange(new Control[]
            {
                pnlInfo,
                lblNewDate,
                dtpNewDate,
                lblNewTime,
                txtNewTime,
                btnPickTime,
                pnlResources,
                lblReason,
                cbReason,
                lblNotes,
                txtNotes
            });

            Panel pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 64,
                BackColor = Pal.C(241, 245, 249),
                Padding = new Padding(24, 12, 24, 12)
            };

            btnCancel = new Button
            {
                Text = "✕ Cancel",
                Location = new Point(390, 14),
                Size = new Size(120, 36),
                BackColor = Pal.White,
                ForeColor = Pal.C(71, 85, 105),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderColor = Pal.C(203, 213, 225);
            btnCancel.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

            btnConfirm = new Button
            {
                Text = "📅 Confirm reschedule",
                Location = new Point(520, 14),
                Size = new Size(174, 36),
                BackColor = Pal.C(234, 88, 12),
                ForeColor = Pal.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnConfirm.FlatAppearance.BorderSize = 0;
            btnConfirm.Click += BtnConfirm_Click;

            pnlFooter.Controls.Add(btnCancel);
            pnlFooter.Controls.Add(btnConfirm);

            this.Controls.Add(pnlBody);
            this.Controls.Add(pnlFooter);
            this.Controls.Add(pnlHeader);
        }

        private void LoadResources()
        {
            try
            {
                availableTrucks = MJdatabase.GetTrucks().Where(t => t.Status == "Active" || t.Status == "Available").ToList();
                cbTruck.Items.Clear();
                string curTrkText = isSpecialTrip
                    ? (!string.IsNullOrWhiteSpace(specialTrip!.TruckPlate) ? $" ({specialTrip.TruckPlate})" : "")
                    : (!string.IsNullOrWhiteSpace(delivery!.TruckInfo) ? $" ({delivery.TruckInfo})" : "");
                cbTruck.Items.Add($"Keep current{curTrkText}");
                foreach (var trk in availableTrucks)
                {
                    cbTruck.Items.Add($"{trk.PlateNumber} [{trk.TruckType}]");
                }
                cbTruck.SelectedIndex = 0;

                var allCrew = MJdatabase.GetCrews().Where(c => c.IsActive).ToList();
                availableDrivers = allCrew.Where(c => c.Role.Equals("Driver", StringComparison.OrdinalIgnoreCase)).ToList();
                availableAides = allCrew.Where(c => !c.Role.Equals("Driver", StringComparison.OrdinalIgnoreCase)).ToList();

                cbDriver.Items.Clear();
                string curDrvText = isSpecialTrip
                    ? (!string.IsNullOrWhiteSpace(specialTrip!.DriverName) ? $" ({specialTrip.DriverName})" : "")
                    : (!string.IsNullOrWhiteSpace(delivery!.DriverName) ? $" ({delivery.DriverName})" : "");
                cbDriver.Items.Add($"Keep current{curDrvText}");
                foreach (var d in availableDrivers)
                {
                    cbDriver.Items.Add(d.FullName);
                }
                cbDriver.SelectedIndex = 0;

                cbAide.Items.Clear();
                string curAideText = isSpecialTrip
                    ? (!string.IsNullOrWhiteSpace(specialTrip!.AideName) ? $" ({specialTrip.AideName})" : "")
                    : (!string.IsNullOrWhiteSpace(delivery!.AideName) ? $" ({delivery.AideName})" : "");
                cbAide.Items.Add($"Keep current{curAideText}");
                foreach (var a in availableAides)
                {
                    cbAide.Items.Add(a.FullName);
                }
                cbAide.SelectedIndex = 0;
            }
            catch (System.Exception ex) { System.Diagnostics.Debug.WriteLine($"[RescheduleDialog] LoadResources error: {ex.Message}"); ErrLog.Swallowed(ex); }
        }

        private void BtnConfirm_Click(object? sender, EventArgs e)
        {
            DateTime newDate = dtpNewDate.Value.Date;
            string newTime = txtNewTime.Text.Trim();
            string selectedReason = cbReason.SelectedItem?.ToString() ?? "";
            string notes = txtNotes.Text.Trim();

            if (notes.Length > 500)
            {
                MissingInput.Mark(txtNotes, () => txtNotes.Text.Trim().Length <= 500); MessageBox.Show("Remarks / operational notes cannot exceed 500 characters.", "Check the input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtNotes.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(newTime) || !Regex.IsMatch(newTime, @"^(0?[1-9]|1[0-2]):[0-5][0-9]\s*(AM|PM)$", RegexOptions.IgnoreCase))
            {
                MessageBox.Show("Please enter or select a valid departure time (e.g. 08:00 AM).", "Invalid Departure Time", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtNewTime.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(selectedReason))
            {
                MessageBox.Show("Please select a reason for rescheduling.", "Reason Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cbReason.Focus();
                return;
            }

            if (selectedReason.StartsWith("Other") && string.IsNullOrWhiteSpace(notes))
            {
                MessageBox.Show("Please specify the exact reschedule reason in the remarks notes box.", "Specific Reason Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtNotes.Focus();
                return;
            }

            string currentAides = isSpecialTrip ? (specialTrip!.AideName ?? "") : (delivery!.AideName ?? "");
            bool hasCurrentAide = !string.IsNullOrWhiteSpace(currentAides) && !currentAides.Trim().Equals("None", StringComparison.OrdinalIgnoreCase) && !currentAides.Trim().Equals("Unassigned", StringComparison.OrdinalIgnoreCase);
            if (chosenAides.Count == 0 && !hasCurrentAide && cbAide.SelectedIndex <= 0)
            {
                MessageBox.Show("This trip has no aide yet. Please pick at least 1 aide / helper. Every driver needs an aide.", "Aide required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                btnAides?.Focus();
                return;
            }
            int? newTruckId = null;
            string? newTruckInfo = null;
            string? newTruckPlate = null;
            if (cbTruck.SelectedIndex > 0 && cbTruck.SelectedIndex - 1 < availableTrucks.Count)
            {
                var selTrk = availableTrucks[cbTruck.SelectedIndex - 1];
                newTruckId = selTrk.Id;
                newTruckInfo = $"{selTrk.PlateNumber} [{selTrk.TruckType}]";
                newTruckPlate = selTrk.PlateNumber;
            }

            int? newDriverId = null;
            string? newDriverName = null;
            if (cbDriver.SelectedIndex > 0 && cbDriver.SelectedIndex - 1 < availableDrivers.Count)
            {
                var selDrv = availableDrivers[cbDriver.SelectedIndex - 1];
                newDriverId = selDrv.Id;
                newDriverName = selDrv.FullName;
            }

            int? newAideId = null;
            string? newAideName = null;
            if (cbAide.SelectedIndex > 0 && cbAide.SelectedIndex - 1 < availableAides.Count)
            {
                var selAide = availableAides[cbAide.SelectedIndex - 1];
                newAideId = selAide.Id;
                newAideName = selAide.FullName;
            }

            string fullReason = string.IsNullOrWhiteSpace(notes) ? selectedReason : $"{selectedReason} - {notes}";

            string orderIdentifier = isSpecialTrip ? $"Special Trip '{specialTrip!.OrderReference}'" : $"Dispatch #{delivery!.DispatchNumber}";
            DateTime curDate = isSpecialTrip ? specialTrip!.DispatchDate : delivery!.DispatchDate;
            string curTime = isSpecialTrip ? (specialTrip!.DepartureTime ?? "") : (delivery!.DepartureTime ?? "");

            string confirmMsg = $"Are you sure you want to reschedule {orderIdentifier}?\n\n" +
                                $"From: {Fmt.Date(curDate)} ({curTime})\n" +
                                $"To:   {Fmt.Date(newDate)} ({newTime})\n" +
                                $"Reason: {fullReason}";

            var res = MessageBox.Show(confirmMsg, "Confirm Reschedule", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (res != DialogResult.Yes) return;

            string currentUser = SessionContext.ActiveUser?.Username ?? SessionContext.CurrentUsername;
            (bool Success, string Message) result;

            if (isSpecialTrip)
            {
                result = MJdatabase.RescheduleSpecialTrip(
                    specialTrip!.Id,
                    newDate,
                    newTime,
                    fullReason,
                    currentUser,
                    newTruckId,
                    newTruckPlate,
                    newDriverId,
                    newDriverName,
                    newAideId,
                    newAideName,
                    chosenAides.Count > 0 ? chosenAides.Select(a => (a.Id, a.FullName)).ToList() : null
                );
            }
            else
            {
                result = MJdatabase.RescheduleDelivery(
                    delivery!.Id,
                    newDate,
                    newTime,
                    fullReason,
                    currentUser,
                    newTruckId,
                    newTruckInfo,
                    newDriverId,
                    newDriverName,
                    newAideId,
                    newAideName,
                    chosenAides.Count > 0 ? chosenAides.Select(a => (a.Id, a.FullName)).ToList() : null
                );
            }

            if (result.Success)
            {
                RescheduledDate = newDate;
                RescheduledTime = newTime;
                RescheduledTruckId = newTruckId;
                RescheduledTruckInfo = newTruckInfo ?? newTruckPlate;
                RescheduledDriverId = newDriverId;
                RescheduledDriverName = newDriverName;
                RescheduledAideId = newAideId;
                RescheduledAideName = newAideName;

                QuietBox.Show(result.Message, "Reschedule Confirmed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            else
            {
                MessageBox.Show(result.Message, "Reschedule Blocked", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
