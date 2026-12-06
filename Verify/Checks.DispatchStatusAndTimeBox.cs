using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>Dec 6: the Dispatch Status list offers Scheduled, Current and Cancelled only; Departure Time is a plain box with the clock inside.</summary>
public static partial class Checks
{
    [Check]
    public static string DispatchStatus_NoCompletedOption_ExistingCompletedStillShows()
    {
        Fresh();
        MJdatabase.RunOneTimeMigrations();
        MJdatabase.RegisterCompanyStore("CLIENT A", "A-1", "Store One", "Tarlac");
        int done = Seed.Delivery("CLIENT A", "Completed");
        int open = Seed.Delivery("CLIENT A", "Scheduled");
        Exec("UPDATE Deliveries SET DispatchDate = @d WHERE Id = @i", ("@d", DateTime.Today.AddDays(5).ToString("yyyy-MM-dd")), ("@i", open));   // a future date, so the app does not move it to Current by itself
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var view = DcMakeView(out var host);
            var T = typeof(DispatchManagementView);
            var bad = new List<string>();
            var cb = DcGet<ComboBox>(view, "cbStatus");
            string Items() => string.Join("|", cb.Items.Cast<object>().Select(o => cb.GetItemText(o)));
            view.OpenNewOrderForm(); Pump(300);
            if (Items() != "Scheduled|Current") bad.Add("new order offers: " + Items());
            if (Items().Contains("Cancelled")) bad.Add("a new order still offers Cancelled: " + Items());
            void Bind(int id) { T.GetMethod("BindDeliveryToForm", DcF)!.Invoke(view, new object?[] { MJdatabase.GetDeliveries().First(d => d.Id == id) }); Pump(400); }
            Bind(done);
            if (cb.SelectedItem as string != "Completed") bad.Add("a Completed order shows \"" + cb.SelectedItem + "\"");
            Bind(open);
            if (cb.SelectedItem as string != "Scheduled") bad.Add("a Scheduled order shows \"" + cb.SelectedItem + "\"");
            if (Items() != "Scheduled|Current") bad.Add("after a Completed order the list offers: " + Items());
            view.OpenNewOrderForm(); Pump(300);
            if (Items() != "Scheduled|Current") bad.Add("a new order after that offers: " + Items());
            if (MJdatabase.GetDeliveries().First(d => d.Id == done).Status != "Completed") bad.Add("the stored status of the Completed order changed");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string DepartureTime_TextBoxWithClockInside()
    {
        Fresh();
        MJdatabase.RunOneTimeMigrations();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var view = DcMakeView(out var host);
            var T = typeof(DispatchManagementView);
            var bad = new List<string>();
            view.OpenNewOrderForm(); Pump(300);
            view.GoToStep(3); Pump(500);
            var time = DcGet<ComboBox>(view, "cbDepartureTime");
            var clock = DcGet<Button>(view, "btnPickAnalogTime");
            var date = DcGet<DateTimePicker>(view, "dtpDispatchDate");
            if (clock.Parent != time.Parent) bad.Add("the clock is not beside the box's own panel");
            var tb = time.Bounds; var cb = clock.Bounds;
            if (cb.Right > tb.Right || cb.Left < tb.Left + tb.Width / 2 || cb.Top < tb.Top - 1 || cb.Bottom > tb.Bottom + 1) bad.Add($"clock {cb} is not inside the right edge of the box {tb}");
            if (time.Parent!.Controls.GetChildIndex(clock) > time.Parent.Controls.GetChildIndex(time)) bad.Add("the clock is behind the box (the arrow would show)");
            if (Math.Abs(time.Parent.Width - date.Width) > 4) bad.Add($"width {time.Parent.Width} vs Dispatch Date {date.Width}");
            if (Math.Abs(time.Height - date.Height) > 4) bad.Add($"height {time.Height} vs Dispatch Date {date.Height}");
            if (time.Items.Count != 0) bad.Add("the box has a list of times");
            // typing still works and is validated the same way
            var problem = T.GetMethod("DepartureTimeProblem", DcF)!;
            time.Text = "9:30 AM";
            if (problem.Invoke(view, null) != null) bad.Add("9:30 AM was refused");
            time.Text = "banana";
            if (problem.Invoke(view, null) == null) bad.Add("\"banana\" was accepted");
            time.Text = "";
            if (problem.Invoke(view, null) == null) bad.Add("a blank time was accepted");
            host.Close();
            return string.Join("; ", bad);
        });
    }
}
