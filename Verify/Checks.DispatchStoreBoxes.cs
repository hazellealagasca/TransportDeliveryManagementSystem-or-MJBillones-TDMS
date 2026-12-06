using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>Dec 6: "Select all stores" and "Show store addresses" sit on one row (select-all first), bold and 2 pt bigger, with the count text and Remove button after them.</summary>
public static partial class Checks
{
    [Check]
    public static string DispatchStoreBoxes_SideBySideBoldBigger()
    {
        Fresh();
        MJdatabase.RunOneTimeMigrations();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var view = DcMakeView(out var host);
            var bad = new List<string>();
            view.OpenNewOrderForm(); Pump(400);
            var pick = DcGet<CheckBox>(view, "chkPickAllStores");
            var addr = DcGet<CheckBox>(view, "chkShowStoreAddresses");
            var count = DcGet<Label>(view, "lblPickCount");
            var remove = DcGet<Button>(view, "btnRemovePicked");
            if (pick.Parent == null || pick.Parent != addr.Parent || pick.Parent != count.Parent || pick.Parent != remove.Parent) bad.Add("the four controls are not on the same row");
            else
            {
                var r = (pick: pick.Bounds, addr: addr.Bounds, cnt: count.Bounds, rem: remove.Bounds);
                if (r.pick.Right > r.addr.Left) bad.Add($"Select all ({r.pick}) overlaps / is after Show addresses ({r.addr})");
                if (r.addr.Right > r.cnt.Left) bad.Add($"Show addresses ({r.addr}) overlaps the count text ({r.cnt})");
                if (r.cnt.Right > r.rem.Left) bad.Add($"count text ({r.cnt}) overlaps Remove ({r.rem})");
                if (Math.Abs(r.pick.Top - r.addr.Top) > 3) bad.Add($"the boxes are on different lines (tops {r.pick.Top} / {r.addr.Top})");
                var inner = pick.Parent.ClientRectangle;
                foreach (var (n, c) in new (string, Control)[] { ("Select all", pick), ("Show addresses", addr), ("count", count), ("Remove", remove) })
                    if (c.Right > inner.Right || c.Bottom > inner.Bottom || c.Top < 0) bad.Add($"{n} is cut off by its row ({c.Bounds} in {inner})");
            }
            foreach (var (n, c) in new (string, CheckBox)[] { ("Select all stores", pick), ("Show store addresses", addr) })
            {
                if (!c.Font.Bold) bad.Add(n + " is not bold");
                if (c.Font.SizeInPoints < 11f) bad.Add($"{n} is {c.Font.SizeInPoints} pt, expected 11 pt or more");
                if (c.Height < c.Font.Height) bad.Add($"{n} box ({c.Height}) is shorter than its text ({c.Font.Height})");
            }
            host.Close();
            return string.Join("; ", bad);
        });
    }
}
