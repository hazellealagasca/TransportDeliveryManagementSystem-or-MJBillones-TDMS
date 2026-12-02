using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

public static partial class Checks
{
    [DllImport("user32.dll")] private static extern IntPtr ChildWindowFromPointEx(IntPtr parent, POINT pt, uint flags);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr h, ref POINT p);
[DllImport("user32.dll", EntryPoint = "SendMessageW")] private static extern IntPtr TsSend(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern IntPtr GetFocus();
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

    /// <summary>The deepest window under a point of the host (what a real mouse click lands on).</summary>
    private static IntPtr TsDeepestAt(Form host, Point screen)
    {
        Control cur = host;
        while (true)
        {
            Control? hit = null;
            foreach (Control c in cur.Controls)   // index 0 is the front-most
                if (c.Visible && c.RectangleToScreen(c.ClientRectangle).Contains(screen)) { hit = c; break; }
            if (hit == null) return cur.Handle;
            cur = hit;
        }
    }

    /// <summary>A real click (button down / up on the window under the point) then real characters (WM_CHAR to the focused window).</summary>
    private static void TsClickAndType(Form host, Control box, string text)
    {
        var centre = box.PointToScreen(new Point(box.Width / 2, box.Height / 2));
        var h = TsDeepestAt(host, centre);
        var pt = new POINT { X = centre.X, Y = centre.Y }; ScreenToClient(h, ref pt);
        IntPtr l = (IntPtr)((pt.Y << 16) | (pt.X & 0xFFFF));
        TsSend(h, 0x0201, (IntPtr)1, l); TsSend(h, 0x0202, IntPtr.Zero, l);   // WM_LBUTTONDOWN / UP
        Pump(80);
        foreach (char c in text) { TsSend(GetFocus(), 0x0102, (IntPtr)c, IntPtr.Zero); Pump(20); }   // WM_CHAR
        Pump(80);
    }

    private static string TsRun(float zoom, int width, bool badCell = false)
    {
        Fresh();
        int deliveryId = P4DeliveryWithStores(); string dispatchNo = NumberOf(deliveryId);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            UiZoom.PersistToDisk = false;
            var bad = new List<string>();
            try
            {
                UiZoom.Set(zoom);
                using var boxes = new P4Boxes();
                using var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(100, 100), ClientSize = new Size(width, 900), Opacity = 0 };
                var view = new TripReportView { Dock = DockStyle.Fill };
                host.Controls.Add(view); host.Show(); Pump(2000);
                if (Math.Abs(UiZoom.Factor - 1f) > 0.001f) UiZoom.Apply(view);
                Pump(900);
                host.Activate(); Pump(200);
                typeof(TripReportView).GetMethod("OpenNewTripReport", NonPub)!.Invoke(view, null); Pump(500);
                PickMain(view, dispatchNo); Pump(500);
                view.GoToStep(1);
                if (badCell)
                {
                    // the cursor sits in a "Received by" cell holding digits (a name with numbers is refused by the grid)
                    var g = FieldOf<DataGridView>(view, "gridStores")!;
                    g.Focus(); g.CurrentCell = g.Rows[0].Cells["colRep"]; g.BeginEdit(true); Pump(100);
                    if (g.EditingControl is TextBox et) et.Text = "12";
                    Pump(100);
                }
                // a failed Next / Save with everything blank: every empty box is tinted
                view.TryNextStep(); Pump(400);
                var names = new[] { "txtTruckTimeIn", "txtTruckTimeOut", "txtDtrApprovedBy", "txtReturnCheckedBy", "txtDtrPreparedBy", "txtDrPreparedBy", "txtDrCheckedBy", "txtGuardName" };
                int marked = 0;
                foreach (var n in names)
                {
                    var tb = FieldOf<TextBox>(view, n)!;
                    bool pink = MissingInput.IsMarked(tb);
                    if (pink) marked++;
                    if (!tb.Visible) { bad.Add(n + " is not visible"); continue; }
                    var under = TsDeepestAt(host, tb.PointToScreen(new Point(tb.Width / 2, tb.Height / 2)));
                    if (under != tb.Handle) bad.Add($"{n}: a click lands on {Control.FromHandle(under)?.GetType().Name ?? "another window"} {Control.FromHandle(under)?.Name} instead of the box (box {tb.Bounds}, parent col/row)");
                    bool timeBox = n.StartsWith("txtTruckTime"); string probe = timeBox ? "12" : "ab" + n.Length;
                    TsClickAndType(host, tb, probe);
                    if (!tb.Focused) bad.Add(n + ": a click did not focus the box");
                    if (timeBox ? tb.Text.Length == 0 : tb.Text != probe) bad.Add($"{n}: typed '{probe}' but the box holds '{tb.Text}' (marked={pink})");
                    if (MissingInput.IsMarked(tb)) bad.Add(n + ": still tinted after typing");
                }
                if (marked < 4) bad.Add("expected the blank sign-off boxes to be marked after Next, only " + marked);
                host.Close();
            }
            finally { UiZoom.Set(1f); UiZoom.PersistToDisk = true; }
            return string.Join(" | ", bad);
        });
    }

    [Check] public static string TripSignOffTyping_BadReceivedByCell_DoesNotTrapTheSignOffBoxes() => TsRun(1f, 1500, true);
    [Check] public static string TripSignOffTyping_AfterFailedNext_EveryBoxTakesTyping() => TsRun(1f, 1500);
    [Check] public static string TripSignOffTyping_AfterFailedNext_EveryBoxTakesTyping_LargeDisplay() => TsRun(1.5f, 1500);
}
