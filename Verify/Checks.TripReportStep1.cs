using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 4: New Trip Report step 1 is the one card "Stores, DRs &amp; times": Truck time in / out on top (side by side, above the stores title),
/// no "Plant gate &amp; sign-off" card, the six sign-off name boxes hidden and no longer required. Card badges: stores 1, incident 2, attachments 3 (2 without incidents).
/// </summary>
public static partial class Checks
{
    private static readonly string[] S1SignOff = { "txtDtrApprovedBy", "txtReturnCheckedBy", "txtDtrPreparedBy", "txtDrPreparedBy", "txtDrCheckedBy", "txtGuardName" };

    private static string S1Open(Func<TripReportView, Form, List<string>, string, int, string> body)
    {
        Fresh();
        int id = P4DeliveryWithStores();
        string no = NumberOf(id);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new P4Boxes();
            var (view, host) = TwMakeView();
            var problems = new List<string>();
            typeof(TripReportView).GetMethod("OpenNewTripReport", NonPub)!.Invoke(view, null); Pump(500);
            PickMain(view, no);
            Pump(300);
            string extra = body(view, host, problems, no, id);
            if (extra.Length > 0) problems.Add(extra);
            host.Close();
            return string.Join(" | ", problems);
        });
    }

    [Check]
    public static string TripReportStep1_NoPlantGateCard() => S1Open((view, host, bad, no, id) =>
    {
        if (view.CurrentWizardStep != 1) bad.Add("not on step 1");
        foreach (var c in P4Walk(view))
            if (c.Visible && (c.Text ?? "").Contains("Plant gate & sign-off")) bad.Add($"a visible {c.GetType().Name} says '{c.Text}'");
        if (view.Controls.Find("pnlPlantGateCard", true).Length != 0) bad.Add("pnlPlantGateCard still exists");
        foreach (var nm in S1SignOff)
        {
            var tb = FieldOf<TextBox>(view, nm);
            if (tb == null) bad.Add(nm + " is gone (the control must stay)");
            else if (tb.Visible) bad.Add(nm + " is visible");
        }
        foreach (var cap in new[] { "DTR approved by", "Return checked by", "DTR prepared by", "DR prepared by", "DR checked by", "Guard name & sign" })
            if (P4Walk(view).OfType<Label>().Any(l => l.Visible && l.Text == cap)) bad.Add("the caption '" + cap + "' is visible");
        var header = view.Controls.Find("pnlStepperHeader", true).OfType<WizardStepHeader>().First();
        var names = (string[])typeof(WizardStepHeader).GetField("names", NonPub)!.GetValue(header)!;
        if (names[0] != "Stores, DRs & times") bad.Add("step 1 is named '" + names[0] + "'");
        return "";
    });

    [Check]
    public static string TripReportStep1_TimesAboveStoresTitle() => S1Open((view, host, bad, no, id) =>
    {
        // Dec 7: the Truck time in / out boxes are hidden (never required); the stores title is the first thing in the card.
        var tin0 = FieldOf<TextBox>(view, "txtTruckTimeIn")!; var tout0 = FieldOf<TextBox>(view, "txtTruckTimeOut")!;
        if (tin0.Visible || tout0.Visible) bad.Add("the truck time boxes are visible");
        if (P4Walk(view).OfType<Label>().Any(x => x.Visible && (x.Text == "Truck time in" || x.Text == "Truck time out"))) bad.Add("a Truck time caption is visible");
        return "";
#pragma warning disable CS0162
        var stores = TwPanel(view, "pnlStep1Stores");
        var tin = FieldOf<TextBox>(view, "txtTruckTimeIn")!; var tout = FieldOf<TextBox>(view, "txtTruckTimeOut")!;
        var title = FieldOf<Label>(view, "lblMultiDropDetails")!;
        foreach (var (tb, nm) in new[] { (tin, "Truck time in"), (tout, "Truck time out") })
        {
            if (!tb.Visible) bad.Add(nm + " is not visible");
            if (!TwInside(tb, stores)) bad.Add(nm + " is not inside the stores card");
        }
        int yIn = tin.PointToScreen(Point.Empty).Y, yOut = tout.PointToScreen(Point.Empty).Y, yTitle = title.PointToScreen(Point.Empty).Y;
        if (yIn + tin.Height > yTitle || yOut + tout.Height > yTitle) bad.Add($"the times (y {yIn}/{yOut}, h {tin.Height}) are not above the stores title (y {yTitle})");
        if (Math.Abs(yIn - yOut) > 2) bad.Add($"the times are not on one row (y {yIn} vs {yOut})");
        if (tout.PointToScreen(Point.Empty).X <= tin.PointToScreen(Point.Empty).X) bad.Add("Truck time out is not to the right of Truck time in");
        foreach (var cap in new[] { "Truck time in", "Truck time out" })
        {
            var l = P4Walk(stores).OfType<Label>().FirstOrDefault(x => x.Text == cap && x.Visible);
            if (l == null) bad.Add("no visible caption '" + cap + "' in the stores card");
            else if (l.PointToScreen(Point.Empty).Y >= yIn) bad.Add("the caption '" + cap + "' is not above its box");
        }
        return "";
#pragma warning restore CS0162
    });

    [Check]
    public static string TripReportStep1_SaveWithoutSignoffNames() => S1Open((view, host, bad, no, id) =>
    {
        var T = typeof(TripReportView);
        var grid = FieldOf<DataGridView>(view, "gridStores")!;
        int n = 0;
        foreach (DataGridViewRow r in grid.Rows)
        {
            if (r.IsNewRow) continue;
            r.Cells["colIn"].Value = n == 0 ? "8:42 PM" : "9:10 PM"; r.Cells["colOut"].Value = n == 0 ? "9:00 PM" : "9:30 PM";
            r.Cells["colRep"].Value = n == 0 ? "Maria Santos" : "Ana Reyes";
            r.Cells["colDr"].Value = (5001 + n).ToString();
            n++;
        }
        T.GetMethod("RecalculateTotalsFromStoreGrid", NonPub)!.Invoke(view, null);
        FieldOf<TextBox>(view, "txtTruckTimeIn")!.Text = "7:30 PM"; FieldOf<TextBox>(view, "txtTruckTimeOut")!.Text = "8:00 PM";
        foreach (var nm in S1SignOff) if (FieldOf<TextBox>(view, nm)!.Text.Length != 0) bad.Add(nm + " is not empty to start with");
        Pump(200);
        if (!view.TryNextStep()) bad.Add("Next (step 1) refused a report with times and stores but no sign-off names");
        Pump(300);
        if (view.CurrentWizardStep != 2) bad.Add("after Next the form is on step " + view.CurrentWizardStep);
        P4Save(view);
        if (Long("SELECT COUNT(*) FROM TripReports WHERE DeliveryId = @d AND Status = 'Completed'", ("@d", id)) != 1) bad.Add("the report was not saved without the sign-off names");
        return "";
    });

    [Check]
    public static string TripReportStep1_CardNumbers() => S1Open((view, host, bad, no, id) =>
    {
        // the badge is painted by the card header: check the numbers the cards are built with
        string src = File.ReadAllText(Path.Combine(RepoRoot(), "Views", "TripReportView.Layout.cs"));
        if (!System.Text.RegularExpressions.Regex.IsMatch(src, @"CreateSectionCard\(""1"", ""Stores, DRs & times""")) bad.Add("the stores card badge is not 1");
        if (!System.Text.RegularExpressions.Regex.IsMatch(src, @"CreateSectionCard\(""2"", ""Incident / Damage Report""")) bad.Add("the incident card badge is not 2");
        if (!System.Text.RegularExpressions.Regex.IsMatch(src, @"IncidentStepOn \? ""3"" : ""2""")) bad.Add("the attachments badge is not 3 / 2");
        return "";
    });
}
