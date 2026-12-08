using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>Open order from "Truck / Crew on a trip": the dispatch edit form opens at the truck / crew step with the client filled in, and only the truck (or the driver / aides) can be changed.</summary>
public static partial class Checks
{
    private static string RaRun(ReassignTarget target)
    {
        Fresh(); MJdatabase.RunOneTimeMigrations(); MJdatabase.EnsureCapacitySchema(); RunBackfill();
        Exec("DELETE FROM Trucks"); Exec("DELETE FROM Crews");
        var trip = AcSeed(1, tag: "1");
        MJdatabase.SaveTruck(new Truck { PlateNumber = "RA-NEW", TruckType = "4T", CapacityCrates = 120, CargoType = "Cold / Chilled", Status = "Active" });
        int newTruck = MJdatabase.GetTrucks().First(t => t.PlateNumber == "RA-NEW").Id;
        int newDriver = AdSeedCrew("DriverNew", "Dee", CrewManagementView.RoleDriver);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var view = DcMakeView(out var host);
            var bad = new List<string>();
            view.OpenForReassign(trip.Id, target); Pump(1500);
            bool En(string f) => DispatchManagementView.IsEffectivelyEnabled(DcGet<Control>(view, f));
            if (view.CurrentWizardStep != 2) bad.Add("step is " + view.CurrentWizardStep + ", expected 2 (truck & crew)");
            if (!view.IsReassignOnly) bad.Add("not in reassign-only mode");
            var client = DcGet<ComboBox>(view, "cbClient");
            if (!string.Equals(client.Text, "CLIENT A", StringComparison.OrdinalIgnoreCase)) bad.Add("Company shows '" + client.Text + "'");
            bool truckOn = En("cbTruck"), driverOn = En("cbDriver");
            if (target == ReassignTarget.Truck) { if (!truckOn) bad.Add("truck control is locked"); if (driverOn) bad.Add("driver control is open in a truck reassign"); }
            else { if (!driverOn) bad.Add("driver control is locked"); if (truckOn) bad.Add("truck control is open in a crew reassign"); }
            foreach (var f in new[] { "cbClient", "txtDispatchNumber", "cbTempType", "cbDestination", "dtpDispatchDate", "cbDepartureTime", "cbStatus" })
                if (En(f)) { var chain = new List<string>(); for (Control? q = DcGet<Control>(view, f); q != null; q = q.Parent) chain.Add(q.Name + (q.Enabled ? "+" : "-")); bad.Add(f + " is still enabled: " + string.Join(">", chain)); }
            var grid = DcGet<DataGridView>(view, "gridRouteStores");
            if (DispatchManagementView.IsEffectivelyEnabled(grid)) bad.Add("store grid is still enabled");
            if (DcGet<Button>(view, "btnBack").Visible || DcGet<Button>(view, "btnNext").Visible) bad.Add("Back / Next still show");
            var save = DcGet<Button>(view, "btnReassignSave");
            if (DcGet<Button>(view, "btnUpdate").Visible) bad.Add("Update dispatch still shows in reassign mode");
            if (DcGet<Button>(view, "btnReschedule").Visible) bad.Add("Reschedule dispatch still shows in reassign mode");
            if (DcGet<Button>(view, "btnSave").Visible) bad.Add("Save dispatch shows in reassign mode");
            string wantText = target == ReassignTarget.Truck ? "Save truck" : "Save driver / aides";
            if (!save.Visible || save.Text != wantText) bad.Add("Save button is " + (save.Visible ? "'" + save.Text + "'" : "hidden") + ", expected '" + wantText + "'");

            // saving changes only the truck (or only the crew); the rest of the row stays
            string Snap(params string[] skip)
            {
                using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT * FROM Deliveries WHERE Id=@i"; cmd.Parameters.AddWithValue("@i", trip.Id);
                using var r = cmd.ExecuteReader(); r.Read();
                var parts = new List<string>();
                for (int i = 0; i < r.FieldCount; i++) if (!skip.Contains(r.GetName(i))) parts.Add(r.GetName(i) + "=" + Convert.ToString(r.GetValue(i)));
                return string.Join("|", parts);
            }
            string[] ownCols = target == ReassignTarget.Truck ? new[] { "TruckId", "TruckInfo" } : new[] { "DriverId", "DriverName", "AideId", "AideName", "AideIds", "AideNames" };
            string before = Snap(ownCols);
            long oldTruck = Long("SELECT TruckId FROM Deliveries WHERE Id=@i", ("@i", trip.Id)), oldDriver = Long("SELECT DriverId FROM Deliveries WHERE Id=@i", ("@i", trip.Id));
            // unchanged -> refused
            if (target == ReassignTarget.Truck && MJdatabase.ReassignDeliveryTruck(trip.Id, trip.TruckId) == null) bad.Add("same truck was accepted");
            if (target == ReassignTarget.Truck)
            {
                view.OpenForReassign(trip.Id, target); Pump(1500);
                var list = DcGet<List<Truck>>(view, "trucks");
                DcGet<ComboBox>(view, "cbTruck").SelectedIndex = list.FindIndex(t => t.Id == newTruck);
            }
            else
            {
                view.OpenForReassign(trip.Id, target); Pump(1500);
                var list = DcGet<List<Crew>>(view, "drivers");
                DcGet<ComboBox>(view, "cbDriver").SelectedIndex = list.FindIndex(t => t.Id == newDriver);
            }
            DcGet<Button>(view, "btnReassignSave").PerformClick(); Pump(1500);
            { string after = Snap(ownCols); if (before != after) bad.Add("saving changed other columns of the order: " + string.Join(" , ", before.Split('|').Except(after.Split('|')).Concat(after.Split('|').Except(before.Split('|'))))); }
            if (target == ReassignTarget.Truck)
            {
                if (Long("SELECT TruckId FROM Deliveries WHERE Id=@i", ("@i", trip.Id)) != newTruck) bad.Add("TruckId not changed");
                if (Long("SELECT DriverId FROM Deliveries WHERE Id=@i", ("@i", trip.Id)) != oldDriver) bad.Add("DriverId changed");
                if (Str("SELECT Status FROM Trucks WHERE Id=@i", ("@i", oldTruck)) == "In Use") bad.Add("old truck still In Use");
            }
            else
            {
                if (Long("SELECT DriverId FROM Deliveries WHERE Id=@i", ("@i", trip.Id)) != newDriver) bad.Add("DriverId not changed");
                if (Long("SELECT TruckId FROM Deliveries WHERE Id=@i", ("@i", trip.Id)) != oldTruck) bad.Add("TruckId changed");
                if (!AcCrewFree((int)oldDriver)) bad.Add("old driver not freed");
            }
            if (Long("SELECT COUNT(*) FROM AuditTrail WHERE TableName='Deliveries' AND RecordId=@i AND ActionType='UPDATE'", ("@i", trip.Id)) < 1) bad.Add("no audit entry");
            if (DcGet<Panel>(view, "pnlForm").Visible) bad.Add("form still open after saving");
            // leaving reassign mode restores the normal buttons
            view.OpenForReassign(trip.Id, target); Pump(500);
            // another order / a new order lifts the lock
            view.OpenNewOrderForm(); Pump(500);
            if (view.IsReassignOnly || !En("cbClient") || !En("cbTruck") || !En("numGCrate")) bad.Add("lock stayed after opening a new order");
            if (DcGet<Button>(view, "btnReassignSave").Visible) bad.Add("Save truck/crew button stayed after leaving reassign mode");
            host.Close();
            if (bad.Count > 0) bad.Add("boxes: " + string.Join(" // ", boxes.Boxes));
            return string.Join("; ", bad);
        });
    }

    [Check] public static string ReassignOpen_Truck_OpensAtTruckStep_ClientFilled_OthersLocked() => RaRun(ReassignTarget.Truck);
    [Check] public static string ReassignOpen_Crew_OpensAtTruckStep_ClientFilled_OthersLocked() => RaRun(ReassignTarget.Crew);
}


