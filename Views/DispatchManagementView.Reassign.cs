using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views
{
    /// <summary>What a reassign-only edit may change: just the truck, or just the driver / aides.</summary>
    public enum ReassignTarget { Truck, Crew }

    public partial class DispatchManagementView
    {
        private readonly List<Control> reassignDisabled = new();
        private Label? lblReassignNote;
        private ReassignTarget? reassignTarget;

        /// <summary>True while the open order is in reassign-only mode (everything locked except the truck, or the driver / aides).</summary>
        public bool IsReassignOnly => reassignTarget != null;

        /// <summary>Opens the order's edit form straight at the truck / crew step. Only the truck (or only the driver and aides) can be changed; Save and Cancel work as usual.</summary>
        public void OpenForReassign(int deliveryId, ReassignTarget target)
        {
            var d = MJdatabase.GetDeliveryById(deliveryId);
            if (d == null) return;
            UnlockReassign();
            EditDeliveryOrder(d);
            if (selectedDelivery == null || selectedDelivery.Id != d.Id || !pnlForm.Visible) return;   // finished orders open their details instead
            LockForReassign(target);
        }

        private void LockForReassign(ReassignTarget target)
        {
            var keep = new HashSet<Control>();
            if (target == ReassignTarget.Truck) keep.Add(cbTruck);
            else { keep.Add(cbDriver); if (pnlAideSlots != null) keep.Add(pnlAideSlots); keep.Add(flowAidesModule); keep.Add(txtSearchAides); }
            reassignTarget = target;
            EnsureReassignButton();
            btnReassignSave!.Text = target == ReassignTarget.Truck ? "Save truck" : "Save driver / aides";
            foreach (var p in new[] { pnlStep1ClientStores, pnlStep2LoadCrew, pnlStep3Schedule }) if (p != null) LockExcept(p, keep);
            if (wizard != null) { wizard.StepLocked = true; wizard.GoToStep(2); }
            if (lblReassignNote == null)
            {
                lblReassignNote = new Label { Name = "lblReassignNote", Dock = DockStyle.Top, AutoSize = false, Height = Dpi(30), TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI Semibold", 9.5F), ForeColor = AppTheme.TextSecondary, UseMnemonic = false };
                pnlFormBody.Controls.Add(lblReassignNote);
            }
            lblReassignNote.Text = target == ReassignTarget.Truck ? "Reassign only: change the truck and save." : "Reassign only: change the driver / aides and save.";
            lblReassignNote.Visible = true;
            if (pnlStep2LoadCrew != null) pnlFormBody.Controls.SetChildIndex(lblReassignNote, pnlFormBody.Controls.GetChildIndex(pnlStep2LoadCrew) + 1);
        }

        private Button? btnReassignSave;

        /// <summary>Makes the single "Save truck" / "Save driver / aides" button on first use and puts it where Update dispatch sits.</summary>
        private void EnsureReassignButton()
        {
            if (btnReassignSave != null) return;
            btnReassignSave = new Button
            {
                Name = "btnReassignSave", Dock = DockStyle.None, Height = Dpi(40), Width = Dpi(210), Margin = new Padding(Dpi(10), 0, 0, 0),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(25, 135, 84), ForeColor = Color.White, Cursor = Cursors.Hand,
                Font = new Font("Segoe UI Semibold", 9.5F), UseVisualStyleBackColor = false, Visible = false, UseMnemonic = false
            };
            btnReassignSave!.FlatAppearance.BorderSize = 0;
            btnReassignSave.Click += (s, e) => SaveReassign();
            flowFormActions!.Controls.Add(btnReassignSave);
            flowFormActions!.Controls.SetChildIndex(btnReassignSave!, flowFormActions.Controls.GetChildIndex(btnUpdate));
            wizard?.AddLastStepButton(btnReassignSave, () => reassignTarget != null);
        }

        private void SaveReassign()
        {
            try
            {
                if (reassignTarget == null || selectedDelivery == null) return;
                var d = selectedDelivery;
                string? problem;
                if (reassignTarget == ReassignTarget.Truck)
                {
                    if (cbTruck.SelectedIndex < 0 || cbTruck.SelectedIndex >= trucks.Count) { MessageBox.Show("Pick a truck first.", "Truck required", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                    var tr = trucks[cbTruck.SelectedIndex];
                    if (tr.Id == d.TruckId) { MessageBox.Show("Pick a different truck first.", "Nothing to save", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                    int total = d.TotalCrates > 0 ? d.TotalCrates : d.GCrate + d.ECrate;
                    if (!PassCapacityGate(tr, total, out int cold, out int dry, out int over, out string reason)) return;
                    problem = MJdatabase.ReassignDeliveryTruck(d.Id, tr.Id);
                    if (problem == null && reason.Length > 0)   // only an over-capacity / wrong-truck reason is recorded; the crate split is left as it was
                        try { MJdatabase.SetDeliveryCapacityInfo(d.Id, d.DispatchNumber, cold, dry, over, reason); } catch (Exception cx) { ErrLog.Swallowed(cx); }
                }
                else
                {
                    if (cbDriver.SelectedIndex < 0 || cbDriver.SelectedIndex >= drivers.Count) { MessageBox.Show("Pick a driver first.", "Driver required", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                    if (!CrewIsDistinctOrShow()) return;
                    var (aideIds, _) = GetSelectedAides();
                    problem = MJdatabase.ReassignDeliveryCrew(d.Id, drivers[cbDriver.SelectedIndex].Id, aideIds);
                }
                if (problem != null) { MessageBox.Show(problem, "Can't save", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                AppEvents.Raise(AppDataKind.Dispatch);
                QuietBox.Show(reassignTarget == ReassignTarget.Truck ? "Truck updated." : "Driver / aides updated.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                UnlockReassign();
                ClearFields();
                LoadDropdownsAndGrid();
                SetFormVisibility(false);
            }
            catch (Exception ex)
            {
                ErrLog.Error("DispatchManagementView", ex);
                MessageBox.Show("Failed to save: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static bool HoldsAny(Control c, HashSet<Control> keep) => keep.Contains(c) || c.Controls.Cast<Control>().Any(x => HoldsAny(x, keep));

        private void LockExcept(Control root, HashSet<Control> keep)
        {
            foreach (Control c in root.Controls)
            {
                if (keep.Contains(c)) continue;
                if (HoldsAny(c, keep)) { LockExcept(c, keep); continue; }
                if (c.Enabled) { c.Enabled = false; reassignDisabled.Add(c); }
            }
        }

        /// <summary>Lifts the reassign-only lock (form closed, reset, or another order opened).</summary>
        private void UnlockReassign()
        {
            if (reassignTarget == null && reassignDisabled.Count == 0) return;
            foreach (var c in reassignDisabled) if (!c.IsDisposed) c.Enabled = true;
            reassignDisabled.Clear();
            reassignTarget = null;
            if (lblReassignNote != null) lblReassignNote.Visible = false;
            if (btnReassignSave != null) btnReassignSave.Visible = false;
            if (wizard != null) { wizard.StepLocked = false; wizard.Refresh(); }
        }

        /// <summary>True when the control and all its parents are enabled (what the user can actually use).</summary>
        public static bool IsEffectivelyEnabled(Control c)
        {
            for (var p = c; p != null; p = p.Parent) if (!p.Enabled) return false;
            return true;
        }
    }
}
