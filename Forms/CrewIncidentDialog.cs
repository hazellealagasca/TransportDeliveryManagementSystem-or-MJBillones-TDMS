using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Forms
{
    /// <summary>
    /// Dec 7: "New crew incident report" (also edits an Open one). Crew member(s) involved, an optional related dispatch order, date and time, type,
    /// what happened, action taken and attachments. Saved as Open. "Complete" needs a resolution note and locks the report.
    /// </summary>
    public sealed class CrewIncidentDialog : Form
    {
        private readonly CrewIncident incident;
        private readonly bool isNew;
        private readonly int presetCrewId;
        private List<Crew> allCrew = new List<Crew>();
        private List<Delivery> allTrips = new List<Delivery>();
        private readonly List<Delivery> shown = new List<Delivery>();
        private readonly List<string> pendingFiles = new List<string>();
        private readonly Panel scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        private readonly FlowLayoutPanel flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top };
        private CheckedListBox clbCrew = null!;
        private ComboBox cbDispatch = null!, cbType = null!;
        private DateTimePicker dtp = null!;
        private TextBox txtWhat = null!, txtAction = null!, txtResolution = null!;
        private ListBox lstPending = null!;
        private AttachmentPanel? attach;
        private int D(int v) => (int)Math.Round(v * DeviceDpi / 96f);
        public int SavedId { get; private set; }
        // test access
        public CheckedListBox CrewBox => clbCrew;
        public ComboBox TypeBox => cbType;
        public TextBox WhatBox => txtWhat;
        public TextBox ResolutionBox => txtResolution;
        public Button CompleteButton { get; private set; } = null!;
        public Button SaveButton { get; private set; } = null!;

        /// <summary>Opens the form. incidentId 0 = a new report (crew pre-filled with presetCrewId); otherwise edits that Open report.</summary>
        public static bool ShowFor(IWin32Window? owner, int incidentId, int presetCrewId = 0)
        {
            using var dlg = new CrewIncidentDialog(incidentId, presetCrewId);
            return dlg.ShowDialog(owner) == DialogResult.OK;
        }

        public CrewIncidentDialog(int incidentId = 0, int presetCrewId = 0)
        {
            this.presetCrewId = presetCrewId;
            isNew = incidentId <= 0;
            incident = isNew ? new CrewIncident() : (MJdatabase.GetCrewIncidents(0, incidentId).FirstOrDefault() ?? new CrewIncident());
            if (!isNew && incident.Id <= 0) isNew = true;
            try { allCrew = MJdatabase.GetCrews().OrderBy(c => c.FullName).ToList(); } catch (Exception ex) { ErrLog.Swallowed(ex); }
            try { allTrips = MJdatabase.GetDeliveries().OrderByDescending(d => d.DispatchDate).ThenByDescending(d => d.Id).ToList(); } catch (Exception ex) { ErrLog.Swallowed(ex); }
            Text = isNew ? "New crew incident report" : $"Crew incident report {incident.ReportNo}";
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 9.5F);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.Sizable;
            ClientSize = new Size(D(640), D(780));
            MinimumSize = new Size(D(560), D(520));
            BackColor = AppTheme.Canvas;
            Build();
            try { ThemeManager.StyleWindowChrome(this); } catch (Exception ex) { ErrLog.Swallowed(ex); }
        }

        private Label L(string t) => new Label { Text = t, AutoSize = true, Font = new Font("Segoe UI Semibold", 9F), ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, D(10), 0, D(3)), UseMnemonic = false };

        private void Build()
        {
            int fw = D(580);
            scroll.Padding = new Padding(D(18), D(8), D(18), D(8));
            scroll.BackColor = AppTheme.Canvas;
            flow.BackColor = AppTheme.Canvas;
            flow.Width = fw;
            clbCrew = new CheckedListBox { Width = fw, Height = D(130), CheckOnClick = true, Font = new Font("Segoe UI", 10F), BorderStyle = BorderStyle.FixedSingle, BackColor = AppTheme.InputBack, ForeColor = AppTheme.TextPrimary, IntegralHeight = false };
            foreach (var c in allCrew)
            {
                int i = clbCrew.Items.Add(new CrewItem(c));
                if (incident.CrewIds.Contains(c.Id) || (isNew && c.Id == presetCrewId)) clbCrew.SetItemChecked(i, true);
            }
            clbCrew.ItemCheck += (s, e) => BeginInvoke(new Action(RefillDispatch));
            cbDispatch = new ComboBox { Width = fw, Font = new Font("Segoe UI", 10F), DropDownStyle = ComboBoxStyle.DropDown, AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems };
            dtp = new DateTimePicker { Width = D(260), Format = DateTimePickerFormat.Custom, CustomFormat = Fmt.DateFormat + " " + Fmt.TimeFormat, Font = new Font("Segoe UI", 10F) };
            dtp.CapAtToday();
            dtp.SetSafe(isNew ? DateTime.Now : incident.IncidentDate);
            cbType = new ComboBox { Width = D(260), Font = new Font("Segoe UI", 10F), DropDownStyle = ComboBoxStyle.DropDownList };
            cbType.Items.AddRange(MJdatabase.CrewIncidentTypes.Cast<object>().ToArray());
            if (!isNew) cbType.SelectedItem = MJdatabase.CrewIncidentTypes.FirstOrDefault(t => string.Equals(t, incident.Type, StringComparison.OrdinalIgnoreCase));
            txtWhat = new TextBox { Width = fw, Height = D(90), Multiline = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Segoe UI", 10F), BorderStyle = BorderStyle.FixedSingle, BackColor = AppTheme.InputBack, ForeColor = AppTheme.TextPrimary, Text = incident.Description };
            txtAction = new TextBox { Width = fw, Height = D(64), Multiline = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Segoe UI", 10F), BorderStyle = BorderStyle.FixedSingle, BackColor = AppTheme.InputBack, ForeColor = AppTheme.TextPrimary, Text = incident.ActionTaken };
            txtResolution = new TextBox { Width = fw, Height = D(64), Multiline = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Segoe UI", 10F), BorderStyle = BorderStyle.FixedSingle, BackColor = AppTheme.InputBack, ForeColor = AppTheme.TextPrimary, PlaceholderText = "How it was settled (needed to complete)", Text = incident.Resolution };
            RefillDispatch();
            if (!isNew && incident.DeliveryId > 0)
            {
                var d = shown.FirstOrDefault(x => x.Id == incident.DeliveryId) ?? allTrips.FirstOrDefault(x => x.Id == incident.DeliveryId);
                if (d != null) { if (!shown.Contains(d)) { shown.Add(d); cbDispatch.Items.Add(OrderText(d)); } cbDispatch.Text = OrderText(d); }
            }

            flow.Controls.Add(L("Crew member(s) involved *  (tick one or more)"));
            flow.Controls.Add(clbCrew);
            flow.Controls.Add(L("Related dispatch order (optional, type to search this person's orders)"));
            flow.Controls.Add(cbDispatch);
            flow.Controls.Add(L("Date and time *"));
            flow.Controls.Add(dtp);
            flow.Controls.Add(L("Type *"));
            flow.Controls.Add(cbType);
            flow.Controls.Add(L("What happened *"));
            flow.Controls.Add(txtWhat);
            flow.Controls.Add(L("Action taken (optional)"));
            flow.Controls.Add(txtAction);
            flow.Controls.Add(L("Attachments"));
            if (isNew)
            {
                lstPending = new ListBox { Width = fw, Height = D(80), Font = new Font("Segoe UI", 9F), BorderStyle = BorderStyle.FixedSingle, BackColor = AppTheme.Surface, ForeColor = AppTheme.TextPrimary, IntegralHeight = false };
                var bar = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, D(4), 0, 0) };
                bar.Controls.Add(ProfileKit.Button("Add files…", "secondary", (s, e) => PickFiles()));
                bar.Controls.Add(ProfileKit.Button("Remove selected", "secondary", (s, e) => { if (lstPending.SelectedIndex >= 0) { pendingFiles.RemoveAt(lstPending.SelectedIndex); RefreshPending(); } }));
                flow.Controls.Add(lstPending);
                flow.Controls.Add(bar);
                flow.Controls.Add(new Label { Text = "The files are attached right after the report is saved.", AutoSize = true, ForeColor = AppTheme.TextMuted, Font = new Font("Segoe UI", 8.75F) });
            }
            else
            {
                attach = new AttachmentPanel("Photo") { Width = fw, Height = D(220) };
                attach.SetOwner("CrewIncident", incident.Id, incident.ReportNo);
                flow.Controls.Add(attach);
                flow.Controls.Add(L("Resolution (needed to complete the report)"));
                flow.Controls.Add(txtResolution);
            }
            scroll.Controls.Add(flow);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = D(64), BackColor = AppTheme.Surface, Padding = new Padding(D(18), D(12), D(18), D(12)) };
            footer.Paint += (s, e) => { using var p = new Pen(AppTheme.Border); e.Graphics.DrawLine(p, 0, 0, footer.Width, 0); };
            var btnCancel = new Button { Text = "Cancel", Dock = DockStyle.Right, Width = D(100), Cursor = Cursors.Hand, DialogResult = DialogResult.Cancel };
            UIThemeHelper.SetButtonRole(btnCancel, "secondary");
            SaveButton = new Button { Text = isNew ? "Save report" : "Save changes", Dock = DockStyle.Right, Width = D(150), Cursor = Cursors.Hand };
            UIThemeHelper.SetButtonRole(SaveButton, "primary");
            SaveButton.Click += (s, e) => DoSave();
            CompleteButton = new Button { Text = "Complete", Dock = DockStyle.Left, Width = D(130), Cursor = Cursors.Hand, Visible = !isNew };
            UIThemeHelper.SetButtonRole(CompleteButton, "secondary");
            CompleteButton.Click += (s, e) => DoComplete();
            footer.Controls.Add(btnCancel);
            footer.Controls.Add(new Panel { Dock = DockStyle.Right, Width = D(8) });
            footer.Controls.Add(SaveButton);
            footer.Controls.Add(CompleteButton);
            CancelButton = btnCancel;
            Controls.Add(scroll);
            Controls.Add(footer);
        }

        private sealed class CrewItem
        {
            public readonly Crew Crew;
            public CrewItem(Crew c) { Crew = c; }
            public override string ToString() => $"{Crew.FullName}  ·  {(Crew.IsDriverRole ? "Driver" : "Aide")}{(Crew.IsActive ? "" : "  (inactive)")}";
        }

        private static string OrderText(Delivery d) => $"{d.DispatchNumber} · {d.ClientName} · {Fmt.Date(d.DispatchDate)}";

        private List<int> CheckedIds() => clbCrew.CheckedItems.Cast<CrewItem>().Select(i => i.Crew.Id).ToList();

        private static bool OnTrip(Delivery d, ICollection<int> ids) =>
            ids.Contains(d.DriverId) || ids.Contains(d.AideId) || (d.AideIds ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Any(x => int.TryParse(x.Trim(), out int n) && ids.Contains(n));

        /// <summary>The order list follows the ticked people: only the orders any of them worked.</summary>
        private void RefillDispatch()
        {
            if (cbDispatch == null || clbCrew == null) return;
            var keep = cbDispatch.Text;
            var ids = CheckedIds();
            shown.Clear();
            cbDispatch.Items.Clear();
            if (ids.Count > 0) foreach (var d in allTrips.Where(x => OnTrip(x, ids)).Take(300)) { shown.Add(d); cbDispatch.Items.Add(OrderText(d)); }
            cbDispatch.Text = shown.Any(d => OrderText(d) == keep) ? keep : "";
        }

        private Delivery? PickedDelivery()
        {
            string t = cbDispatch.Text.Trim();
            if (t.Length == 0) return null;
            return shown.FirstOrDefault(d => OrderText(d) == t) ?? shown.FirstOrDefault(d => string.Equals(d.DispatchNumber, t, StringComparison.OrdinalIgnoreCase));
        }

        private void PickFiles()
        {
            using var dlg = new OpenFileDialog { Title = "Attach files", Multiselect = true, Filter = "Documents and images|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff;*.pdf;*.doc;*.docx;*.xls;*.xlsx;*.csv;*.txt|All files|*.*" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            foreach (var f in dlg.FileNames)
            {
                string? why = MJdatabase.ValidateAttachmentFile(f);
                if (why != null) { MessageBox.Show(this, why, "Attachments", MessageBoxButtons.OK, MessageBoxIcon.Warning); continue; }
                if (!pendingFiles.Contains(f)) pendingFiles.Add(f);
            }
            RefreshPending();
        }
        private void RefreshPending() { lstPending.Items.Clear(); foreach (var f in pendingFiles) lstPending.Items.Add(System.IO.Path.GetFileName(f)); }

        // ------------------------------------------------------------------ rules (also used by the checks)
        /// <summary>The problems with a report, or null. Field: crew, when, type, what.</summary>
        public static (string Field, string Problem)? Validate(IList<int> crewIds, DateTime when, string type, string what)
        {
            if (crewIds == null || crewIds.Count == 0) return ("crew", "Pick at least one crew member involved.");
            if (when > DateTime.Now.AddMinutes(5)) return ("when", "The date and time of the incident can't be in the future.");
            if (string.IsNullOrWhiteSpace(type) || !MJdatabase.CrewIncidentTypes.Contains(type.Trim(), StringComparer.OrdinalIgnoreCase)) return ("type", "Pick the type of incident.");
            if (string.IsNullOrWhiteSpace(what)) return ("what", "Describe what happened.");
            return null;
        }

        /// <summary>Validates and saves (new = Open). Pending files are attached right after the save. Id is 0 with Field / Problem when refused.</summary>
        public static (int Id, string? Field, string? Problem) TrySave(CrewIncident ci, IList<int> crewIds, IList<string>? pendingFiles = null)
        {
            var bad = Validate(crewIds, ci.IncidentDate, ci.Type, ci.Description);
            if (bad != null) return (0, bad.Value.Field, bad.Value.Problem);
            try
            {
                bool wasNew = ci.Id <= 0;
                MJdatabase.SaveCrewIncident(ci, crewIds);
                if (wasNew && pendingFiles != null)
                    foreach (var f in pendingFiles)
                        try { MJdatabase.AddAttachment("CrewIncident", ci.Id, ci.ReportNo, f, "Photo"); } catch (Exception ex) { ErrLog.Swallowed(ex); }
                return (ci.Id, null, null);
            }
            catch (InvalidOperationException ex) { return (0, null, ex.Message); }
        }

        /// <summary>Saves any edits, then completes the report with the resolution (locks it). Refused without a resolution.</summary>
        public static (bool Ok, string? Field, string? Problem) TryComplete(CrewIncident ci, IList<int> crewIds, string resolution)
        {
            if (string.IsNullOrWhiteSpace(resolution)) return (false, "resolution", "A resolution note is required to complete the report.");
            var saved = TrySave(ci, crewIds);
            if (saved.Id == 0) return (false, saved.Field, saved.Problem);
            try { MJdatabase.CompleteCrewIncident(ci.Id, resolution); return (true, null, null); }
            catch (InvalidOperationException ex) { return (false, null, ex.Message); }
        }

        private void Fill()
        {
            incident.IncidentDate = dtp.Value;
            incident.Type = cbType.SelectedItem?.ToString() ?? "";
            incident.Description = txtWhat.Text;
            incident.ActionTaken = txtAction.Text;
            incident.DeliveryId = PickedDelivery()?.Id ?? 0;
        }

        private bool Refuse(string? field, string? problem)
        {
            Control? target = field switch { "crew" => clbCrew, "when" => dtp, "type" => cbType, "what" => txtWhat, "resolution" => txtResolution, _ => null };
            if (target != null && !target.IsDisposed) MissingInput.Show(target, problem ?? "Please check the report.", this);
            else MessageBox.Show(this, problem ?? "Couldn't save.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        private void DoSave()
        {
            Fill();
            if (cbDispatch.Text.Trim().Length > 0 && PickedDelivery() == null) { Refuse("", "That order isn't one of the ticked people's dispatch orders. Pick one from the list or clear the box."); return; }
            var r = TrySave(incident, CheckedIds(), isNew ? pendingFiles : null);
            if (r.Id == 0) { Refuse(r.Field, r.Problem); return; }
            SavedId = r.Id;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void DoComplete()
        {
            Fill();
            if (txtResolution.Text.Trim().Length == 0) { Refuse("resolution", "A resolution note is required to complete the report."); return; }
            if (MessageBox.Show(this, $"Are you sure you want to complete {incident.ReportNo}?\n\nOnce completed the report is locked and can't be edited.", "Complete report", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            var r = TryComplete(incident, CheckedIds(), txtResolution.Text);
            if (!r.Ok) { Refuse(r.Field, r.Problem); return; }
            SavedId = incident.Id;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    /// <summary>
    /// Dec 7: read-only "Incident details" window for a trip incident or a crew incident report: order # (a link to the dispatch details), date and time,
    /// crew involved, type, what happened, action taken, damaged crates, attachments, status and resolution.
    /// </summary>
    public sealed class IncidentDetailsDialog : Form
    {
        private readonly CrewIncident? crewIncident;
        private readonly TableLayoutPanel grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top };
        private readonly Panel scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        private int D(int v) => (int)Math.Round(v * DeviceDpi / 96f);
        public bool Changed { get; private set; }
        public TableLayoutPanel Rows => grid;
        public LinkLabel? OrderLink { get; private set; }
        public Button? EditButton { get; private set; }

        /// <summary>Opens the window (modal). Returns true when the report was edited / completed from it.</summary>
        public static bool ShowFor(IWin32Window? owner, object incident)
        {
            using var dlg = incident is CrewIncident c ? new IncidentDetailsDialog(c) : new IncidentDetailsDialog((IncidentReport)incident);
            dlg.ShowDialog(owner);
            return dlg.Changed;
        }

        public IncidentDetailsDialog(IncidentReport ir)
        {
            Init("Incident details");
            Delivery? d = null;
            try { d = ir.DeliveryId > 0 ? MJdatabase.GetDeliveryById(ir.DeliveryId) : null; } catch (Exception ex) { ErrLog.Swallowed(ex); }
            var crew = new List<string>();
            if (!string.IsNullOrWhiteSpace(ir.ChargedCrewNames)) crew.AddRange(ir.ChargedCrewNames.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            else if (d != null) { if (!string.IsNullOrWhiteSpace(d.DriverName)) crew.Add(d.DriverName); if (!string.IsNullOrWhiteSpace(d.AideNames)) crew.AddRange(d.AideNames.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)); else if (!string.IsNullOrWhiteSpace(d.AideName)) crew.Add(d.AideName); }
            Row("Order #", ir.DispatchNumber, d);
            Row("Date and time", Fmt.DateTimeText(ir.IncidentDate));
            Row("Crew involved", string.Join(", ", crew));
            Row("Type", ir.Cause);
            Row("What happened", ir.Description);
            Row("Action taken", "");
            Row("Damaged crates", $"{ir.DamagedQuantity:N0}" + (ir.EstimatedCost > 0 ? $"  ·  estimated cost PHP {ir.EstimatedCost:N2}" : "") + (ir.ChargeableToCrew ? "  ·  chargeable to " + ir.ChargedToDisplay : ""));
            AttachmentsRow(d != null ? "Dispatch" : "", d?.Id ?? 0, ir.DispatchNumber, string.IsNullOrWhiteSpace(ir.PhotoPath) ? "" : "Photo: " + System.IO.Path.GetFileName(ir.PhotoPath));
            Row("Status", ir.Status);
            Row("Resolution", "");
            Finish();
        }

        public IncidentDetailsDialog(CrewIncident ci)
        {
            crewIncident = ci;
            Init($"Incident details — {ci.ReportNo}");
            Delivery? d = null;
            try { d = ci.DeliveryId > 0 ? MJdatabase.GetDeliveryById(ci.DeliveryId) : null; } catch (Exception ex) { ErrLog.Swallowed(ex); }
            Row("Report no.", ci.ReportNo);
            Row("Order #", ci.DispatchNumber, d);
            Row("Date and time", Fmt.DateTimeText(ci.IncidentDate));
            Row("Crew involved", ci.CrewNames.Replace("; ", ", "));
            Row("Type", ci.Type);
            Row("What happened", ci.Description);
            Row("Action taken", ci.ActionTaken);
            Row("Damaged crates", "");
            AttachmentsRow("CrewIncident", ci.Id, ci.ReportNo, "");
            Row("Status", ci.IsCompleted ? "Completed" + (ci.CompletedAt.HasValue ? $"  ·  {Fmt.DateTimeText(ci.CompletedAt.Value)} by {ci.CompletedBy}" : "") : "Open");
            Row("Resolution", ci.Resolution);
            Finish();
        }

        private void Init(string title)
        {
            Text = title;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 9.5F);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.Sizable;
            ClientSize = new Size(D(660), D(700));
            MinimumSize = new Size(D(520), D(460));
            BackColor = AppTheme.Canvas;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, D(150)));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            grid.BackColor = AppTheme.Canvas;
            scroll.Padding = new Padding(D(18), D(12), D(18), D(8));
            scroll.BackColor = AppTheme.Canvas;
        }

        private int ValueWidth => D(660) - D(150) - D(18) * 2 - D(30);

        private void Row(string label, string value, Delivery? link = null)
        {
            var l = new Label { Text = label, AutoSize = true, Font = new Font("Segoe UI Semibold", 9.5F), ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, D(7), D(8), D(7)), UseMnemonic = false };
            Control v;
            if (link != null && !string.IsNullOrWhiteSpace(value))
            {
                var ll = new LinkLabel { Text = value, AutoSize = true, Font = new Font("Segoe UI", 10F), Margin = new Padding(0, D(7), 0, D(7)), UseMnemonic = false, LinkColor = AppTheme.AccentText, ActiveLinkColor = AppTheme.Accent };
                ll.LinkClicked += (s, e) => DispatchDetailsDialog.ShowFor(this, link);
                OrderLink = ll;
                v = ll;
            }
            else v = new Label { Text = string.IsNullOrWhiteSpace(value) ? "—" : value, AutoSize = true, MaximumSize = new Size(ValueWidth, 0), Font = new Font("Segoe UI", 10F), ForeColor = AppTheme.TextPrimary, Margin = new Padding(0, D(7), 0, D(7)), UseMnemonic = false };
            int r = grid.RowCount++;
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(l, 0, r);
            grid.Controls.Add(v, 1, r);
        }

        private void AttachmentsRow(string ownerType, int ownerId, string reference, string note)
        {
            var host = new Panel { Width = ValueWidth, Height = D(210), Margin = new Padding(0, D(4), 0, D(4)) };
            if (ownerType.Length > 0 && ownerId > 0)
            {
                var p = new AttachmentPanel("Photo") { Dock = DockStyle.Fill };
                p.SetOwner(ownerType, ownerId, reference);
                foreach (Control c in p.Controls.Cast<Control>().ToList())   // view only: hide the "add files" bar
                    if (c is FlowLayoutPanel f && f.Dock == DockStyle.Top) f.Visible = false;
                host.Controls.Add(p);
            }
            else host.Controls.Add(new Label { Dock = DockStyle.Fill, Text = string.IsNullOrEmpty(note) ? "No attachments." : note, ForeColor = AppTheme.TextMuted });
            var l = new Label { Text = "Attachments", AutoSize = true, Font = new Font("Segoe UI Semibold", 9.5F), ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, D(7), D(8), D(7)), UseMnemonic = false };
            int r = grid.RowCount++;
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(l, 0, r);
            grid.Controls.Add(host, 1, r);
        }

        private void Finish()
        {
            scroll.Controls.Add(grid);
            var footer = new Panel { Dock = DockStyle.Bottom, Height = D(64), BackColor = AppTheme.Surface, Padding = new Padding(D(18), D(12), D(18), D(12)) };
            footer.Paint += (s, e) => { using var p = new Pen(AppTheme.Border); e.Graphics.DrawLine(p, 0, 0, footer.Width, 0); };
            var btnClose = new Button { Text = "Close", Dock = DockStyle.Right, Width = D(110), Cursor = Cursors.Hand, DialogResult = DialogResult.Cancel };
            UIThemeHelper.SetButtonRole(btnClose, "primary");
            footer.Controls.Add(btnClose);
            if (crewIncident != null && !crewIncident.IsCompleted)
            {
                EditButton = new Button { Text = "Edit / Complete…", Dock = DockStyle.Left, Width = D(170), Cursor = Cursors.Hand };
                UIThemeHelper.SetButtonRole(EditButton, "secondary");
                EditButton.Click += (s, e) => { if (CrewIncidentDialog.ShowFor(this, crewIncident.Id)) { Changed = true; Close(); } };
                footer.Controls.Add(EditButton);
            }
            CancelButton = btnClose;
            Controls.Add(scroll);
            Controls.Add(footer);
            try { ThemeManager.StyleWindowChrome(this); } catch (Exception ex) { ErrLog.Swallowed(ex); }
        }
    }
}
