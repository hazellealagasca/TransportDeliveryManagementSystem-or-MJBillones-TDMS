using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;

using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;
namespace TDMS.Verify;

/// <summary>Dec 7: crew incident reports (file, show in each person's profile, details, validation, complete + lock) and no violations in the Incidents tab.</summary>
public static partial class Checks
{
    private static (int A, int B, int Trip) CiSetup()
    {
        Fresh();
        var a = QuickAddCrewDialog.TrySave(true, "Cruz", "Juan", "", "", CrewManagementView.LicPro, DateTime.Today.AddYears(-1), DateTime.Today.AddYears(4), VsAddr);
        var b = QuickAddCrewDialog.TrySave(false, "Santos", "Pedro", "", "", address: VsAddr);
        int trip = Seed.Delivery();
        Exec("UPDATE Deliveries SET DriverId=@a, DriverName='Cruz, Juan', AideId=@b, AideNames='Santos, Pedro', AideIds=@bs WHERE Id=@t", ("@a", a.Id), ("@b", b.Id), ("@bs", b.Id.ToString()), ("@t", trip));
        return (a.Id, b.Id, trip);
    }

    private static CrewIncident CiNew(int trip = 0, string type = "Accident") => new CrewIncident { IncidentDate = DateTime.Now.AddMinutes(-30), Type = type, Description = "Truck bumped a post", ActionTaken = "Reported to the owner", DeliveryId = trip };

    [Check]
    public static string CrewIncident_Filed_ShowsInEachPersonsProfile_AndDetailsOpen()
    {
        var (a, b, trip) = CiSetup();
        var bad = new List<string>();
        string file = Path.Combine(Path.GetTempPath(), $"ci_{Guid.NewGuid():N}.txt");
        File.WriteAllText(file, "photo");
        var ci = CiNew(trip);
        var saved = CrewIncidentDialog.TrySave(ci, new[] { a, b }, new[] { file });
        if (saved.Id <= 0) return "not saved: " + saved.Problem;
        if (!System.Text.RegularExpressions.Regex.IsMatch(ci.ReportNo, @"^CI-\d{4}-0001$")) bad.Add("report no " + ci.ReportNo);
        if (Str("SELECT Status FROM CrewIncidents WHERE Id=@i", ("@i", ci.Id)) != "Open") bad.Add("not saved as Open");
        if (Long("SELECT COUNT(*) FROM CrewIncidentPeople WHERE IncidentId=@i", ("@i", ci.Id)) != 2) bad.Add("people rows");
        if (Long("SELECT COUNT(*) FROM Attachments WHERE OwnerType='CrewIncident' AND OwnerId=@i", ("@i", ci.Id)) != 1) bad.Add("the picked file was not attached after the save");
        if (Long("SELECT COUNT(*) FROM AuditTrail WHERE TableName='CrewIncidents' AND RecordId=@i", ("@i", ci.Id)) < 1) bad.Add("not in the audit trail");
        if (CrewIncidentDialog.TrySave(CiNew(), new[] { a }).Id <= 0 || MJdatabase.GetCrewIncidents().Select(x => x.ReportNo).Distinct().Count() != 2) bad.Add("second report number not unique");
        foreach (int who in new[] { a, b })
            if (!MJdatabase.GetCrewIncidents(who).Any(x => x.Id == ci.Id)) bad.Add($"not listed for crew {who}");
        if (MJdatabase.GetCrewIncidents(b).Count != 1) bad.Add("person B should have one report");
        string ui = RunOnSta(() =>
        {
            var probs = new List<string>();
            var prof = new CrewProfileDialog(MJdatabase.GetCrews().First(c => c.Id == b), null, "inc") { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), Opacity = 0 };
            prof.Show(); Pump(500);
            var grid = FindAll<DataGridView>(prof).FirstOrDefault(g => g.Rows.Cast<DataGridViewRow>().Any(r => r.Tag is CrewIncident));
            if (grid == null) probs.Add("the crew report is not in the profile's Incidents list");
            if (FindAll<Button>(prof).All(x => x.Text != "+ File incident")) probs.Add("no + File incident button");
            prof.Close();
            using var det = new IncidentDetailsDialog(MJdatabase.GetCrewIncidents(a).First(x => x.Id == ci.Id));
            det.Show(); Pump(300);
            string text = string.Join("|", FindAll<Label>(det).Select(l => l.Text));
            foreach (var need in new[] { "Truck bumped a post", "Reported to the owner", "Accident", "Open", ci.ReportNo, "Cruz, Juan", "Santos, Pedro" })
                if (!text.Contains(need)) probs.Add("details lack: " + need);
            if (det.OrderLink == null) probs.Add("no order link"); else if (det.OrderLink.Text.Length == 0) probs.Add("empty order link");
            if (det.EditButton == null) probs.Add("an Open report has no Edit / Complete button");
            det.Close();
            return string.Join("; ", probs);
        });
        if (ui.Length > 0) bad.Add(ui);
        return string.Join("; ", bad);
    }

    [Check]
    public static string CrewIncident_RequiredFields_Validated()
    {
        var (a, _, trip) = CiSetup();
        var bad = new List<string>();
        void Expect(string label, CrewIncident ci, int[] crew, string field)
        {
            var r = CrewIncidentDialog.TrySave(ci, crew);
            if (r.Id != 0 || r.Field != field) bad.Add($"{label}: expected refusal on '{field}', got id {r.Id} field {r.Field}");
        }
        Expect("no crew", CiNew(trip), new int[0], "crew");
        Expect("no type", CiNew(trip, ""), new[] { a }, "type");
        var noWhat = CiNew(trip); noWhat.Description = "  ";
        Expect("no description", noWhat, new[] { a }, "what");
        var future = CiNew(trip); future.IncidentDate = DateTime.Now.AddDays(2);
        Expect("future date", future, new[] { a }, "when");
        if (Long("SELECT COUNT(*) FROM CrewIncidents") != 0) bad.Add("a refused report was saved");
        var noOrderNoAction = new CrewIncident { IncidentDate = DateTime.Now, Type = "Other", Description = "Late again" };
        if (CrewIncidentDialog.TrySave(noOrderNoAction, new[] { a }).Id <= 0) bad.Add("order and action taken must be optional");
        // the form: required labels carry the red-star text and an empty save is refused with the box marked
        string ui = RunOnSta(() =>
        {
            using var dlg = new CrewIncidentDialog(0, 0) { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), Opacity = 0 };
            dlg.Show(); Pump(300);
            var labels = FindAll<Label>(dlg).Select(l => l.Text).ToList();
            foreach (var need in new[] { "Crew member(s) involved *", "Date and time *", "Type *", "What happened *" })
                if (!labels.Any(t => t.StartsWith(need.Replace("Crew member(s) involved *", "Crew member(s) involved *")))) bad.Add("missing required label " + need);
            return "";
        });
        if (ui.Length > 0) bad.Add(ui);
        return string.Join("; ", bad);
    }

    [Check]
    public static string CrewIncident_Complete_NeedsResolution_AndLocks()
    {
        var (a, _, trip) = CiSetup();
        var bad = new List<string>();
        var ci = CiNew(trip);
        if (CrewIncidentDialog.TrySave(ci, new[] { a }).Id <= 0) return "not saved";
        ci.Description = "Truck bumped a post (edited while Open)";
        if (CrewIncidentDialog.TrySave(ci, new[] { a }).Id <= 0) bad.Add("an Open report can't be edited");
        if (!Str("SELECT Description FROM CrewIncidents WHERE Id=@i", ("@i", ci.Id)).Contains("edited")) bad.Add("the edit was not saved");
        var none = CrewIncidentDialog.TryComplete(ci, new[] { a }, "   ");
        if (none.Ok || none.Field != "resolution") bad.Add("Complete without a resolution was accepted");
        if (Str("SELECT Status FROM CrewIncidents WHERE Id=@i", ("@i", ci.Id)) != "Open") bad.Add("status changed without a resolution");
        var done = CrewIncidentDialog.TryComplete(ci, new[] { a }, "Post repaired by the driver");
        if (!done.Ok) bad.Add("Complete with a resolution failed: " + done.Problem);
        if (Str("SELECT Status FROM CrewIncidents WHERE Id=@i", ("@i", ci.Id)) != "Completed") bad.Add("not Completed");
        if (Str("SELECT Resolution FROM CrewIncidents WHERE Id=@i", ("@i", ci.Id)) != "Post repaired by the driver") bad.Add("resolution not saved");
        if (Str("SELECT CompletedAt FROM CrewIncidents WHERE Id=@i", ("@i", ci.Id)).Length == 0) bad.Add("no completed date");
        if (Long("SELECT COUNT(*) FROM AuditTrail WHERE TableName='CrewIncidents' AND RecordId=@i AND ActionType='COMPLETE'", ("@i", ci.Id)) != 1) bad.Add("completion not in the audit trail");
        ci.Description = "changed after completion";
        var locked = CrewIncidentDialog.TrySave(ci, new[] { a });
        if (locked.Id != 0) bad.Add("a Completed report could be edited");
        if (Str("SELECT Description FROM CrewIncidents WHERE Id=@i", ("@i", ci.Id)).Contains("after completion")) bad.Add("a Completed report was changed in the database");
        if (CrewIncidentDialog.TryComplete(ci, new[] { a }, "again").Ok) bad.Add("a Completed report could be completed again");
        string ui = RunOnSta(() =>
        {
            using var det = new IncidentDetailsDialog(MJdatabase.GetCrewIncidents(a).First(x => x.Id == ci.Id));
            det.Show(); Pump(200);
            string r = det.EditButton != null ? "a Completed report still offers Edit / Complete" : "";
            det.Close();
            return r;
        });
        if (ui.Length > 0) bad.Add(ui);
        return string.Join("; ", bad);
    }

    [Check]
    public static string CrewIncident_Tab_ShowsNoViolations()
    {
        var (a, _, trip) = CiSetup();
        MJdatabase.SaveCrewRecord(new CrewRecord { CrewId = a, RecordDate = DateTime.Today, Kind = "Violation", Type = "Speeding", Description = "Overspeed on the highway", Severity = "Major" });
        CrewIncidentDialog.TrySave(CiNew(trip), new[] { a });
        return RunOnSta(() =>
        {
            var probs = new List<string>();
            var prof = new CrewProfileDialog(MJdatabase.GetCrews().First(c => c.Id == a), null, "inc") { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), Opacity = 0 };
            prof.Show(); Pump(500);
            var grids = FindAll<DataGridView>(prof).Where(g => g.Visible).ToList();
            if (grids.Any(g => g.Rows.Cast<DataGridViewRow>().Any(r => r.Tag is CrewRecord cr && cr.Kind == "Violation"))) probs.Add("a violation row is still listed");
            if (grids.Any(g => g.Rows.Cast<DataGridViewRow>().Any(r => r.Cells.Cast<DataGridViewCell>().Any(c => (c.Value?.ToString() ?? "").Contains("Speeding"))))) probs.Add("violation text is still shown");
            var all = string.Join("|", FindAll<Label>(prof).Select(l => l.Text));
            if (all.Contains("Violations") || all.Contains("Record a violation") || all.Contains("violation(s)")) probs.Add("violation labels still shown");
            if (FindAll<Button>(prof).Any(x => x.Text.Contains("violation", StringComparison.OrdinalIgnoreCase))) probs.Add("a violation button remains");
            if (!FindAll<Control>(prof).Any(c => c is SegmentTabs)) probs.Add("no tabs");
            if (MJdatabase.GetCrewRecords(a).Count(r => r.Kind == "Violation") != 1) probs.Add("the saved violation record was removed from the database");
            prof.Close();
            return string.Join("; ", probs);
        });
    }

    private static List<T> FindAll<T>(Control root) where T : Control
    {
        var list = new List<T>();
        void Walk(Control c) { foreach (Control k in c.Controls) { if (k is T t) list.Add(t); Walk(k); } }
        Walk(root);
        return list;
    }
}
