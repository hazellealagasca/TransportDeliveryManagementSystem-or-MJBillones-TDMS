using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 3: the Secondary button style (Back and Utility) and the statement row buttons that are never shown.
/// Back: fill #EFECEB, Utility: fill #FFFFFF; both a 2 px #1A1A1A border, #1A1A1A bold text, solid ink with white text on hover / keyboard focus, #000000 when pressed.
/// </summary>
public static partial class Checks
{
    private static readonly Color SbInk = Color.FromArgb(0x1A, 0x1A, 0x1A);
    private static Control SbGet(StatementOfAccountView v, string field) => (Control)typeof(StatementOfAccountView).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(v)!;
    private static FormWizard SbWizard(StatementOfAccountView v) => (FormWizard)typeof(StatementOfAccountView).GetField("wizard", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(v)!;
    private static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    /// <summary>Checks one secondary button against the light-mode spec; fills in the problems.</summary>
    private static void SbCheckLight(Button b, string tag, Color fill, List<string> bad)
    {
        if (b.BackColor.ToArgb() != fill.ToArgb()) bad.Add($"{tag}: fill {Hex(b.BackColor)}, want {Hex(fill)}");
        if (b.FlatAppearance.BorderSize != 2) bad.Add($"{tag}: border size {b.FlatAppearance.BorderSize}, want 2");
        if (b.FlatAppearance.BorderColor.ToArgb() != SbInk.ToArgb()) bad.Add($"{tag}: border {Hex(b.FlatAppearance.BorderColor)}, want #1A1A1A");
        if (b.ForeColor.ToArgb() != SbInk.ToArgb()) bad.Add($"{tag}: text {Hex(b.ForeColor)}, want #1A1A1A");
        if (b.FlatAppearance.MouseOverBackColor.ToArgb() != SbInk.ToArgb()) bad.Add($"{tag}: hover fill {Hex(b.FlatAppearance.MouseOverBackColor)}, want #1A1A1A");
        if (b.FlatAppearance.MouseDownBackColor.ToArgb() != Color.Black.ToArgb()) bad.Add($"{tag}: pressed fill {Hex(b.FlatAppearance.MouseDownBackColor)}, want #000000");
        if (Math.Abs(b.Font.SizeInPoints - UITheme.ButtonFontSize * UiZoom.Factor) > 0.1f) bad.Add($"{tag}: font {b.Font.SizeInPoints:0.##} pt");
        var onEnter = typeof(Control).GetMethod("OnEnter", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var onLeave = typeof(Control).GetMethod("OnLeave", BindingFlags.NonPublic | BindingFlags.Instance)!;
        onEnter.Invoke(b, new object[] { EventArgs.Empty });
        if (b.ForeColor.ToArgb() != Color.White.ToArgb()) bad.Add($"{tag}: text on focus {Hex(b.ForeColor)}, want #FFFFFF");
        onLeave.Invoke(b, new object[] { EventArgs.Empty });
        if (b.ForeColor.ToArgb() != SbInk.ToArgb()) bad.Add($"{tag}: text after focus left {Hex(b.ForeColor)}, want #1A1A1A");
    }

    private static string SbOnStatement(Func<StatementOfAccountView, Form, List<string>> body, bool dark = false)
    {
        Fresh(); RunBackfill(); LockClient();
        int d = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            var accent0 = ThemeManager.AccentColor; var side0 = ThemeManager.Sidebar; var mode0 = ThemeManager.Mode;
            try {
            if (dark) { ThemeManager.Apply(ThemeMode.Dark, accent0, side0, persist: false); if (!ThemeManager.IsDark) return "could not switch to dark"; }
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var T = typeof(StatementOfAccountView);
            T.GetMethod("OpenNewStatement", SwF)!.Invoke(view, null); Pump(500);
            T.GetMethod("SetClientQuietly", SwF)!.Invoke(view, new object[] { "CLIENT A" }); Pump(400);
            T.GetMethod("AutoFillClientTrips", SwF)!.Invoke(view, null); Pump(400);
            view.TryNextStep(); Pump(500);
            return string.Join("; ", body(view, host));
            } finally { if (dark) { ThemeManager.Apply(mode0, accent0, side0, persist: false); Pump(200); } }
        });
    }

    [Check]
    public static string SoaRowButtons_HiddenOnNewEditAndViewOnly()
    {
        Fresh(); RunBackfill(); LockClient();
        int d = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d);
        int paidSoa = SoaWithInvoice(d, "SI-9801", 1000m, out int invId);
        Exec("UPDATE StatementsOfAccount SET Status='Paid' WHERE Id=@i", ("@i", paidSoa));
        Exec("UPDATE Invoices SET Status='Paid' WHERE Id=@i", ("@i", invId));
        Seed.Receipt(invId, 1000m, "7801", paidSoa);
        int d2 = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d2);
        int openSoa = SoaWithInvoice(d2, "SI-9802", 500m, out _);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var T = typeof(StatementOfAccountView);
            var btns = (Button[])T.GetField("soaBarButtons", SwF)!.GetValue(view)!;
            var bad = new List<string>();
            if (btns.Length != 6) return "expected 6 row buttons, found " + btns.Length;
            string[] want = { "Add row", "Edit selected rows", "Remove selected", "Edit table", "Open dispatch", "Recalculate" };
            foreach (var w in want) if (!btns.Any(b => b.Text.Contains(w))) bad.Add($"'{w}' button not found");
            void Probe(string mode) { foreach (var b in btns) if (b.Visible) bad.Add($"{mode}: '{b.Text}' is shown"); }
            T.GetMethod("OpenNewStatement", SwF)!.Invoke(view, null); Pump(500);
            T.GetMethod("SetClientQuietly", SwF)!.Invoke(view, new object[] { "CLIENT A" }); Pump(300);
            view.TryNextStep(); Pump(400); Probe("new");
            T.GetMethod("SetFormVisibility", SwF)!.Invoke(view, new object[] { false });
            T.GetMethod("OpenEditStatement", SwF)!.Invoke(view, new object[] { MJdatabase.GetStatementOfAccountById(openSoa)! }); Pump(900);
            view.GoToStep(2); Pump(300); Probe("edit");
            T.GetMethod("SetFormVisibility", SwF)!.Invoke(view, new object[] { false });
            T.GetMethod("OpenEditStatement", SwF)!.Invoke(view, new object[] { MJdatabase.GetStatementOfAccountById(paidSoa)! }); Pump(900);
            view.GoToStep(2); Pump(300); Probe("view-only");
            T.GetMethod("SetFormVisibility", SwF)!.Invoke(view, new object[] { false });
            T.GetMethod("OpenEditStatement", SwF)!.Invoke(view, new object[] { MJdatabase.GetStatementOfAccountById(openSoa)! }); Pump(900);
            view.GoToStep(2); Pump(300); Probe("edit after view-only");
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string SecondaryButtons_BackStyle_Light() => SbOnStatement((view, host) =>
    {
        var bad = new List<string>();
        if (ThemeManager.IsDark) return new List<string> { "theme is dark" };
        SbCheckLight((Button)SbGet(view, "btnCloseForm"), "Back to statements", Color.FromArgb(0xEF, 0xEC, 0xEB), bad);
        view.GoToStep(2); Pump(300);
        SbCheckLight(SbWizard(view).BackButton, "wizard Back", Color.FromArgb(0xEF, 0xEC, 0xEB), bad);
        return bad;
    });

    [Check]
    public static string SecondaryButtons_UtilityStyle_Light() => SbOnStatement((view, host) =>
    {
        var bad = new List<string>();
        if (ThemeManager.IsDark) return new List<string> { "theme is dark" };
        SbCheckLight((Button)SbGet(view, "btnPrintDrawer"), "Print SOA", Color.White, bad);
        return bad;
    });

    [Check]
    public static string SecondaryButtons_DarkMode_Visible() => SbOnStatement((view, host) =>
    {
        var bad = new List<string>();
        if (!ThemeManager.IsDark) return new List<string> { "theme is not dark" };
        foreach (var (b, tag) in new[] { ((Button)SbGet(view, "btnCloseForm"), "Back"), ((Button)SbGet(view, "btnPrintDrawer"), "Print SOA") })
        {
            Color bg = UIThemeHelper.EffectiveBack(b.Parent);
            double cb = Oklch.Contrast(b.FlatAppearance.BorderColor, bg), ct = Oklch.Contrast(b.ForeColor, b.BackColor);
            if (b.FlatAppearance.BorderSize != 2) bad.Add($"{tag}: border size {b.FlatAppearance.BorderSize}");
            if (cb < 4.5) bad.Add($"{tag}: border {Hex(b.FlatAppearance.BorderColor)} on {Hex(bg)} has contrast {cb:0.0}, want 4.5+");
            if (ct < 4.5) bad.Add($"{tag}: text {Hex(b.ForeColor)} on {Hex(b.BackColor)} has contrast {ct:0.0}");
            if (b.FlatAppearance.MouseOverBackColor.ToArgb() != Color.FromArgb(0xF5, 0xF5, 0xF4).ToArgb()) bad.Add($"{tag}: hover fill {Hex(b.FlatAppearance.MouseOverBackColor)}, want #F5F5F4");
        }
        return bad;
    }, dark: true);

    [Check]
    public static string SecondaryButtons_PrimaryUnchanged() => SbOnStatement((view, host) =>
    {
        var bad = new List<string>();
        var next = SbWizard(view).NextButton;
        if (next.BackColor.ToArgb() != AppTheme.Accent.ToArgb()) bad.Add($"Next: fill {Hex(next.BackColor)}, want the accent {Hex(AppTheme.Accent)}");
        if (next.FlatAppearance.BorderSize == 2 && next.FlatAppearance.BorderColor.ToArgb() == SbInk.ToArgb()) bad.Add("Next got the secondary border");
        view.GoToStep(3); Pump(400);
        var save = (Button)SbGet(view, "btnSaveSoa");
        if (save.BackColor.ToArgb() != AppTheme.Accent.ToArgb()) bad.Add($"Sign-off & save: fill {Hex(save.BackColor)}, want the accent {Hex(AppTheme.Accent)}");
        return bad;
    });
}
