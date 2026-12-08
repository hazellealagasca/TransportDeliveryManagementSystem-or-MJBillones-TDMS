using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;

namespace TDMS.Verify;

/// <summary>Open order button: the lookup behind "Truck/Crew on a trip" returns the open dispatch of a truck, a driver and an aide (AideId or AideIds), and nothing once it is free.</summary>
public static partial class Checks
{
    [Check]
    public static string BusyOpenOrder_LookupFindsTheOpenDispatch_ForTruckDriverAndAide()
    {
        Fresh(); MJdatabase.RunOneTimeMigrations(); MJdatabase.EnsureCapacitySchema(); RunBackfill();
        Exec("DELETE FROM Trucks"); Exec("DELETE FROM Crews");
        var young = AcSeed(5, tag: "1");
        var old = AcSeed(30, tag: "2");
        var bad = new List<string>();
        void Is((int Id, string Number)? r, AcTrip t, string what) { if (r == null || r.Value.Id != t.Id || r.Value.Number != t.Number) bad.Add($"{what} gave {(r == null ? "nothing" : r.Value.Number)}, expected {t.Number}"); }
        Is(MJdatabase.FindOpenOrderOfTruck(young.TruckId), young, "truck");
        Is(MJdatabase.FindOpenOrderOfCrew(young.DriverId), young, "driver");
        Is(MJdatabase.FindOpenOrderOfCrew(young.AideId), young, "aide (AideId)");
        Exec("UPDATE Deliveries SET AideId=0, AideIds=@a WHERE Id=@i", ("@a", young.AideId.ToString()), ("@i", young.Id));
        Is(MJdatabase.FindOpenOrderOfCrew(young.AideId), young, "aide (AideIds)");
        if (MJdatabase.FindOpenOrderOfTruck(old.TruckId) != null) bad.Add("a truck on a trip that left 30 h ago still gives an order");
        if (MJdatabase.FindOpenOrderOfCrew(old.DriverId) != null) bad.Add("a driver on a trip that left 30 h ago still gives an order");
        if (MJdatabase.FindOpenOrderOfTruck(0) != null || MJdatabase.FindOpenOrderOfCrew(-1) != null) bad.Add("an unknown id gives an order");
        return string.Join("; ", bad);
    }
}
