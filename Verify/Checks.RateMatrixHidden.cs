using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;
using MainFormT = Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.MainForm;

namespace TDMS.Verify;

/// <summary>Dec 4: the Rate Matrix is hidden everywhere (always off, whatever the saved setting says). Saved rates and the code stay.</summary>
public static partial class Checks
{
    private const BindingFlags RmAny = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static IEnumerable<Control> RmAll(Control root) { foreach (Control c in root.Controls) { yield return c; foreach (var d in RmAll(c)) yield return d; } }
    private static IEnumerable<string> RmVisibleRateText(Control root) =>
        RmAll(root).Where(c => c.Visible && (c.Text ?? "").Replace("&", "").Contains("Rate Matrix", StringComparison.OrdinalIgnoreCase)).Select(c => c.GetType().Name + " '" + c.Text + "'");

    private static void RmDb() { if (FromCopy() == null) Fresh(); else { MJdatabase.InitializeDatabase(); MJdatabase.RunOneTimeMigrations(); } }

    [Check]
    public static string RateMatrixHidden_FeatureAlwaysOff()
    {
        RmDb();
        string old = MJdatabase.GetSystemSetting(Features.RateMatrix, "");
        try
        {
            MJdatabase.SetSystemSetting(Features.RateMatrix, "True", "test");
            Features.Reload();
            if (Features.On(Features.RateMatrix)) return "the Rate Matrix is on although the setting says True";
            MJdatabase.SetSystemSetting(Features.RateMatrix, "False", "test");
            Features.Reload();
            if (Features.On(Features.RateMatrix)) return "the Rate Matrix is on";
            return "";
        }
        finally { MJdatabase.SetSystemSetting(Features.RateMatrix, old, "test restored"); Features.Reload(); }
    }

    [Check]
    public static string RateMatrixHidden_NoTabNoNav() => RunOnSta(() =>
    {
        RmDb(); SignInAsAdmin();
        using var boxes = new BoxCloser(GetCurrentThreadId());
        var bad = new List<string>();
        var hub = new MasterDataHubView();
        var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ClientSize = new Size(1400, 800) };
        hub.Dock = DockStyle.Fill; host.Controls.Add(hub); host.Show(); Pump(600);
        var tabs = (Dictionary<string, Button>)typeof(MasterDataHubView).GetField("tabButtons", RmAny)!.GetValue(hub)!;
        if (tabs.ContainsKey("Rates")) bad.Add("the Master Data hub has a Rates tab");
        bad.AddRange(RmVisibleRateText(hub).Select(t => "hub: " + t));
        hub.SelectTab("Rates"); Pump(300);
        if (!Equals(hub.CurrentTabKey, "Clients")) bad.Add("SelectTab(\"Rates\") landed on " + hub.CurrentTabKey);
        host.Close();

        var main = FeOpenMain();
        try
        {
            foreach (var f in typeof(MainFormT).GetFields(RmAny).Where(f => typeof(Button).IsAssignableFrom(f.FieldType)))
                if (f.Name.Contains("RateMatrix", StringComparison.OrdinalIgnoreCase)) bad.Add("MainForm still has " + f.Name);
            foreach (var field in new[] { "btnNavOperations", "btnNavResources", "btnNavFinance", "btnNavMasterData" })
            {
                var fly = FeShowFlyout(main, field);
                foreach (var b in FeItems(fly)) if (b.Text.Contains("Rate Matrix", StringComparison.OrdinalIgnoreCase)) bad.Add($"{field} flyout lists '{b.Text}'");
                FeRaise((Button)typeof(MainFormT).GetField(field, RmAny)!.GetValue(main)!, "OnMouseLeave"); Pump(450);
            }
            main.NavigateToMasterData("Rates"); Pump(1200);
            var mdv = RmAll(main).OfType<MasterDataHubView>().FirstOrDefault();
            if (mdv == null) bad.Add("NavigateToMasterData did not open Master Data");
            else if (!Equals(mdv.CurrentTabKey, "Clients")) bad.Add("NavigateToMasterData(\"Rates\") landed on " + mdv.CurrentTabKey);
        }
        finally { main.Close(); main.Dispose(); }
        return string.Join("; ", bad);
    });

    [Check]
    public static string RateMatrixHidden_NotInSearchOrSettings() => RunOnSta(() =>
    {
        RmDb(); SignInAsAdmin();
        using var boxes = new BoxCloser(GetCurrentThreadId());
        var bad = new List<string>();
        var hits = SearchIndex.Find(SearchIndex.Build(), "rate");
        if (hits.Any(h => h.Title.Contains("Rate Matrix", StringComparison.OrdinalIgnoreCase))) bad.Add("global search offers the Rate Matrix page");
        var fv = new FeaturesSettingsView();
        var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ClientSize = new Size(1200, 900) };
        fv.Dock = DockStyle.Fill; host.Controls.Add(fv); host.Show(); Pump(500);
        bad.AddRange(RmAll(fv).Where(c => (c.Text ?? "").Contains("Rate Matrix", StringComparison.OrdinalIgnoreCase)).Select(c => "Features & Pop-ups: " + c.GetType().Name + " '" + c.Text + "'"));
        host.Close();
        return string.Join("; ", bad);
    });

    [Check]
    public static string RateMatrixHidden_NoVisibleText() => RunOnSta(() =>
    {
        RmDb(); SignInAsAdmin();
        using var boxes = new BoxCloser(GetCurrentThreadId());
        var bad = new List<string>();
        Form Show(Control v, int w = 1400, int h = 900)
        {
            var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ClientSize = new Size(w, h) };
            v.Dock = DockStyle.Fill; host.Controls.Add(v); host.Show(); Pump(700); return host;
        }
        var main = FeOpenMain();
        try
        {
            bad.AddRange(RmVisibleRateText(main).Select(t => "MainForm: " + t));
            main.NavigateToMasterData("Clients"); Pump(1000);
            bad.AddRange(RmVisibleRateText(main).Select(t => "MainForm (Master Data): " + t));
        }
        finally { main.Close(); main.Dispose(); }
        var hub = new MasterDataHubView(); var h1 = Show(hub);
        bad.AddRange(RmVisibleRateText(hub).Select(t => "Master Data: " + t)); h1.Close();
        var bill = new BillingView(); var h2 = Show(bill);
        bad.AddRange(RmVisibleRateText(bill).Select(t => "Billing: " + t)); h2.Close();
        foreach (var tab in new[] { "Features", "Categories", "Users", "Reports" })
        {
            var sv = new SettingsView(SessionContext.ActiveUser, "Features"); var h3 = Show(sv);
            sv.SelectTab(tab); Pump(500);
            bad.AddRange(RmVisibleRateText(sv).Select(t => $"Settings ({tab}): " + t)); h3.Close();
        }
        return string.Join("; ", bad.Distinct());
    });
}
