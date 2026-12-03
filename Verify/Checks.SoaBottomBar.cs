using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>Dec 3: the bottom action bar (Back / Print / Next or Save) is pinned to the very bottom of the screen and is only as tall as its buttons: no empty strip under it.</summary>
public static partial class Checks
{
    private static IEnumerable<Button> VisibleButtonsIn(Control c)
    {
        foreach (Control k in c.Controls)
        {
            if (!k.Visible) continue;
            if (k is Button b) yield return b;
            foreach (var d in VisibleButtonsIn(k)) yield return d;
        }
    }

    /// <summary>The bar's bottom edge reaches the screen's client bottom, the bar is no taller than its buttons plus padding, and the buttons sit with even space above and below.</summary>
    private static string BarAtBottom(Control screen, Control bar, string tag)
    {
        if (!bar.Visible) return tag + ": the bar is not visible";
        var sb = new List<string>();
        int bottom = screen.PointToClient(bar.PointToScreen(new Point(0, bar.Height))).Y;
        int gap = screen.ClientSize.Height - screen.Padding.Bottom - bottom;   // the screen's own margin is not a gap
        if (Math.Abs(gap) > 2) sb.Add($"the bar ends {gap}px from the screen bottom");
        var btns = VisibleButtonsIn(bar).Select(b => bar.PointToClient(b.PointToScreen(Point.Empty))).Zip(VisibleButtonsIn(bar), (p, b) => (top: p.Y, bottom: p.Y + b.Height)).ToList();
        if (btns.Count == 0) sb.Add("the bar shows no button");
        else
        {
            int above = btns.Min(x => x.top), below = bar.Height - btns.Max(x => x.bottom);
            int max = (int)Math.Round(24 * bar.DeviceDpi / 96f);
            if (above > max || below > max) sb.Add($"empty space inside the bar (above {above}px, below {below}px, bar {bar.Height}px)");
            if (Math.Abs(above - below) > 8) sb.Add($"uneven padding in the bar (above {above}px, below {below}px)");
        }
        return sb.Count == 0 ? "" : $"{tag}: " + string.Join(", ", sb);
    }

    private static string BarChain(Control bar, Control stop)
    {
        var sb = new System.Text.StringBuilder();
        for (Control? c = bar; c != null; c = c.Parent)
        {
            sb.Append($"[{c.GetType().Name}:{c.Name} dock={c.Dock} {c.Bounds} pad={c.Padding}]");
            if (c == stop) break;
            sb.Append(" < ");
        }
        return sb.ToString();
    }

    private static Form FullHdHost() => new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ClientSize = new Size(1920, 1080), FormBorderStyle = FormBorderStyle.None };

    [Check]
    public static string SoaBottomBar_ViewOnly_New_Edit_BarIsAtTheBottom()
    {
        Fresh(); RunBackfill(); LockClient();
        int d = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d);
        int paidSoa = SoaWithInvoice(d, "SI-9701", 1000m, out int invId);
        Exec("UPDATE StatementsOfAccount SET Status='Paid' WHERE Id=@i", ("@i", paidSoa));
        Exec("UPDATE Invoices SET Status='Paid' WHERE Id=@i", ("@i", invId));
        Seed.Receipt(invId, 1000m, "7101", paidSoa);
        int d2 = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d2);
        int openSoa = SoaWithInvoice(d2, "SI-9702", 500m, out _);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var host = FullHdHost();
            var hub = new FinanceHubView("StatementOfAccount") { Dock = DockStyle.Fill };
            host.Controls.Add(hub); host.Show(); Pump(1500);
            var view = FindFirst<StatementOfAccountView>(hub);
            if (view == null) return "statement screen not found";
            var T = typeof(StatementOfAccountView);
            var bar = (Control)T.GetField("pnlFormActionsBar", SwF)!.GetValue(view)!;
            var bad = new List<string>();
            void Probe(string tag, int step)
            {
                view.GoToStep(step); Pump(300);
                string r = BarAtBottom(view, bar, tag + " step " + step); if (r.Length > 0) bad.Add(r);
            }
            void Open(int id) => T.GetMethod("OpenEditStatement", SwF)!.Invoke(view, new object[] { MJdatabase.GetStatementOfAccountById(id)! });
            Open(paidSoa); Pump(900);
            foreach (int s in new[] { 1, 2, 3 }) Probe("view-only", s);
            T.GetMethod("SetFormVisibility", SwF)!.Invoke(view, new object[] { false });
            Open(openSoa); Pump(900);
            foreach (int s in new[] { 1, 2, 3 }) Probe("edit", s);
            T.GetMethod("SetFormVisibility", SwF)!.Invoke(view, new object[] { false });
            T.GetMethod("OpenNewStatement", SwF)!.Invoke(view, null); Pump(700);
            foreach (int s in new[] { 1 }) Probe("new", s);
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string SoaBottomBar_OtherWizardScreens_BarIsAtTheBottom()
    {
        Fresh(); RunBackfill();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var bad = new List<string>();
            foreach (var (tab, type) in new[] { ("Billing", typeof(BillingView)), ("Collections", typeof(CollectionView)) })
            {
                using var host = FullHdHost();
                var hub = new FinanceHubView(tab) { Dock = DockStyle.Fill };
                host.Controls.Add(hub); host.Show(); Pump(1500);
                var view = (Control?)FindFirst<BillingView>(hub) ?? FindFirst<CollectionView>(hub);
                if (view == null || view.GetType() != type) { bad.Add(tab + ": screen not found"); continue; }
                type.GetMethod("OpenNewRecordForm", SwF)!.Invoke(view, null); Pump(800);
                var bar = (Control)type.GetField("pnlFormActionsBar", SwF)!.GetValue(view)!;
                string r = BarAtBottom(view, bar, tab); if (r.Length > 0) bad.Add(r + " " + BarChain(bar, view));
                host.Close();
            }
            return string.Join("; ", bad);
        });
    }
}
