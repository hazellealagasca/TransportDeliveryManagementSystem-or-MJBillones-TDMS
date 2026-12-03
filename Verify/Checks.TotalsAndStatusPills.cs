using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 4: (1) the Statement of Account totals table always shows every amount in full (TOTAL AMOUNT DUE was cut with "..."), at 100 % and 150 %;
/// (2) every status pill is 9.25 pt bold with a 1.75 px near-black border (#1A1A1A; near-white #F5F5F4 in dark mode).
/// </summary>
public static partial class Checks
{
    private static List<string> TpTotalsProbe(StatementOfAccountView view, float zoom, decimal due, string tag)
    {
        var bad = new List<string>();
        var panel = (SoaSheetTotalsPanel)typeof(StatementOfAccountView).GetField("sheetTotals", SwF)!.GetValue(view)!;
        UiZoom.Set(zoom); UiZoom.Apply(view); Pump(500);
        void Num(string n, decimal v) { var nud = FieldOf<NumericUpDown>(view, n)!; nud.Value = Math.Min(nud.Maximum, v); }
        Num("numTotalSales", due); Num("numVat", due); Num("numNetOfVat", due); Num("numFuelSurchargeTotal", 0m); Num("numWithholdingTax", due); Num("numTotalAmountDue", due);
        panel.Relayout(); Pump(300);
        var L = panel.BuildLayout();
        decimal shown = FieldOf<NumericUpDown>(view, "numTotalAmountDue")!.Value;
        if (shown != due) bad.Add($"{tag}: could only set the total to {shown:N2}, wanted {due:N2}");
        string text = SoaSheetTotalsPanel.AmountText(shown);
        if (text.Contains('…') || text.Contains("...")) bad.Add($"{tag}: the amount text itself holds an ellipsis ('{text}')");
        TextFormatFlags drawn = SoaSheetTotalsPanel.AmountFlags;
        if (drawn.HasFlag(TextFormatFlags.EndEllipsis)) bad.Add(tag + ": amounts are still drawn with EndEllipsis");
        using var f = SoaSheetTotalsPanel.AmountFont();
        if (!f.Bold || Math.Abs(f.SizeInPoints - 12F * zoom) > 0.1f) bad.Add($"{tag}: amount font is {f.SizeInPoints:0.##} pt bold={f.Bold}, want {12F * zoom:0.##} pt bold");
        int w = TextRenderer.MeasureText(text, f, Size.Empty, SoaSheetTotalsPanel.AmountFlags).Width;
        int room = L.ValueColumn.Width - 2 * panel.AmountInset();
        if (w > room) bad.Add($"{tag}: the amount '{text}' needs {w}px but the column gives {room}px (column {L.ValueColumn.Width})");
        if (L.ValueColumn.Width < w) bad.Add($"{tag}: the amount column ({L.ValueColumn.Width}) is narrower than the text ({w})");
        if (L.Table.Right > panel.Width || L.Table.Left < 0) bad.Add($"{tag}: the table spills outside the panel");
        return bad;
    }

    private static string TpTotals(decimal due)
    {
        var bad = new List<string>();
        foreach (float z in new[] { 1f, 1.5f })
        {
            UiZoom.PersistToDisk = false;
            try
            {
                string r = SbOnStatement((view, host) => TpTotalsProbe(view, z, due, $"{due:N2} @ {z * 100:0}%"));
                if (r.Length > 0) bad.Add(r);
            }
            finally { UiZoom.Set(1f); UiZoom.PersistToDisk = true; }
        }
        return string.Join("; ", bad);
    }

    [Check] public static string SoaTotals_TotalAmountDue_NotTruncated() { string a = TpTotals(46697.95m), b = TpTotals(9999999.99m); return string.Join("; ", new[] { a, b }.Where(s => s.Length > 0)); }
    [Check] public static string SoaTotals_AmountFont_Is12PtBold_AndColumnFitsTheWidest() => TpTotals(100000000m - 0.01m);

    /// <summary>Paints one status word in a themed grid onto a bitmap and returns it with the cell rectangle.</summary>
    private static string TpPaintPill(bool dark, string word, Func<Bitmap, Rectangle, string> inspect)
    {
        Fresh();
        return RunOnSta(() =>
        {
            var accent0 = ThemeManager.AccentColor; var side0 = ThemeManager.Sidebar; var mode0 = ThemeManager.Mode;
            try
            {
                ThemeManager.Apply(dark ? ThemeMode.Dark : ThemeMode.Light, accent0, side0, persist: false); Pump(200);
                if (ThemeManager.IsDark != dark) return "could not switch the theme";
                using var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), Size = new Size(500, 300), Opacity = 0 };
                using var grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, ReadOnly = true, RowHeadersVisible = false };
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colStatus", HeaderText = "Status", DataPropertyName = "Status", Width = 240 });
                UIThemeHelper.ApplyGridTheme(grid);
                grid.Rows.Add(word);
                host.Controls.Add(grid); host.Show(); Pump(500);
                grid.ClearSelection(); Pump(100);
                var cell = grid.GetCellDisplayRectangle(0, 0, false);
                using var bmp = new Bitmap(grid.Width, grid.Height);
                grid.DrawToBitmap(bmp, new Rectangle(0, 0, grid.Width, grid.Height));
                return inspect(bmp, cell);
            }
            finally { ThemeManager.Apply(mode0, accent0, side0, persist: false); Pump(200); }
        });
    }

    private static bool TpNear(Color c, Color want, int tol) => Math.Abs(c.R - want.R) <= tol && Math.Abs(c.G - want.G) <= tol && Math.Abs(c.B - want.B) <= tol;

    private static string TpInspectBorder(Bitmap bmp, Rectangle cell, Color want)
    {
        var bad = new List<string>();
        int midY = cell.Top + cell.Height / 2;
        // left edge: scan across the first 24 px of the cell on the middle line
        int leftHit = -1;
        for (int x = cell.Left + 2; x < cell.Left + 24 && x < bmp.Width; x++) if (TpNear(bmp.GetPixel(x, midY), want, 40)) { leftHit = x; break; }
        if (leftHit < 0) bad.Add($"no {Hex(want)} border pixel at the pill's left edge");
        // top and bottom edges at a column inside the pill (to the right of the dot, left of the text end)
        int px = cell.Left + 40;
        int top = -1, bottom = -1;
        for (int y = cell.Top; y < cell.Bottom && y < bmp.Height; y++)
            if (TpNear(bmp.GetPixel(px, y), want, 40)) { if (top < 0) top = y; bottom = y; }
        if (top < 0) bad.Add($"no {Hex(want)} border pixel at the pill's top/bottom edge");
        else if (bottom - top + 1 < 26) bad.Add($"the pill is only {bottom - top + 1} px tall (want 26 or more with its border)");
        else if (bottom - top + 1 > cell.Height) bad.Add($"the pill ({bottom - top + 1} px) is taller than its row ({cell.Height} px)");
        var f = UIThemeHelper.PillFont;
        if (!f.Bold || Math.Abs(f.SizeInPoints - 9.25f) > 0.01f || f.FontFamily.Name != "Segoe UI") bad.Add($"the pill font is {f.FontFamily.Name} {f.SizeInPoints:0.##} pt bold={f.Bold}, want Segoe UI 9.25 pt bold");
        if (Math.Abs(UIThemeHelper.PillBorderWidth - 1.75f) > 0.01f) bad.Add("the border width is not 1.75 px");
        return string.Join("; ", bad);
    }

    [Check]
    public static string StatusPill_BlackBorder_BoldBigger() =>
        TpPaintPill(false, "Completed", (bmp, cell) =>
        {
            string r = TpInspectBorder(bmp, cell, Color.FromArgb(0x1A, 0x1A, 0x1A));
            if (UIThemeHelper.PillBorderColor.ToArgb() != Color.FromArgb(0x1A, 0x1A, 0x1A).ToArgb()) r += "; light-mode border colour is " + Hex(UIThemeHelper.PillBorderColor);
            return r;
        });

    [Check]
    public static string StatusPill_DarkMode_BorderVisible() =>
        TpPaintPill(true, "Completed", (bmp, cell) =>
        {
            string r = TpInspectBorder(bmp, cell, Color.FromArgb(0xF5, 0xF5, 0xF4));
            if (UIThemeHelper.PillBorderColor.ToArgb() != Color.FromArgb(0xF5, 0xF5, 0xF4).ToArgb()) r += "; dark-mode border colour is " + Hex(UIThemeHelper.PillBorderColor);
            return r;
        });

    [Check]
    public static string StatusPill_EveryStatusWord_FitsItsRow()
    {
        var bad = new List<string>();
        var f = UIThemeHelper.PillFont;
        int rowH = (int)Math.Round(UITheme.CompactRowHeight * 1f);
        foreach (var w in new[] { "Completed", "For Statement of Account", "For trip report", "Cancelled", "On Trip", "Maintenance", "Unavailable", "✔ Mark" })
        {
            int h = TextRenderer.MeasureText(w, f, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height + 10;
            if (h + 4 > Math.Max(rowH, f.Height + 20)) bad.Add($"'{w}' pill ({h}px) does not fit a {rowH}px row");
        }
        return string.Join("; ", bad);
    }
}
