using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 4: the statement history table reads Date | SOA number | Trip reports | Client | Amount | What happened. Every trip report of the statement is listed
/// (one per line), the amount is never empty, and no column is narrower than the SOA number or the longest trip report number.
/// </summary>
public static partial class Checks
{
    private const string ShTr1 = "TRIP-20261128-004839-98276", ShTr2 = "TRIP-20261128-004912-11034";

    private static (int soaId, string soaNo) ShSavedStatement()
    {
        int d1 = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d1);
        int d2 = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d2);
        int soa = Seed.Soa(status: "Paid", total: 66228.84m);
        int i1 = Seed.SoaItem(soa, d1), i2 = Seed.SoaItem(soa, d2);
        Exec("UPDATE StatementOfAccountItems SET TripReportNumber=@n, TripNumber=1 WHERE Id=@i", ("@n", ShTr1), ("@i", i1));
        Exec("UPDATE StatementOfAccountItems SET TripReportNumber=@n, TripNumber=2 WHERE Id=@i", ("@n", ShTr2), ("@i", i2));
        string no = MJdatabase.GetStatementOfAccountById(soa)!.SoaNumber;
        MJdatabase.LogAuditTrail("ADD", "StatementsOfAccount", soa, no, "TotalAmount", "", "66,228.84", $"Statement {no} for CLIENT A created: 2 line(s), PHP 66,228.84");
        return (soa, no);
    }

    private static string ShOpenHistory(Func<StatementOfAccountView, DataGridView, int, string> body)
    {
        Fresh(); RunBackfill();
        var (soa, _) = ShSavedStatement();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var view = new StatementOfAccountView();
            using var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), Size = new Size(1500, 900), Opacity = 0 };
            view.Dock = DockStyle.Fill; host.Controls.Add(view); host.Show();
            Pump(800);
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            typeof(StatementOfAccountView).GetMethod("OpenEditStatement", F)!.Invoke(view, new object[] { MJdatabase.GetStatementOfAccountById(soa)! });
            Pump(900);
            var g = (DataGridView)typeof(StatementOfAccountView).GetField("gridSoaHistory", F)!.GetValue(view)!;
            string r = body(view, g, soa);
            host.Close();
            return r;
        });
    }

    [Check]
    public static string SoaHistory_Columns_Order()
        => ShOpenHistory((view, g, soa) =>
        {
            var heads = g.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText).ToList();
            string want = "Date|SOA number|Trip reports|Client|Amount|What happened";
            return string.Join("|", heads) == want ? "" : "headers: " + string.Join("|", heads);
        });

    [Check]
    public static string SoaHistory_Row_FilledFromStatement()
        => ShOpenHistory((view, g, soa) =>
        {
            var bad = new List<string>();
            var s = MJdatabase.GetStatementOfAccountById(soa)!;
            if (g.Rows.Count == 0) return "no history rows";
            var row = g.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => (r.Cells["hWhat"].Value?.ToString() ?? "").StartsWith("Saved"));
            if (row == null) return "no 'Saved' row: " + string.Join(" / ", g.Rows.Cast<DataGridViewRow>().Select(r => r.Cells["hWhat"].Value));
            if ((row.Cells["hSoaNo"].Value?.ToString() ?? "") != s.SoaNumber) bad.Add("SOA number: " + row.Cells["hSoaNo"].Value);
            if ((row.Cells["hClient"].Value?.ToString() ?? "") != s.ClientName) bad.Add("client: " + row.Cells["hClient"].Value);
            string trips = row.Cells["hTrips"].Value?.ToString() ?? "";
            var lines = trips.Split('\n').Select(x => x.Trim()).ToList();
            if (!lines.Contains(ShTr1) || !lines.Contains(ShTr2) || lines.Count != 2) bad.Add("trip reports: " + trips.Replace("\n", " | "));
            string amt = row.Cells["hAmount"].Value?.ToString() ?? "";
            if (amt.Length == 0 || amt != "₱" + s.TotalAmount.ToString("N2")) bad.Add($"amount '{amt}' vs total {s.TotalAmount:N2}");
            if (!(row.Cells["hWhat"].Value?.ToString() ?? "").Contains("by")) bad.Add("what happened: " + row.Cells["hWhat"].Value);
            if (g.Rows.Cast<DataGridViewRow>().Any(r => (r.Cells["hAmount"].Value?.ToString() ?? "").Length == 0)) bad.Add("a row has an empty amount");
            return string.Join("; ", bad);
        });

    [Check]
    public static string SoaHistory_NoTruncation_100_150()
    {
        string res100 = ShOpenHistory((view, g, soa) => ShWidths(g));
        if (res100.Length > 0) return "100%: " + res100;
        UiZoom.PersistToDisk = false;
        try
        {
            UiZoom.Set(1.5f);
            return ShOpenHistory((view, g, soa) => { UiZoom.Apply(view); Pump(500); return ShWidths(g); }) is { Length: > 0 } r ? "150%: " + r : "";
        }
        finally { UiZoom.Set(1f); UiZoom.PersistToDisk = true; }
    }

    private static string ShWidths(DataGridView g)
    {
        var bad = new List<string>();
        var font = g.DefaultCellStyle.Font ?? g.Font;
        string soaNo = g.Rows[0].Cells["hSoaNo"].Value?.ToString() ?? "";
        int needSoa = TextRenderer.MeasureText(soaNo, font).Width, needTr = Math.Max(TextRenderer.MeasureText(ShTr1, font).Width, TextRenderer.MeasureText(ShTr2, font).Width);
        int wSoa = g.Columns["hSoaNo"]!.Width, wTr = g.Columns["hTrips"]!.Width;
        if (wSoa < needSoa) bad.Add($"SOA number column {wSoa}px < text {needSoa}px");
        if (wTr < needTr) bad.Add($"Trip reports column {wTr}px < text {needTr}px");
        foreach (DataGridViewColumn c in g.Columns)
        {
            var cf = c.DefaultCellStyle.Font ?? font;
            foreach (DataGridViewRow r in g.Rows)
                foreach (var line in (r.Cells[c.Index].Value?.ToString() ?? "").Split('\n'))
                    if (c.Name != "hWhat" && c.Width < TextRenderer.MeasureText(line.Trim(), cf).Width) bad.Add($"{c.HeaderText} column {c.Width}px < '{line.Trim()}'");
        }
        return string.Join("; ", bad.Distinct());
    }
}
