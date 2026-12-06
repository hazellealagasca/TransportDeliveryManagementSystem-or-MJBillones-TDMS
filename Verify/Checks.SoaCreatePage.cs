using System.Drawing;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 4: "＋ Create Statement of Account" opens a separate page, "Creation of Statement of Account", built like the Service Invoice creation page:
/// Back, title + one-line description, count line, search, primary "Statement ▸" (greyed until a trip report is ticked) and the completed trip
/// reports waiting for a statement, for all clients. A statement is for ONE client. "Statement ▸" opens the statement form with those trips.
/// </summary>
public static partial class Checks
{
    private static DataGridView ScGrid(Control ready) => Descend(ready).OfType<DataGridView>().First();
    private static Button ScGo(Control ready) => Descend(ready).OfType<Button>().First(b => b.Text == "Create Statement Of Account");
    private static TextBox ScSearch(Control ready) => Descend(ready).OfType<TextBox>().First();
    private static void ScTick(DataGridView g, int row, bool on = true) { g.Rows[row].Cells[0].Value = on; Pump(400); }
    private static int ScRowOf(DataGridView g, string client, int skip = 0) => g.Rows.Cast<DataGridViewRow>().Where(r => (r.Cells[3].Value as string) == client).Skip(skip).First().Index;

    [Check]
    public static string SoaCreatePage_CreateOpensPage_TitleBackSearch()
    {
        Fresh(); RunBackfill(); LockClient();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            var create = P5Get<Button>(view, "btnToggleForm"); var grid = P5Get<Control>(view, "gridSoa"); var form = P5Get<Control>(view, "pnlForm");
            var head = P5Get<Control>(view, "soaPageHeaderHost"); var ready = P5Get<Control>(view, "soaReadyBanner"); var back = P5Get<Button>(view, "btnSoaBack");
            create.PerformClick(); Pump(600);
            if (grid.Visible || form.Visible) bad.Add($"the list or the form is still shown (grid {grid.Visible}, form {form.Visible})");
            if (!head.Visible || !ready.Visible || !back.Visible) bad.Add($"page incomplete (header {head.Visible}, list {ready.Visible}, back {back.Visible})");
            if (back.Text != "←  Back to statements") bad.Add("Back text: " + back.Text);
            var hl = Descend(head).OfType<Label>().Select(l => l.Text).ToList();
            if (!hl.Contains("Creation of Statement of Account")) bad.Add("title missing: " + string.Join(" | ", hl));
            if (!hl.Contains("A statement of account bills the completed trips of one client. Tick the trip reports that are ready, then make the statement.")) bad.Add("subtitle missing: " + string.Join(" | ", hl));
            var search = ScSearch(ready);
            if (search.PlaceholderText != "Search trip report, client, destination…" && !Descend(ready).OfType<Control>().Any(c => c.Text == "Search trip report, client, destination…")) bad.Add("search placeholder is '" + search.PlaceholderText + "'");
            int waiting = MJdatabase.GetTripReportsWaitingForStatement().Count;
            var count = Descend(ready).OfType<Label>().Select(l => l.Text).FirstOrDefault(t => t.Contains("waiting for their Statement of Account"));
            if (count != $"{waiting} trip report{(waiting == 1 ? "" : "s")} waiting for their Statement of Account") bad.Add("count line: '" + count + "'");
            var go = ScGo(ready);
            if (go.Enabled) bad.Add("Statement ▸ is enabled with nothing ticked");
            if (Math.Abs(go.Font.SizeInPoints - UITheme.ButtonFontSize * UiZoom.Factor) > 0.1f) bad.Add($"Statement ▸ font {go.Font.SizeInPoints:0.##} pt");
            lock (boxes.Boxes) if (boxes.Boxes.Count > 0) bad.Add("a message box appeared: " + string.Join(" / ", boxes.Boxes));
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string SoaCreatePage_ListsWaitingTripReports()
    {
        Fresh(); RunBackfill(); LockClient(); LockClient("CLIENT B");
        foreach (var c in new[] { "CLIENT A", "CLIENT A", "CLIENT B" }) { int d = Seed.Delivery(client: c); Seed.TripReport(d); }
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            P5Get<Button>(view, "btnToggleForm").PerformClick(); Pump(600);
            var g = ScGrid(P5Get<Control>(view, "soaReadyBanner"));
            var want = MJdatabase.GetTripReportsWaitingForStatement();
            if (want.Count != 3) bad.Add("expected 3 waiting trip reports, the database says " + want.Count);
            if (g.Rows.Count != want.Count) bad.Add($"{g.Rows.Count} rows, {want.Count} trip reports waiting");
            var heads = string.Join("|", g.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).Select(c => c.HeaderText));
            foreach (var h in new[] { "Trip report #", "Dispatch", "Client", "Destination", "Date completed", "Waiting" }) if (!heads.Contains(h)) bad.Add("no '" + h + "' column (" + heads + ")");
            if (g.Columns[0] is not DataGridViewCheckBoxColumn) bad.Add("the first column is not a tick box");
            var shown = g.Rows.Cast<DataGridViewRow>().Select(r => r.Cells[1].Value as string ?? "").OrderBy(x => x).ToList();
            var exp = want.Select(w => w.TripReportNumber).OrderBy(x => x).ToList();
            if (!shown.SequenceEqual(exp)) bad.Add("trip report numbers differ: " + string.Join(",", shown) + " vs " + string.Join(",", exp));
            lock (boxes.Boxes) if (boxes.Boxes.Count > 0) bad.Add("a message box appeared: " + string.Join(" / ", boxes.Boxes));
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string SoaCreatePage_TickOneClientOnly()
    {
        Fresh(); RunBackfill(); LockClient(); LockClient("CLIENT B");
        foreach (var c in new[] { "CLIENT A", "CLIENT A", "CLIENT B" }) { int d = Seed.Delivery(client: c); Seed.TripReport(d); }
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            P5Get<Button>(view, "btnToggleForm").PerformClick(); Pump(600);
            var ready = P5Get<Control>(view, "soaReadyBanner"); var g = ScGrid(ready); var go = ScGo(ready);
            int a1 = ScRowOf(g, "CLIENT A"), b1 = ScRowOf(g, "CLIENT B");
            ScTick(g, a1);
            if (!go.Enabled) bad.Add("Statement ▸ is disabled with a trip report ticked");
            b1 = ScRowOf(g, "CLIENT B");
            if (!g.Rows[b1].Cells[0].ReadOnly) bad.Add("a row of another client can still be ticked (not read-only)");
            ScTick(g, b1);   // even a forced tick is refused
            b1 = ScRowOf(g, "CLIENT B");
            if (g.Rows[b1].Cells[0].Value is true) bad.Add("a row of client B is ticked next to client A");
            var hint = Descend(ready).OfType<Label>().Select(l => l.Text).FirstOrDefault(t => t.Contains("one client")) ?? "";
            if (!hint.Contains("CLIENT A")) bad.Add("no inline message about the one-client rule: '" + hint + "'");
            // a second row of the same client is fine
            int a2 = ScRowOf(g, "CLIENT A", 1); ScTick(g, a2);
            if (g.Rows.Cast<DataGridViewRow>().Count(r => r.Cells[0].Value is true) != 2) bad.Add("a second trip report of client A could not be ticked");
            // untick all: client B is free again
            ScTick(g, ScRowOf(g, "CLIENT A"), false); ScTick(g, ScRowOf(g, "CLIENT A", 1), false);
            if (g.Rows[ScRowOf(g, "CLIENT B")].Cells[0].ReadOnly) bad.Add("client B stays locked after everything is unticked");
            if (go.Enabled) bad.Add("Statement ▸ is enabled with nothing ticked");
            lock (boxes.Boxes) if (boxes.Boxes.Count > 0) bad.Add("a message box appeared: " + string.Join(" / ", boxes.Boxes));
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string SoaCreatePage_StatementOpensFormWithTicked()
    {
        Fresh(); RunBackfill(); LockClient(); LockClient("CLIENT B");
        foreach (var c in new[] { "CLIENT A", "CLIENT A", "CLIENT A", "CLIENT B" }) { int d = Seed.Delivery(client: c); Seed.TripReport(d); }
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            P5Get<Button>(view, "btnToggleForm").PerformClick(); Pump(600);
            var ready = P5Get<Control>(view, "soaReadyBanner"); var g = ScGrid(ready); var go = ScGo(ready);
            ScTick(g, ScRowOf(g, "CLIENT A")); ScTick(g, ScRowOf(g, "CLIENT A", 1));
            var tickedNos = g.Rows.Cast<DataGridViewRow>().Where(r => r.Cells[0].Value is true).Select(r => (r.Cells[1].Value as string ?? "") + "|" + (r.Cells[2].Value as string ?? "")).OrderBy(x => x).ToList();
            if (tickedNos.Count != 2) return "could not tick 2 rows (" + tickedNos.Count + ")";
            go.PerformClick(); Pump(1500);
            var form = P5Get<Control>(view, "pnlForm");
            if (!form.Visible) bad.Add("Statement ▸ did not open the form");
            if (ready.Visible || P5Get<Control>(view, "gridSoa").Visible) bad.Add("the page or the list is still shown behind the form");
            if (view.CurrentWizardStep != 1) bad.Add("the form is on step " + view.CurrentWizardStep + ", not step 1");
            if (!FieldOf<ComboBox>(view, "cbClient")!.Text.Trim().Equals("CLIENT A", StringComparison.OrdinalIgnoreCase)) bad.Add("client is '" + FieldOf<ComboBox>(view, "cbClient")!.Text + "'");
            var items = FieldOf<DataGridView>(view, "gridItems")!.Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow).ToList();
            if (items.Count != 2) bad.Add($"{items.Count} trips on the statement, want exactly 2");
            else
            {
                string all = string.Join(" ", items.SelectMany(r => r.Cells.Cast<DataGridViewCell>().Select(c => c.Value?.ToString() ?? "")));
                foreach (var no in tickedNos) if (!no.Split('|').Any(p => p.Length > 0 && all.Contains(p))) bad.Add("ticked trip " + no + " is not on the statement: " + all);
            }
            // Back from the form returns to the statement list
            view.DiscardAndCloseForm(); Pump(400);
            if (!P5Get<Control>(view, "gridSoa").Visible || form.Visible || ready.Visible) bad.Add("closing the form did not return to the statement list");
            lock (boxes.Boxes) if (boxes.Boxes.Count > 0) bad.Add("a message box appeared: " + string.Join(" / ", boxes.Boxes));
            host.Close();
            return string.Join("; ", bad);
        });
    }

    /// <summary>Why the control is not really visible on screen ("" when it is): hidden itself or a parent, zero size, outside the window, or under a visible sibling in front of it.</summary>
    private static string ScWhyNotShown(Control c, Form top)
    {
        if (c.Width <= 0 || c.Height <= 0) return $"size {c.Width}x{c.Height}";
        for (Control? p = c; p != null; p = p.Parent) if (!p.Visible) return p == c ? "itself hidden" : "parent " + p.GetType().Name + " '" + p.Name + "' hidden";
        var r = top.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
        if (!top.ClientRectangle.Contains(r)) return $"outside the window (button {r}, window {top.ClientRectangle})";
        for (Control n = c; n.Parent != null && n != top; n = n.Parent)
        {
            var p = n.Parent;
            var mine = n.Bounds;
            int myIx = p.Controls.GetChildIndex(n);
            foreach (Control s in p.Controls)
            {
                if (s == n || !s.Visible || p.Controls.GetChildIndex(s) >= myIx) continue;
                var inter = Rectangle.Intersect(s.Bounds, mine);
                if (inter.Width > 0 && inter.Height > 0) return $"covered by {s.GetType().Name} '{s.Name}' {s.Bounds} z{p.Controls.GetChildIndex(s)} ({s.Dock}) over {n.GetType().Name} '{n.Name}' {n.Bounds} z{myIx} ({n.Dock}) (in {p.GetType().Name} '{p.Name}' {p.Bounds}; siblings: {string.Join(", ", p.Controls.Cast<Control>().Select(x => x.GetType().Name + (x.Visible ? "" : "(hidden)") + x.Bounds + x.Dock))})";
            }
            if (p != top && !new Rectangle(Point.Empty, p.ClientSize).IntersectsWith(mine)) return $"{n.GetType().Name} '{n.Name}' is clipped away by {p.GetType().Name} '{p.Name}'";
        }
        return "";
    }

    [Check]
    public static string SoaCreatePage_StatementOpensForm_NextBarVisible()
    {
        Fresh(); RunBackfill(); LockClient();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            var create = P5Get<Button>(view, "btnToggleForm"); var ready = P5Get<Control>(view, "soaReadyBanner");
            var form = P5Get<Control>(view, "pnlForm");
            for (int round = 1; round <= 2; round++)
            {
                create.PerformClick(); Pump(600);
                ScTick(ScGrid(ready), 0);
                ScGo(ready).PerformClick(); Pump(1500);
                if (!form.Visible) { bad.Add($"round {round}: the form did not open"); break; }
                var next = Descend(view).OfType<Button>().FirstOrDefault(b => b.Text == "Next →");
                if (next == null) bad.Add($"round {round}: no Next → button");
                else
                {
                    var why = ScWhyNotShown(next, host);
                    if (why.Length > 0) bad.Add($"round {round}: Next → not shown: {why}");
                    var bar = P5Get<Control>(view, "pnlFormActionsBar");
                    var br = host.RectangleToClient(bar.RectangleToScreen(bar.ClientRectangle));
                    if (br.Bottom > host.ClientRectangle.Bottom || br.Bottom < host.ClientRectangle.Bottom - view.Height / 4) bad.Add($"round {round}: the action bar is not pinned at the bottom (bar {br}, window {host.ClientRectangle})");
                }
                if (round == 1) { view.DiscardAndCloseForm(); Pump(400); }
            }
            lock (boxes.Boxes) if (boxes.Boxes.Count > 0) bad.Add("a message box appeared: " + string.Join(" / ", boxes.Boxes));
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string SoaCreatePage_Back_ReturnsToList()
    {
        Fresh(); RunBackfill(); LockClient();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            var grid = P5Get<Control>(view, "gridSoa"); var ready = P5Get<Control>(view, "soaReadyBanner"); var back = P5Get<Button>(view, "btnSoaBack");
            var create = P5Get<Button>(view, "btnToggleForm"); var bar = P5Get<Control>(view, "pnlTopBar");
            create.PerformClick(); Pump(500);
            ScTick(ScGrid(ready), 0);
            back.PerformClick(); Pump(400);
            if (!grid.Visible || !bar.Visible || ready.Visible || back.Visible || P5Get<Control>(view, "pnlForm").Visible) bad.Add($"Back did not return to the list (grid {grid.Visible}, bar {bar.Visible}, page {ready.Visible}, back {back.Visible})");
            // reopening refreshes the list with nothing ticked
            create.PerformClick(); Pump(500);
            if (ScGrid(ready).Rows.Cast<DataGridViewRow>().Any(r => r.Cells[0].Value is true)) bad.Add("a tick survived Back and reopening");
            if (ScGo(ready).Enabled) bad.Add("Statement ▸ is enabled after reopening");
            lock (boxes.Boxes) if (boxes.Boxes.Count > 0) bad.Add("a message box appeared: " + string.Join(" / ", boxes.Boxes));
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string SoaCreatePage_Empty_ShowsMessage()
    {
        Fresh(); RunBackfill(); LockClient();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            P5Get<Button>(view, "btnToggleForm").PerformClick(); Pump(600);
            var ready = P5Get<Control>(view, "soaReadyBanner");
            string Msg() => Descend(ready).OfType<Label>().FirstOrDefault(l => l.Visible && l.Text.StartsWith("All caught up") || l.Visible && l.Text.StartsWith("No trip report matches"))?.Text ?? "";
            if (MJdatabase.GetTripReportsWaitingForStatement().Count != 0) return "the database is not empty";
            if (Msg() != "All caught up — no trip report is waiting for its Statement of Account.") bad.Add("empty message: '" + Msg() + "'");
            if (ScGo(ready).Enabled) bad.Add("Statement ▸ is enabled on an empty list");
            if (ScGrid(ready).Visible) bad.Add("the grid shows on an empty list");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string SoaCreatePage_Search_NoMatch_ShowsMessage()
    {
        Fresh(); RunBackfill(); LockClient();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            P5Get<Button>(view, "btnToggleForm").PerformClick(); Pump(600);
            var ready = P5Get<Control>(view, "soaReadyBanner");
            ScSearch(ready).Text = "zzz-no-such-trip"; Pump(700);
            var msg = Descend(ready).OfType<Label>().FirstOrDefault(l => l.Visible && l.Text.StartsWith("No trip report matches"))?.Text;
            if (msg != "No trip report matches your search.") bad.Add("no-match message: '" + msg + "'");
            if (ScGrid(ready).Visible) bad.Add("the grid shows with no match");
            ScSearch(ready).Text = ""; Pump(500);
            if (!ScGrid(ready).Visible || ScGrid(ready).Rows.Count != 1) bad.Add("clearing the search did not bring the row back");
            host.Close();
            return string.Join("; ", bad);
        });
    }
}
