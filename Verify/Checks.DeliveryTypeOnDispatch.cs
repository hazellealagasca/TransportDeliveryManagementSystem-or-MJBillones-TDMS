using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 1: the delivery type (REF / DRY) is chosen once on the New Dispatch Order (step 1, right after Temp Type) and saved on the delivery.
/// The Statement of Account has no such box; it takes its type from its lines (all one type, "REF/DRY" for a mix, "REF" with no lines).
/// </summary>
public static partial class Checks
{
    [Check]
    public static string DeliveryTypeOnDispatch_FormHasBoxDefaultingToRef_AfterTempType()
    {
        Fresh(); MJdatabase.RunOneTimeMigrations();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var view = DcMakeView(out var host);
            var bad = new List<string>();
            var box = DcGet<ComboBox>(view, "cbDeliveryType");
            var temp = DcGet<ComboBox>(view, "cbTempType");
            if (box.DropDownStyle != ComboBoxStyle.DropDownList) bad.Add("not a drop-down list");
            if (box.Items.Count != 2 || !Equals(box.Items[0], "REF") || !Equals(box.Items[1], "DRY")) bad.Add("items are not REF, DRY");
            if (!Equals(box.SelectedItem, "REF")) bad.Add("default is '" + box.SelectedItem + "', not REF");
            if (box.Parent is not TableLayoutPanel tbl || temp.Parent != tbl) bad.Add("the box is not in the entry row next to Temp Type");
            else if (tbl.GetColumn(box) != tbl.GetColumn(temp) + 1) bad.Add($"the box is in column {tbl.GetColumn(box)}, Temp Type is in {tbl.GetColumn(temp)}");
            else if (tbl.GetRow(box) != tbl.GetRow(temp)) bad.Add("the box is not on the same row as Temp Type");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string DeliveryTypeOnDispatch_DeliverySavedAsDry_ReadsBackDry()
    {
        Fresh(); MJdatabase.RunOneTimeMigrations(); MJdatabase.EnsureDeliveryTypeColumn();
        int id = Seed.Delivery("CLIENT A", "Scheduled");
        // SaveDelivery runs with foreign keys on: point the seeded order at a real truck and driver from the copied database.
        int truckId = (int)Exec("INSERT INTO Trucks (PlateNumber, TruckType, CapacityCrates, Status, Remarks, CargoType) VALUES ('DTY-001', 'Elf', 100, 'Active', '', 'Cold / Chilled')");
        int crewId = (int)Exec("INSERT INTO Crews (FullName, Role) VALUES ('Test Driver', 'Driver')");
        Exec("UPDATE Deliveries SET TruckId=@t, DriverId=@c, AideId=0, AideIds='', AideNames='', AideName='' WHERE Id=@i", ("@t", truckId), ("@c", crewId), ("@i", id));
        if (MJdatabase.GetDeliveries().First(d => d.Id == id).DeliveryType != "REF") return "a delivery with no type did not read back REF";
        if (MJdatabase.GetDeliveryTypeOfDelivery(id) != "REF") return "GetDeliveryTypeOfDelivery did not say REF";
        var bad = new List<string>();
        try
        {
            var d = MJdatabase.GetDeliveries().First(x => x.Id == id);
            d.DeliveryType = "DRY";
            MJdatabase.SaveDelivery(d);
        }
        catch (Exception ex) { return "saving failed: " + ex.Message; }
        var back = MJdatabase.GetDeliveries().First(x => x.Id == id);
        if (back.DeliveryType != "DRY") bad.Add("the list read back '" + back.DeliveryType + "'");
        if (MJdatabase.GetDeliveryTypeOfDelivery(id) != "DRY") bad.Add("GetDeliveryTypeOfDelivery did not say DRY");
        if (!MJdatabase.GetDeliveryTypesById().TryGetValue(id, out var t) || t != "DRY") bad.Add("GetDeliveryTypesById did not say DRY");
        // a trip report with no type of its own follows the order
        Seed.TripReport(id);
        if (MJdatabase.GetNewestTripReportTypeForDelivery(id).Length != 0) bad.Add("a new trip report already had a type");
        return string.Join("; ", bad);
    }

    [Check]
    public static string DeliveryTypeOnDispatch_SoaFormHasNoDeliveryTypeField()
    {
        Fresh(); RunBackfill(); LockClient();
        return RunOnSta(() =>
        {
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic;
            view.GetType().GetMethod("OpenNewStatement", f)!.Invoke(view, null); Pump(500);
            if (view.GetType().GetField("cbDeliveryType", f) != null) bad.Add("the statement form still has the delivery type control");
            IEnumerable<Control> All(Control c) => c.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(All(x)));
            var shown = All(view).Where(c => c.Visible && c is Label l && l.Text.Contains("Delivery type", StringComparison.OrdinalIgnoreCase)).ToList();
            if (shown.Count > 0) bad.Add("a visible 'Delivery type' caption is still on the statement form");
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string DeliveryTypeOnDispatch_SoaFromAllDryLines_GetsDry()
    {
        Fresh(); RunBackfill();
        var bad = new List<string>();
        if (MJdatabase.SoaTypeOfLines(new string?[] { "DRY", "DRY" }) != "DRY") bad.Add("all DRY did not give DRY");
        if (MJdatabase.SoaTypeOfLines(new string?[] { "REF", "REF" }) != "REF") bad.Add("all REF did not give REF");
        if (MJdatabase.SoaTypeOfLines(new string?[] { "REF", "DRY" }) != "REF/DRY") bad.Add("a mix did not give REF/DRY");
        if (MJdatabase.SoaTypeOfLines(new string?[] { }) != "REF") bad.Add("no lines did not give REF");

        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int b = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(b);
        var lines = new List<StatementOfAccountItem> { SoaLine(a, 2000m, 100m), SoaLine(b, 1000m, 0m) };
        foreach (var l in lines) l.DeliveryType = "DRY";
        var t = SoaTotals.From(3000m, 100m);
        var soa = new StatementOfAccount { ClientName = "CLIENT A", PeriodCovered = "2026-11-01 to 2026-11-09", IssueDate = DateTime.Today, TotalSalesVatInc = t.TotalSales, VatAmount = t.Vat, NetOfVat = t.NetOfVat, FuelSurchargeTotal = t.Fuel, WithholdingTax = t.Withholding, TotalAmount = t.Due, SoaType = SoaTypes.Normal };
        soa.DeliveryType = MJdatabase.SoaTypeOfLines(lines.Select(l => l.DeliveryType));   // what the form does on save
        int soaId = MJdatabase.SaveStatementOfAccount(soa, lines);
        string saved = Scalar("SELECT DeliveryType FROM StatementsOfAccount WHERE Id = @i", ("@i", soaId))?.ToString() ?? "";
        if (saved != "DRY") bad.Add("the saved statement's type is '" + saved + "'");
        return string.Join("; ", bad);
    }
}
