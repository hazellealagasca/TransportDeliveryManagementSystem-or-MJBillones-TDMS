using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;
using MainFormT = Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.MainForm;

namespace TDMS.Verify;

/// <summary>Dec 6: truck remarks are not displayed anywhere (list column, search, details, form box) but stay stored; the app starts maximized.</summary>
public static partial class Checks
{
    private const string TnrText = "Reefer unit serviced Oct 2026";
    private const BindingFlags TnrAny = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private static IEnumerable<Control> TnrAll(Control root)
    {
        foreach (Control c in root.Controls) { yield return c; foreach (var d in TnrAll(c)) yield return d; }
    }

    [Check]
    public static string Trucks_NoRemarksColumn()
    {
        Fresh();
        int id = (int)Exec("INSERT INTO Trucks (PlateNumber, TruckType, CapacityCrates, Status, Remarks, CargoType) VALUES ('RMK-001', '4T', 280, 'Active', @r, 'Cold / Chilled')", ("@r", TnrText));
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            var problems = new List<string>();
            using var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ClientSize = new Size(1500, 900), Opacity = 0 };
            var view = new TruckManagementView { Dock = DockStyle.Fill };
            host.Controls.Add(view); host.Show(); Pump(1200);
            var grid = FieldOf<DataGridView>(view, "gridTrucks");
            if (grid == null) return "gridTrucks not found";
            if (grid!.Rows.Count == 0) problems.Add("the grid shows no trucks (sanity)");
            foreach (DataGridViewColumn col in grid.Columns)
                if (col.Visible && (col.HeaderText ?? "").Contains("Remark", StringComparison.OrdinalIgnoreCase)) problems.Add("visible column '" + col.HeaderText + "'");
            foreach (DataGridViewRow r in grid.Rows)
                foreach (DataGridViewCell c in r.Cells)
                    if (c.OwningColumn!.Visible && (c.FormattedValue?.ToString() ?? "").Contains("Reefer unit", StringComparison.OrdinalIgnoreCase)) problems.Add("a cell shows the remarks text");
            var search = FieldOf<TextBox>(view, "txtGridSearch");
            if (search != null)
            {
                search.Text = "Reefer unit"; Pump(700);
                if (grid.Rows.Count != 0) problems.Add("the list search still matches remarks");
                search.Text = "";
            }
            if (MJdatabase.GetTrucks().First(t => t.Id == id).Remarks != TnrText) problems.Add("stored remarks changed");
            host.Close();
            return string.Join(" | ", problems);
        });
    }

    [Check]
    public static string TruckForm_NoRemarksBox_SaveKeepsRemarks()
    {
        Fresh();
        int id = (int)Exec("INSERT INTO Trucks (PlateNumber, TruckType, CapacityCrates, Status, Remarks, CargoType) VALUES ('RMK-002', '4T', 280, 'Active', @r, 'Cold / Chilled')", ("@r", TnrText));
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var problems = new List<string>();
            using var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ClientSize = new Size(1500, 900), Opacity = 0 };
            var view = new TruckManagementView { Dock = DockStyle.Fill };
            host.Controls.Add(view); host.Show(); Pump(1200);
            var truck = MJdatabase.GetTrucks().First(t => t.Id == id);
            typeof(TruckManagementView).GetMethod("BindTruckToForm", TnrAny)!.Invoke(view, new object[] { truck });
            typeof(TruckManagementView).GetMethod("SetFormVisibility", TnrAny)!.Invoke(view, new object[] { true });
            Pump(800);
            foreach (var c in TnrAll(view))
            {
                if (!c.Visible) continue;
                if (c is TextBoxBase tb && (tb.Name.Contains("Remark", StringComparison.OrdinalIgnoreCase) || tb.Text.Contains("Reefer unit"))) problems.Add("visible remarks box " + tb.Name);
                if (c is Label l && l.Text.Contains("Remark", StringComparison.OrdinalIgnoreCase)) problems.Add("visible label '" + l.Text + "'");
            }
            var txt = FieldOf<TextBox>(view, "txtRemarks");
            if (txt != null && txt.Visible) problems.Add("txtRemarks is visible");
            typeof(TruckManagementView).GetMethod("BtnUpdate_Click", TnrAny)!.Invoke(view, new object?[] { null, EventArgs.Empty });
            Pump(500);
            if (MJdatabase.GetTrucks().First(t => t.Id == id).Remarks != TnrText) problems.Add("saving the truck changed its remarks");
            host.Close();
            return string.Join(" | ", problems);
        });
    }

    [Check]
    public static string MainForm_StartsMaximized()
    {
        FeDb();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var main = new MainFormT(SessionContext.ActiveUser!);
            try
            {
                // a remembered size/position must not win over the start-up maximize
                main.StartPosition = FormStartPosition.Manual; main.Bounds = new Rectangle(50, 50, 1100, 700);
                main.ShowInTaskbar = false; main.Opacity = 0; main.Show(); Pump(1200);
                if (main.WindowState != FormWindowState.Maximized) return "WindowState is " + main.WindowState;
                var wa = Screen.FromControl(main).WorkingArea;
                if (main.Width < wa.Width - 20 || main.Height < wa.Height - 20) return $"window {main.Size} does not fill the working area {wa.Size}";
                return "";
            }
            finally { try { main.Hide(); main.Dispose(); } catch { } }
        });
    }

    /// <summary>Dec 6: the printed collection receipt's summary box has no "Invoices paid" row.</summary>
    [Check]
    public static string ReceiptPrint_NoInvoicesPaidRow()
    {
        Fresh(); RunBackfill();
        var (soa, _) = SoaWithThreeInvoices();
        var rows = MJdatabase.SaveOneReceipt("0602", TargetFor(soa), "Check", "fgt547", "");
        string h = Html(PrintForms.CollectionReceipt(rows[0]));
        var bad = new List<string>();
        if (h.Contains("Invoices paid", StringComparison.OrdinalIgnoreCase)) bad.Add("still has 'Invoices paid'");
        if (!h.Contains("Amount received")) bad.Add("lost 'Amount received'");
        if (!h.Contains("Method / reference")) bad.Add("lost 'Method / reference'");
        return string.Join(" | ", bad);
    }
}

public static partial class Checks
{
    private static bool RmIsRed(Color c, bool dark) => dark ? (c.R >= 220 && c.G <= 170 && c.B <= 170 && c.R - c.G >= 70) : (c.R >= 180 && c.G <= 110 && c.B <= 110 && c.R - c.G >= 80);   // red-dominant (anti-aliased edges included)
    private static bool RmIsExact(Color c, bool dark) => dark ? (c.R >= 235 && c.G is >= 60 and <= 130 && c.B is >= 60 and <= 130) : (c.R >= 205 && c.G <= 45 && c.B <= 45);

    /// <summary>Dec 6: the "*" of a required-field label is bright red (light #E00000, dark #FF5A5A) and the rest of the label is not.</summary>
    [Check]
    public static string RequiredAsterisk_IsBrightRed()
    {
        FeDb();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var bad = new List<string>();
            var accent = ThemeManager.AccentColor; var side = ThemeManager.Sidebar; var mode = ThemeManager.Mode;
            try
            {
                foreach (bool dark in new[] { false, true })
                {
                    ThemeManager.Apply(dark ? ThemeMode.Dark : ThemeMode.Light, accent, side, persist: false, quiet: true);
                    var makers = new (string, Func<Control>)[]
                    {
                        ("service invoice", () => new BillingView()),
                        ("collection receipt", () => new CollectionView()),
                        ("dispatch order", () => new DispatchManagementView()),
                    };
                    foreach (var (name, make) in makers)
                    {
                        using var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ClientSize = new Size(1500, 900), Opacity = 0 };
                        var view = make(); view.Dock = DockStyle.Fill;
                        host.Controls.Add(view); host.Show(); Pump(1200);
                        RequiredMark.Hook(view); Pump(100);
                        var labels = TnrAll(view).OfType<Label>().Where(RequiredMark.IsMarker).ToList();
                        if (labels.Count == 0) { bad.Add($"{name}: no '*' labels found"); host.Close(); continue; }
                        foreach (var l in labels)
                        {
                            string tag = $"{(dark ? "dark" : "light")} {name} '{l.Text}'";
                            if (!RequiredMark.IsHooked(l)) { bad.Add(tag + ": not hooked"); continue; }
                            // paint a copy of the label on the view's own background (the real one may sit on a hidden page)
                            var back = l.BackColor.A == 255 ? l.BackColor : (l.Parent?.BackColor ?? Color.White);
                            if (back.A != 255) back = dark ? Color.FromArgb(30, 30, 35) : Color.White;
                            var copy = new Label { Text = l.Text, Font = l.Font, ForeColor = l.ForeColor, AutoSize = true, Padding = l.Padding, BackColor = back, UseMnemonic = l.UseMnemonic, Margin = Padding.Empty };
                            host.Controls.Add(copy); copy.Location = new Point(20, 20); copy.BringToFront();
                            RequiredMark.Hook(copy); Pump(60);
                            using var bmp = new Bitmap(Math.Max(1, copy.Width), Math.Max(1, copy.Height));
                            copy.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                            int exact = 0, redN = 0, redMin = int.MaxValue, redMax = -1, redInkLeft = 0, otherRed = 0;
                            var bg = bmp.GetPixel(0, 0);
                            for (int x = 0; x < bmp.Width; x++)
                                for (int y = 0; y < bmp.Height; y++)
                                {
                                    var px = bmp.GetPixel(x, y);
                                    if (RmIsExact(px, dark)) exact++;
                                    if (RmIsRed(px, dark)) { redN++; redMin = Math.Min(redMin, x); redMax = Math.Max(redMax, x); }
                                }
                            for (int x = 0; x < bmp.Width && redN > 0; x++)
                                for (int y = 0; y < bmp.Height; y++)
                                {
                                    var px = bmp.GetPixel(x, y);
                                    if (x < redMin - 1 && Math.Abs(px.R - bg.R) + Math.Abs(px.G - bg.G) + Math.Abs(px.B - bg.B) > 120) { redInkLeft++; if (RmIsRed(px, dark)) otherRed++; }
                                }
                            if (Environment.GetEnvironmentVariable("TDMS_RM_DUMP") == "1") bmp.Save("C:/TDMS/Verify/_tmp_sub20/rm_" + (dark ? "d" : "l") + "_" + name.Replace(" ", "") + "_" + labels.IndexOf(l) + ".png");
                            if (redN < 3) bad.Add(tag + $": no bright red pixels ({redN})");
                            else if (exact == 0) bad.Add(tag + ": no pixel of the exact bright red");
                            else if (redMax - redMin > Math.Max(14, copy.Font.Height)) bad.Add(tag + ": red covers more than the asterisk (x " + redMin + ".." + redMax + " of " + bmp.Width + ", n=" + redN + ", fore " + copy.ForeColor + ")");
                            else if (redInkLeft < 3) bad.Add(tag + ": the label text before the asterisk is missing");
                            else if (otherRed > 0) bad.Add(tag + ": the main text is red");
                            host.Controls.Remove(copy); copy.Dispose();
                        }
                        host.Close();
                    }
                }
            }
            finally { ThemeManager.Apply(mode, accent, side, persist: false, quiet: true); }
            return string.Join(" | ", bad.Take(8));
        });
    }
}

public static partial class Checks
{
    /// <summary>Dec 6: on a client's page, the Stores card has no header "Customize table" / "+ Add store" buttons; the entry row keeps its own "+ Add store".</summary>
    [Check]
    public static string ClientStores_HeaderButtonsHidden_InlineAddStays()
    {
        Fresh();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var bad = new List<string>();
            using var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ClientSize = new Size(1500, 900), Opacity = 0 };
            var view = new ClientManagementView { Dock = DockStyle.Fill };
            host.Controls.Add(view); host.Show(); Pump(1200);
            var vt = typeof(ClientManagementView);
            var addHeader = (Button?)vt.GetField("btnAddBranch", TnrAny)?.GetValue(view);
            var custom = (Button?)vt.GetField("btnCustomizeTable", TnrAny)?.GetValue(view);
            if (addHeader == null || custom == null) return "header buttons not found";
            if (addHeader.Visible) bad.Add("header '+ Add store' is visible");
            if (custom.Visible) bad.Add("header 'Customize table' is visible");
            // the Features switch must not bring the Customize button back
            Pump(300);
            if (custom.Visible) bad.Add("'Customize table' came back");
            var all = TnrAll(view).OfType<Button>().ToList();
            var inline = all.Where(b => b != addHeader && b.Text.Contains("Add store")).ToList();
            if (inline.Count == 0) bad.Add("the entry row's '+ Add store' button is gone");
            else if (inline.Any(b => !b.Enabled)) bad.Add("the entry row's '+ Add store' is disabled");
            host.Close();
            return string.Join(" | ", bad);
        });
    }
}
