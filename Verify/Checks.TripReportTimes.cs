using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>Nov 17: a store's time in / time out is not earlier than the truck's plant gate time in or time out (an overnight gate puts the time out after midnight).</summary>
public static partial class Checks
{
    [Check]
    public static string TripReportTimes_StoreTimeBeforePlantGate_PureRule()
    {
        var bad = new List<string>();
        void expect(string? tin, string? tout, string? store, string? want)
        {
            string? got = DailyRules.StoreTimeBeforePlantGate(tin, tout, store);
            if (got != want) bad.Add($"in [{tin}] out [{tout}] store [{store}]: {got ?? "fine"}, expected {want ?? "fine"}");
        }
        // normal gate 03:00 PM - 03:30 PM
        expect("03:00 PM", "03:30 PM", "02:00 PM", "in");     // earlier than time in
        expect("3:00 PM", "3:30 PM", "02:59 PM", "in");
        expect("03:00 PM", "03:30 PM", "03:15 PM", "out");    // between time in and time out
        expect("03:00 PM", "03:30 PM", "03:29 PM", "out");
        expect("03:00 PM", "03:30 PM", "03:30 PM", null);     // at the time out
        expect("03:00 PM", "03:30 PM", "04:15 PM", null);     // after it
        // overnight gate: in 10:00 PM, out 12:30 AM
        expect("10:00 PM", "12:30 AM", "01:00 AM", null);
        expect("10:00 PM", "12:30 AM", "12:30 AM", null);
        expect("10:00 PM", "12:30 AM", "11:00 PM", "out");
        expect("10:00 PM", "12:30 AM", "12:15 AM", "out");
        expect("10:00 PM", "12:30 AM", "09:00 PM", null);     // earlier than the time in counts as the next day's time (same as 01:00 AM)
        // only one gate time filled / readable: that one is used
        expect("03:00 PM", "", "02:00 PM", "in");
        expect("03:00 PM", "later", "03:10 PM", null);
        expect("", "03:30 PM", "03:15 PM", "out");
        expect("", "03:30 PM", "03:30 PM", null);
        // blank / unreadable ignored
        expect("", "", "02:00 PM", null);
        expect("soon", "later", "02:00 PM", null);
        expect("03:00 PM", "03:30 PM", "", null);
        expect("03:00 PM", "03:30 PM", "later", null);
        expect(null, null, null, null);
        // hint wording
        if (DailyRules.StoreBeforeGateHint("out", "03:00 PM", "3:30 PM") != "Earlier than the truck time out at the plant gate (03:30 PM)") bad.Add("out hint wording");
        if (DailyRules.StoreBeforeGateHint("in", "3:00 PM", "03:30 PM") != "Earlier than the truck time in at the plant gate (03:00 PM)") bad.Add("in hint wording");
        return string.Join("; ", bad);
    }

    [Check]
    public static string TripReportTimes_BlankFormChecks_ListsStoresEarlierThanPlantGate_OvernightGateRespected()
    {
        Fresh();
        int id = P4DeliveryWithStores();
        string no = NumberOf(id);
        return WithTripReportView((view, host, problems) =>
        {
            P4Fill(view, no, new[] { "2:00 PM", "3:45 PM" }, new[] { "4:00 PM", "3:15 PM" }, "3:00 PM", "3:30 PM");
            // Dec 7: the plant gate truck times are hidden and no longer part of the checks: nothing is flagged against them.
            var checks = typeof(TripReportView).GetMethod("BlankFormChecks", NonPub)!;
            string gate(object? o) => string.Join(" | ", ((List<(string Message, Control Field)>)o!).Select(x => x.Message).Where(m => m.Contains("plant gate") || m.Contains("Truck time")));
            string msg = gate(checks.Invoke(view, null));
            if (msg.Length > 0) problems.Add("a truck time message is still listed: [" + msg + "]");
            var mark = typeof(TripReportView).GetMethod("MarkStoreTimesBeforeTruckIn", NonPub)!;
            mark.Invoke(view, null);
            var grid = FieldOf<DataGridView>(view, "gridStores")!;
            if (grid.Rows[0].Cells["colIn"].ErrorText.StartsWith("Earlier than the truck time")) problems.Add("a store cell is still marked against the truck time");
            return "";
        });
    }
}
