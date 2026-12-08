using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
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
            if (!DcGet<Button>(view, "btnUpdate").Visible) bad.Add("Update is hidden");
            // another order / a new order lifts the lock
            view.OpenNewOrderForm(); Pump(500);
            if (view.IsReassignOnly || !En("cbClient") || !En("cbTruck") || !En("numGCrate")) bad.Add("lock stayed after opening a new order");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check] public static string ReassignOpen_Truck_OpensAtTruckStep_ClientFilled_OthersLocked() => RaRun(ReassignTarget.Truck);
    [Check] public static string ReassignOpen_Crew_OpensAtTruckStep_ClientFilled_OthersLocked() => RaRun(ReassignTarget.Crew);
}


