using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 4: the Statement of Account LIST page. "＋ Create Statement of Account" is the first button of the action row (maroon, 12 pt, same height as the others),
/// the number of completed trip reports waiting for a statement is a pill drawn on its right (not part of Button.Text), and a click goes straight
/// to the New Statement of Account form (step 1). Export / Edit / Print are the white secondary Utility style, Cancel is danger and last in the row.
/// </summary>
public static partial class Checks
{
    private static bool SlInTree(Control root, Control c) { for (Control? p = c; p != null; p = p.Parent) if (p == root) return true; return false; }
    private static Point SlPos(Control view, Control c) => view.PointToClient(c.PointToScreen(Point.Empty));
    private static Button SlFind(Control flow, string text) => Descend(flow).OfType<Button>().First(b => b.Text.Contains(text));

    /// <summary>Paints the pill alone on an accent-coloured bitmap and counts the white-ish pixels inside the pill rectangle (whole button when there is no pill).</summary>
    private static (int white, int total, Rectangle rect) SlBadgePixels(StatementOfAccountView view, Button btn)
    {
        var T = typeof(StatementOfAccountView);
        var rect = (Rectangle)T.GetMethod("SoaBadgeRect", SwF)!.Invoke(view, null)!;
        using var bmp = new Bitmap(Math.Max(1, btn.Width), Math.Max(1, btn.Height));
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(AppTheme.Accent);
            T.GetMethod("PaintSoaCreateBadge", SwF)!.Invoke(view, new object[] { g });
        }
        var area = rect.IsEmpty ? new Rectangle(0, 0, bmp.Width, bmp.Height) : rect;
        int white = 0;
        for (int y = area.Top; y < area.Bottom && y < bmp.Height; y++)
            for (int x = area.Left; x < area.Right && x < bmp.Width; x++)
            {
                var c = bmp.GetPixel(x, y);
                if (c.R > 235 && c.G > 235 && c.B > 235) white++;
            }
        return (white, rect.IsEmpty ? 0 : rect.Width * rect.Height, rect);
    }

    [Check]
    public static string SoaList_CreateButton_FirstInRow_Text()
    {
        Fresh(); RunBackfill(); LockClient();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int b2 = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(b2);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            var create = P5Get<Button>(view, "btnToggleForm"); var export = P5Get<Button>(view, "btnExportCsv");
            var flow = P5Get<Control>(view, "pnlGridActionsFlow"); var top = P5Get<Control>(view, "pnlTopBar");
            var chip = P5Get<Control>(view, "cancelledChip"); var search = P5Get<Control>(view, "txtGridSearch");
            if (!create.Visible) bad.Add("the create button is not visible");
            // the badge is drawn, it is NOT part of the text
            if (create.Text != "＋ Create Statement of Account") bad.Add("button text is '" + create.Text + "' (the count pill is drawn, not in Text)");
            if (!SlInTree(top, create)) bad.Add("the create button is not in the list toolbar");
            if (flow.Controls.GetChildIndex(create) != 0) bad.Add("the create button is not the first control of the row (index " + flow.Controls.GetChildIndex(create) + ")");
            var pc = SlPos(view, create); var pe = SlPos(view, export);
            if (pc.X >= pe.X) bad.Add($"the create button (x {pc.X}) is not left of Export to CSV (x {pe.X})");
            if (Math.Abs(pc.Y - pe.Y) > 3) bad.Add($"the create button is not in the same row as Export to CSV (y {pc.Y} vs {pe.Y})");
            if (create.Height != export.Height) bad.Add($"height {create.Height} differs from the other row buttons ({export.Height})");
            // primary maroon, normal 12 pt button font
            if (create.BackColor.ToArgb() != AppTheme.Accent.ToArgb()) bad.Add($"fill {Hex(create.BackColor)}, want the accent {Hex(AppTheme.Accent)}");
            if (create.FlatAppearance.BorderSize != 0) bad.Add("the primary button has a border");
            if (Math.Abs(create.Font.SizeInPoints - UITheme.ButtonFontSize * UiZoom.Factor) > 0.1f) bad.Add($"font {create.Font.SizeInPoints:0.##} pt, want {UITheme.ButtonFontSize * UiZoom.Factor:0.##} pt");
            // nothing is left under the filters: the chip is the last thing of the row, and no button follows it
            int last = flow.Controls.Count - 1;
            if (flow.Controls[last] != chip) bad.Add("something follows the filters: " + flow.Controls[last].GetType().Name + " '" + flow.Controls[last].Text + "'");
            var ps = SlPos(view, search); var pch = SlPos(view, chip);
            if (pch.Y > ps.Y + 8) bad.Add($"the filters wrapped onto a second line (search y {ps.Y}, chip y {pch.Y})");
            // nothing clips: the text and the pill fit inside the button
            var T = typeof(StatementOfAccountView);
            int tw = TextRenderer.MeasureText(create.Text, create.Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
            var br = (Rectangle)T.GetMethod("SoaBadgeRect", SwF)!.Invoke(view, null)!;
            if (create.Padding.Left + tw > create.Width) bad.Add($"the text is cut off ({create.Padding.Left}+{tw} > {create.Width})");
            if (!br.IsEmpty && br.Left < create.Padding.Left + tw) bad.Add($"the pill overlaps the text (pill from {br.Left}, text to {create.Padding.Left + tw})");
            if (!br.IsEmpty && br.Right > create.Width) bad.Add("the pill is cut off at the right");
            lock (boxes.Boxes) if (boxes.Boxes.Count > 0) bad.Add("a message box appeared: " + string.Join(" / ", boxes.Boxes));
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string SoaList_CreateButton_OpensCreationPage_ThenStatementOpensForm()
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
            var create = P5Get<Button>(view, "btnToggleForm"); var form = P5Get<Control>(view, "pnlForm");
            var ready = P5Get<Control>(view, "soaReadyBanner"); var grid = P5Get<Control>(view, "gridSoa");
            if (form.Visible) bad.Add("the form is open before the click");
            create.PerformClick(); Pump(600);
            // Dec 4: Create opens the separate creation page first; "Statement ▸" there opens the form
            if (form.Visible) bad.Add("the click opened the form instead of the creation page");
            if (!ready.Visible) bad.Add("the click did not open the creation page");
            if (grid.Visible) bad.Add("the list is still shown on the creation page");
            var go = Descend(ready).OfType<Button>().First(x => x.Text.StartsWith("Statement"));
            if (go.Enabled) bad.Add("Statement ▸ is enabled with nothing ticked");
            var pg = Descend(ready).OfType<DataGridView>().First(); pg.Rows[0].Cells[0].Value = true; Pump(400);
            if (!go.Enabled) bad.Add("Statement ▸ is still disabled with a trip report ticked");
            go.PerformClick(); Pump(900);
            if (!form.Visible) bad.Add("Statement ▸ did not open the statement form");
            if (ready.Visible) bad.Add("the creation page is still shown behind the form");
            if (grid.Visible) bad.Add("the list is still shown behind the form");
            if (view.CurrentWizardStep != 1) bad.Add("the form is on step " + view.CurrentWizardStep + ", not step 1");
            var header = P5Get<Label>(view, "lblFormHeader");
            if (!header.Text.StartsWith("New Statement of Account")) bad.Add("the form header reads '" + header.Text + "'");
            if (!FieldOf<ComboBox>(view, "cbClient")!.Text.Trim().Equals("CLIENT A", StringComparison.OrdinalIgnoreCase)) bad.Add("the client is not filled in");
            if (FieldOf<DataGridView>(view, "gridItems")!.Rows.Cast<DataGridViewRow>().Count(r => !r.IsNewRow) != 1) bad.Add("the ticked trip is not on the new statement");
            lock (boxes.Boxes) if (boxes.Boxes.Count > 0) bad.Add("a message box appeared: " + string.Join(" / ", boxes.Boxes));
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string SoaList_Buttons_Styles()
    {
        Fresh(); RunBackfill(); LockClient();
        int d = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d);
        SoaWithInvoice(d, "SI-9951", 750m, out _);   // one statement in the list, so Export to CSV is enabled
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            if (ThemeManager.IsDark) return "theme is dark";
            var flow = P5Get<Control>(view, "pnlGridActionsFlow"); var bottom = P5Get<Control>(view, "pnlListActionsBar");
            var export = P5Get<Button>(view, "btnExportCsv"); var print = P5Get<Button>(view, "btnPrintOfficial");
            var edit = SlFind(flow, "Edit statement"); var cancel = SlFind(flow, "Cancel statement");
            if (!export.Enabled) bad.Add("Export to CSV is disabled although the list has a statement");
            SbCheckLight(export, "Export to CSV", Color.White, bad);
            SbCheckLight(edit, "Edit statement", Color.White, bad);
            SbCheckLight(print, "Print official SOA", Color.White, bad);
            if (edit.BackColor.ToArgb() == Color.Black.ToArgb() || edit.BackColor.ToArgb() == AppTheme.TextPrimary.ToArgb()) bad.Add("Edit statement is still a filled block");
            // Cancel: danger, border-less
            if (cancel.BackColor.ToArgb() != AppTheme.DangerSoft.ToArgb() || cancel.ForeColor.ToArgb() != AppTheme.DangerText.ToArgb()) bad.Add($"Cancel statement is {Hex(cancel.BackColor)} / {Hex(cancel.ForeColor)}, want the danger colours");
            if (cancel.FlatAppearance.BorderSize != 0) bad.Add("Cancel statement has a border");
            // order: Create, Export, Edit, Cancel; Cancel is the last button of the row and sits right of Edit and Export
            var buttons = flow.Controls.Cast<Control>().OfType<Button>().ToList();
            if (buttons.Count == 0 || buttons[^1] != cancel) bad.Add("Cancel statement is not the last button of the row (last: " + buttons.LastOrDefault()?.Text + ")");
            int iC = buttons.IndexOf(P5Get<Button>(view, "btnToggleForm")), iX = buttons.IndexOf(export), iE = buttons.IndexOf(edit);
            if (!(iC == 0 && iC < iX && iX < iE && iE < buttons.IndexOf(cancel))) bad.Add("button order is " + string.Join(" | ", buttons.Select(b => b.Text)));
            if (SlPos(view, cancel).X <= SlPos(view, edit).X || SlPos(view, cancel).X <= SlPos(view, export).X) bad.Add("Cancel statement is not right of Edit / Export");
            // Print official SOA stays alone in the bottom bar
            if (!SlInTree(bottom, print)) bad.Add("Print official SOA is not in the bottom bar");
            var inBar = VisibleButtonsIn(bottom).ToList();
            if (inBar.Count != 1 || inBar[0] != print) bad.Add("the bottom bar holds: " + string.Join(", ", inBar.Select(b => b.Text)));
            // the enable rules are unchanged: Export greys out on an empty list
            var grid = P5Get<DataGridView>(view, "gridSoa");
            var search = P5Get<TextBox>(view, "txtGridSearch"); search.Text = "zzz-no-such-statement"; Pump(600);
            if (grid.Rows.Count != 0) bad.Add("the search did not empty the list");
            else if (export.Enabled) bad.Add("Export to CSV stays enabled on an empty list");
            search.Text = ""; Pump(400);
            lock (boxes.Boxes) if (boxes.Boxes.Count > 0) bad.Add("a message box appeared: " + string.Join(" / ", boxes.Boxes));
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string SoaList_Badge_ShowsCount_HiddenAtZero()
    {
        Fresh(); RunBackfill(); LockClient();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        int b2 = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(b2);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var (view, host) = LockOpen();
            using var _ = host;
            var bad = new List<string>();
            var T = typeof(StatementOfAccountView);
            var create = P5Get<Button>(view, "btnToggleForm");
            int Count() => (int)T.GetField("soaReadyCount", SwF)!.GetValue(view)!;
            string Text() => (string)T.GetMethod("SoaBadgeText", SwF)!.Invoke(view, null)!;
            void Set(int n) { T.GetMethod("SetSoaReadyCount", SwF)!.Invoke(view, new object[] { n }); Pump(150); }
            int waiting = MJdatabase.GetTripReportsWaitingForStatement().Count;
            // the real list: 2 completed trip reports wait, the pill says 2 and is drawn
            if (waiting != 2) bad.Add("expected 2 waiting trip reports, the database says " + waiting);
            if (Count() != waiting || Text() != waiting.ToString()) bad.Add($"the pill counts {Count()} ('{Text()}'), the waiting list has {waiting}");
            var (white, total, rect) = SlBadgePixels(view, create);
            if (rect.IsEmpty || white < total / 4) bad.Add($"the pill is not drawn (white pixels {white} of {total})");
            int widthWith = create.Width;
            if (P5Get<StatementReadyPanel>(view, "soaReadyBanner").Count != Count()) bad.Add("the pill and the ready panel disagree");
            // the number follows the list; above 99 it reads 99+
            Set(7); if (Text() != "7") bad.Add("7 waiting reads '" + Text() + "'");
            Set(150); if (Text() != "99+") bad.Add("150 waiting reads '" + Text() + "'");
            // zero: no pill, the button is narrower, still enabled
            Set(0);
            if (Text().Length != 0) bad.Add("at 0 the pill text is '" + Text() + "'");
            (white, total, rect) = SlBadgePixels(view, create);
            if (!rect.IsEmpty || white > 0) bad.Add($"a pill is drawn at 0 (rect {rect}, white pixels {white})");
            if (create.Width >= widthWith) bad.Add($"the button did not shrink without the pill ({create.Width} vs {widthWith})");
            if (!create.Enabled || !create.Visible) bad.Add("the button is not enabled / visible at 0");
            // refreshing the list brings the real count back
            Set(0);
            T.GetMethod("RefreshData", SwF)!.Invoke(view, null); Pump(500);
            if (Count() != waiting) bad.Add($"after a refresh the pill counts {Count()}, want {waiting}");
            lock (boxes.Boxes) if (boxes.Boxes.Count > 0) bad.Add("a message box appeared: " + string.Join(" / ", boxes.Boxes));
            host.Close();
            return string.Join("; ", bad);
        });
    }
}
