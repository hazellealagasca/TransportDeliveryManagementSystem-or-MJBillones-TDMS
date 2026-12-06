using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>Dec 6: an order whose stop rows were never saved is built from its summary label ("C-Tarlac (+1 stop)"); the label must not become a store name.</summary>
public static partial class Checks
{
    [Check]
    public static string DispatchLostStops_StripsOneStopAndManyStops()
    {
        var bad = new List<string>();
        void Expect(string input, string want, int wantExtra)
        {
            string got = MJdatabase.StripSummaryStopSuffix(input, out int extra);
            if (got != want || extra != wantExtra) bad.Add($"\"{input}\" -> \"{got}\" +{extra}, expected \"{want}\" +{wantExtra}");
        }
        Expect("C-Tarlac (+1 stop)", "C-Tarlac", 1);
        Expect("C-Tarlac (+3 stops)", "C-Tarlac", 3);
        Expect("  C-Tarlac  (+12 STOPS)  ", "C-Tarlac", 12);
        Expect("C-Tarlac", "C-Tarlac", 0);
        Expect("Store (A) (+2 stops)", "Store (A)", 2);
        return string.Join("; ", bad);
    }

    [Check]
    public static string DispatchLostStops_OrderWithNoStopsOpensWithStoreMatchedAndNote()
    {
        Fresh();
        MJdatabase.RunOneTimeMigrations();
        MJdatabase.RegisterCompanyStore("Cindys", "CT-1", "C-Tarlac", "Tarlac City");
        int id = Seed.Delivery("Cindys", "Scheduled", 10, 5);
        Exec("UPDATE Deliveries SET Destination = 'C-Tarlac (+1 stop)' WHERE Id = @i", ("@i", id));
        int normal = Seed.Delivery("Cindys", "Scheduled", 4, 2);
        Exec("UPDATE Deliveries SET Destination = 'C-Tarlac' WHERE Id = @i", ("@i", normal));
        if (Long("SELECT COUNT(*) FROM DispatchStops WHERE DeliveryId = @i", ("@i", id)) != 0) return "test order already has stop rows";
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var view = DcMakeView(out var host);
            var T = typeof(DispatchManagementView);
            var bad = new List<string>();
            view.OpenNewOrderForm(); Pump(300);
            var grid = DcGet<DataGridView>(view, "gridRouteStores");
            string Cell(int r, string c) => grid.Rows[r].Cells[c].Value?.ToString() ?? "";
            var guard = T.GetField("storeGuard", DcF)!.GetValue(view)!;
            var reval = guard.GetType().GetMethod("RevalidateAll", DcF)!;

            T.GetMethod("BindDeliveryToForm", DcF)!.Invoke(view, new object?[] { MJdatabase.GetDeliveries().First(d => d.Id == id) }); Pump(500);
            if (grid.Rows.Count != 1) bad.Add($"{grid.Rows.Count} store rows, expected 1");
            else
            {
                if (Cell(0, "colStoreCode") != "CT-1") bad.Add($"store code \"{Cell(0, "colStoreCode")}\", expected CT-1");
                if (Cell(0, "colStoreName") != "C-Tarlac") bad.Add($"store name \"{Cell(0, "colStoreName")}\", expected C-Tarlac");
                if (Cell(0, "colGCrate") != "10" || Cell(0, "colECrate") != "5") bad.Add($"crates G {Cell(0, "colGCrate")} / E {Cell(0, "colECrate")}, expected 10 / 5");
            }
            var problems = (System.Collections.IEnumerable)reval.Invoke(guard, new object[] { false })!;
            int n = 0; foreach (var _ in problems) n++;
            if (n != 0) bad.Add($"{n} store row(s) marked not registered");
            string note = (string)T.GetProperty("LostStopsNoteText", DcF)!.GetValue(view)!;
            if (!note.Contains("1 more stop") || !note.Contains("Add store")) bad.Add($"note is \"{note}\"");

            T.GetMethod("BindDeliveryToForm", DcF)!.Invoke(view, new object?[] { MJdatabase.GetDeliveries().First(d => d.Id == normal) }); Pump(500);
            note = (string)T.GetProperty("LostStopsNoteText", DcF)!.GetValue(view)!;
            if (note.Length != 0) bad.Add($"a normal order shows the note \"{note}\"");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string DispatchLostStops_SavingMultiStoreOrderWritesEveryStop()
    {
        Fresh();
        MJdatabase.RunOneTimeMigrations();
        MJdatabase.RegisterCompanyStore("Cindys", "CT-1", "C-Tarlac", "Tarlac City");
        MJdatabase.RegisterCompanyStore("Cindys", "CP-2", "C-Pampanga", "Pampanga");
        MJdatabase.RegisterCompanyStore("Cindys", "CB-3", "C-Bulacan", "Bulacan");
        var bad = new List<string>();
        int truck = (int)Exec("INSERT INTO Trucks (PlateNumber, TruckType, CapacityCrates, Status, Remarks, CargoType) VALUES ('LS-001', 'Elf', 100, 'Active', '', 'Cold / Chilled')");
        int crew = (int)Exec("INSERT INTO Crews (FullName, Role) VALUES ('Test Driver', 'Driver')");

        // The database save writes every stop row it is given, and never the summary label as a store name.
        var d = new Delivery
        {
            DispatchNumber = "LS-1", ClientName = "Cindys", Destination = "C-Tarlac (+2 stops)", TruckId = truck, TruckInfo = "LS-001", DriverId = crew, DriverName = "Juan Dela Cruz",
            GCrate = 6, ECrate = 3, TotalCrates = 9, DispatchDate = DateTime.Today, DepartureTime = "08:00 AM", Status = "Scheduled", IsMultiDrop = true, TotalStopsCount = 3,
            Stops = new List<DispatchStop>
            {
                new() { ClientName = "Cindys", StoreCode = "CT-1", Destination = "C-Tarlac", GCrate = 2, ECrate = 1 },
                new() { ClientName = "Cindys", StoreCode = "CP-2", Destination = "C-Pampanga", GCrate = 2, ECrate = 1 },
                new() { ClientName = "Cindys", StoreCode = "CB-3", Destination = "C-Bulacan", GCrate = 2, ECrate = 1 },
            }
        };
        MJdatabase.SaveDelivery(d);
        long rows = d.Id > 0 ? Long("SELECT COUNT(*) FROM DispatchStops WHERE DeliveryId = @i", ("@i", d.Id)) : -1;
        if (rows != 3) bad.Add($"saved {rows} stop rows, expected 3");

        // A stop that carries the summary label is cleaned to the registered store before it is written.
        var d2 = new Delivery
        {
            DispatchNumber = "LS-2", ClientName = "Cindys", Destination = "C-Tarlac (+1 stop)", TruckId = truck, TruckInfo = "LS-001", DriverId = crew, DriverName = "Juan Dela Cruz",
            GCrate = 2, ECrate = 1, TotalCrates = 3, DispatchDate = DateTime.Today, DepartureTime = "09:00 AM", Status = "Scheduled",
            Stops = new List<DispatchStop> { new() { ClientName = "Cindys", Destination = "C-Tarlac (+1 stop)", GCrate = 2, ECrate = 1 } }
        };
        MJdatabase.SaveDelivery(d2);
        var s2 = MJdatabase.GetDispatchStops(d2.Id);
        if (s2.Count != 1 || s2[0].Destination != "C-Tarlac" || s2[0].StoreCode != "CT-1") bad.Add("label saved as a store: " + string.Join("|", s2.Select(s => $"{s.StoreCode}/{s.Destination}")));

        // No stops given and none saved: one clean stop is written, not the label.
        var d3 = new Delivery
        {
            DispatchNumber = "LS-3", ClientName = "Cindys", Destination = "C-Tarlac (+1 stop)", TruckId = truck, TruckInfo = "LS-001", DriverId = crew, DriverName = "Juan Dela Cruz",
            GCrate = 2, ECrate = 1, TotalCrates = 3, DispatchDate = DateTime.Today, DepartureTime = "10:00 AM", Status = "Scheduled"
        };
        MJdatabase.SaveDelivery(d3);
        var s3 = MJdatabase.GetDispatchStops(d3.Id);
        if (s3.Any(s => s.Destination.Contains("(+"))) bad.Add("fallback saved the label: " + string.Join("|", s3.Select(s => s.Destination)));

        // The form's own collector returns every store row on the table.
        string form = RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var view = DcMakeView(out var host);
            var T = typeof(DispatchManagementView);
            var fails = new List<string>();
            view.OpenNewOrderForm(); Pump(300);
            DcGet<ComboBox>(view, "cbClient").Text = "Cindys"; Pump(300);
            var add = T.GetMethod("AddStoreFromEntryRow", DcF)!;
            foreach (var (c, n) in new[] { ("CT-1", "C-Tarlac"), ("CP-2", "C-Pampanga"), ("CB-3", "C-Bulacan") })
            {
                DcGet<TextBox>(view, "txtEntryCode").Text = c; DcGet<TextBox>(view, "txtEntryName").Text = n; DcGet<TextBox>(view, "txtEntryG").Text = "2";
                if (!(bool)add.Invoke(view, null)!) fails.Add("could not add " + n);
                Pump(150);
            }
            var got = (List<DispatchStop>)T.GetMethod("CollectRouteStoresFromGrid", DcF)!.Invoke(view, new object?[] { "Cindys", "C-Tarlac (+2 stops)" })!;
            if (got.Count != 3) fails.Add($"form collected {got.Count} stops, expected 3");
            host.Close();
            return string.Join("; ", fails);
        });
        if (form.Length > 0) bad.Add(form);
        return string.Join("; ", bad);
    }
}
