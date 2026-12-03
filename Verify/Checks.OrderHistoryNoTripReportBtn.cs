using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>Dec 3: the Order History details panel of a completed dispatch no longer has a "Trip report" button (Print trip report stays).</summary>
public static partial class Checks
{
    [Check]
    public static string OrderHistory_CompletedPanel_NoTripReportButton()
    {
        Fresh(); MJdatabase.RunOneTimeMigrations(); RunBackfill();
        int id = Seed.Delivery("CLIENT A"); Seed.TripReport(id);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var view = new OrderHistoryView();
            var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ClientSize = new Size(1500, 900) };
            view.Dock = DockStyle.Fill; host.Controls.Add(view); host.Show();
            Pump(1500);
            var t = typeof(OrderHistoryView);
            var tabs = (SegmentTabs)t.GetField("tabs", OhF)!.GetValue(view)!;
            var grid = (DataGridView)t.GetField("grid", OhF)!.GetValue(view)!;
            var preview = (Control)t.GetField("preview", OhF)!.GetValue(view)!;
            tabs.Selected = 0; Pump(300);
            var row = grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => r.Tag is TxRecord tx && tx.Source is Delivery d && d.Id == id);
            if (row == null) { host.Close(); return "the seeded dispatch row was not listed"; }
            grid.CurrentCell = row.Cells[0]; Pump(300);
            IEnumerable<Control> All(Control c) => c.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(All(x)));
            var texts = All(preview).OfType<Button>().Select(b => b.Text).ToList();
            var msg = new List<string>();
            var trips = texts.Where(s => s.EndsWith("Trip Report")).ToList();
            if (trips.Count != 1) msg.Add("expected exactly one button ending 'Trip Report', found " + trips.Count + ": " + string.Join(" | ", texts));
            if (texts.Any(s => s.Contains("Print trip report", StringComparison.OrdinalIgnoreCase))) msg.Add("a 'Print trip report' button is still in the panel: " + string.Join(" | ", texts));
            if (texts.Any(s => s.EndsWith("Trip report"))) msg.Add("an old lower-case 'Trip report' button is in the panel");
            // Clicking would open the print preview, so the wiring is read from the source instead.
            var src = File.ReadAllText(Path.Combine(RepoRoot(), "Views", "OrderHistoryView.cs"));
            var line = src.Split('\n').FirstOrDefault(l => l.Contains("Act(\"") && l.Contains("Trip Report\"")) ?? "";
            if (!line.Contains("PrintHelper.PrintOfficialTripReport") || line.Contains("OnTripReportRequested")) msg.Add("the Trip Report button is not wired to PrintOfficialTripReport");
            host.Close();
            return string.Join("; ", msg);
        });
    }
}
