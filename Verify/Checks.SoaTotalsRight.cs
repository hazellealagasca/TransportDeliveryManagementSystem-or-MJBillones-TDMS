using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>Dec 3: the statement screen's totals sit on the right under the trips grid (a compact table with the VAT / net of VAT pair set between big brackets) and the TOTAL AMOUNT DUE card is a compact card on the right.</summary>
public static partial class Checks
{
    private static List<string> SoaTotalsRightProbe(StatementOfAccountView view, Form host, string tag)
    {
        var bad = new List<string>();
        var grid = FieldOf<DataGridView>(view, "gridItems")!;
        var panel = (SoaSheetTotalsPanel)typeof(StatementOfAccountView).GetField("sheetTotals", SwF)!.GetValue(view)!;
        var tape = (TapeCard)typeof(StatementOfAccountView).GetField("soaTape", SwF)!.GetValue(view)!;
        void Num(string n, decimal v) => FieldOf<NumericUpDown>(view, n)!.Value = v;
        Num("numTotalSales", 286100.00m); Num("numVat", 30653.57m); Num("numNetOfVat", 255446.43m); Num("numFuelSurchargeTotal", 0m); Num("numWithholdingTax", 5108.93m); Num("numTotalAmountDue", 280991.07m);
        typeof(StatementOfAccountView).GetMethod("UpdateSoaTape", SwF)!.Invoke(view, null);
        panel.Relayout(); Pump(300);
        var L = panel.BuildLayout();
        string t = tag + ": ";
        if (panel.Width <= 0 || tape.Width <= 0) { bad.Add(t + "the totals panel or the card has no size"); return bad; }

        // the table: right-aligned, only as wide as it needs
        if (L.Table.Right != panel.Width) bad.Add($"{t}the table is not at the right edge (right {L.Table.Right}, panel {panel.Width})");
        if (tag == "normal" && L.Table.Width >= panel.Width - 100) bad.Add($"{t}the table is not narrower than the grid ({L.Table.Width} of {panel.Width})");
        if (L.Table.Left < 0 || L.Table.Width > panel.Width) bad.Add($"{t}the table spills outside the panel ({L.Table.Left}..{L.Table.Right} of {panel.Width})");
        if (tag == "normal" && L.Table.Width > grid.Width) bad.Add($"{t}the table is wider than the grid");
        if (L.Table.Bottom > panel.Height + 1) bad.Add($"{t}the table is taller than the panel ({L.Table.Bottom} > {panel.Height})");

        // the VAT / net of VAT pair sits inside one bracket group, between the first and the withholding rows
        if (L.SubRows.Length != 2) bad.Add(t + "the bracket group does not have two rows");
        else
        {
            foreach (var r in L.SubRows) if (!L.Group.Contains(r)) bad.Add($"{t}a sub row {r} is outside the bracket group {L.Group}");
            if (!L.Group.Contains(L.LeftBracket) || !L.Group.Contains(L.RightBracket)) bad.Add(t + "a bracket is outside the group");
            if (L.LeftBracket.Left >= L.RightBracket.Left) bad.Add(t + "the brackets are not left and right of each other");
            if (L.LeftBracket.Height < L.RowHeight * 3 / 2 || L.RightBracket.Height < L.RowHeight * 3 / 2) bad.Add(t + "the brackets are not tall enough for both lines");
            if (!(L.MainRows[0].Bottom <= L.Group.Top && L.Group.Bottom <= L.MainRows[1].Top)) bad.Add(t + "the group is not between the first row and the withholding row");
            if (!L.Table.Contains(L.Group)) bad.Add(t + "the group is outside the table");
            if (L.ColonX < L.LabelColumn.Left || L.ColonX > L.RightBracket.Left) bad.Add(t + "the colon column is outside the group");
            // the whole group (both brackets, both labels, both values) is in the label column, left of the value-column divider
            int div = L.ValueColumn.Left;
            if (L.LeftBracket.Left < L.LabelColumn.Left) bad.Add(t + "the left bracket is left of the label column");
            if (L.RightBracket.Right >= div) bad.Add($"{t}the right bracket reaches the value column divider ({L.RightBracket.Right} >= {div})");
            foreach (var r in L.SubValues) if (r.Right >= div) bad.Add($"{t}a bracketed value reaches the divider ({r.Right} >= {div})");
            foreach (var r in L.SubLabels) if (r.Right > L.ColonX || r.Left < L.LeftBracket.Right) bad.Add($"{t}a bracketed label is outside brackets/colon ({r})");
            if (L.SubValues.Length != 2 || L.SubLabels.Length != 2) bad.Add(t + "the bracket group lacks its label/value areas");
            if (L.Group.Right > div) bad.Add(t + "the bracket group box spills into the value column");
            if (L.RightBracket.Right < div - L.RowHeight) bad.Add(t + "the right bracket is not just left of the divider");
        }
        // nothing clips: the widest label and the biggest figure fit their columns
        float z = UiZoom.Factor;
        using (var normal = new Font("Segoe UI", 12F * z))
        using (var strong = new Font("Segoe UI", 12F * z, FontStyle.Bold))
        using (var subF = new Font("Segoe UI", 10F * z))
        {
            const TextFormatFlags m = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            int lw = TextRenderer.MeasureText("Total Sales + Fuel surcharge (VAT Inclusive)", normal, Size.Empty, m).Width;
            int fw = TextRenderer.MeasureText("286,100.00", strong, Size.Empty, m).Width;
            if (lw > L.LabelColumn.Width) bad.Add($"{t}the first label is clipped ({lw} > {L.LabelColumn.Width})");
            if (fw > L.ValueColumn.Width) bad.Add($"{t}the figures are clipped ({fw} > {L.ValueColumn.Width})");
            // Dec 3: 12 pt main rows (TOTAL AMOUNT DUE bold) and 10 pt bracketed pair; the rows are tall enough for them
            if (SoaSheetTotalsPanel.MainPt != 12F || SoaSheetTotalsPanel.SubPt != 10F) bad.Add($"{t}the table text is {SoaSheetTotalsPanel.MainPt} / {SoaSheetTotalsPanel.SubPt} pt, expected 12 / 10");
            if (TextRenderer.MeasureText("TOTAL AMOUNT DUE", strong, Size.Empty, m).Width > L.LabelColumn.Width) bad.Add($"{t}the total label is clipped");
            if (TextRenderer.MeasureText("Ag", strong, Size.Empty, m).Height > L.RowHeight) bad.Add($"{t}the rows ({L.RowHeight}px) are shorter than the 12 pt text");
            for (int k = 0; k < 2; k++)
            {
                int sw = TextRenderer.MeasureText(k == 0 ? "Less: VAT (12%)" : "Amount: Net of VAT", subF, Size.Empty, m).Width;
                if (sw > L.SubLabels[k].Width) bad.Add($"{t}a bracketed label is clipped ({sw} > {L.SubLabels[k].Width})");
                int sv = TextRenderer.MeasureText("255,446.43", subF, Size.Empty, m).Width;
                if (sv > L.SubValues[k].Width) bad.Add($"{t}a bracketed value is clipped ({sv} > {L.SubValues[k].Width})");
            }
            if (TextRenderer.MeasureText("Ag", subF, Size.Empty, m).Height > L.RowHeight) bad.Add($"{t}the rows are shorter than the 10 pt text");
        }
        if (panel.Height < panel.LineHeight * 5) bad.Add($"{t}the panel is shorter than its five lines ({panel.Height})");

        // the maroon card: right-aligned, narrower than its host, inside it
        var slab = tape.SlabBounds;
        if (slab.IsEmpty) bad.Add(t + "the card has no slab");
        else
        {
            if (slab.Right > tape.Width || slab.Left < 0 || slab.Bottom > tape.Height || slab.Top < 0) bad.Add($"{t}the card spills outside its host ({slab} in {tape.Size})");
            if (tag == "normal" && slab.Width >= tape.Width - 100) bad.Add($"{t}the card is not narrower than its host ({slab.Width} of {tape.Width})");
            if (tape.Width - slab.Right > tape.Width / 8 + 60) bad.Add($"{t}the card is not at the right ({tape.Width - slab.Right} px gap)");
            if (tag == "normal" && slab.Left < tape.Width / 3) bad.Add($"{t}the card leaves no plain surface on its left (starts at {slab.Left})");
            // Dec 3: the card keeps the table's left edge and width after the table grew
            int tableLeft = panel.PointToScreen(new Point(L.Table.Left, 0)).X, slabLeft = tape.PointToScreen(new Point(slab.Left, 0)).X;
            if (Math.Abs(tableLeft - slabLeft) > 2) bad.Add($"{t}the card's left edge ({slabLeft}) is not the table's ({tableLeft})");
            if (Math.Abs(slab.Width - L.Table.Width) > 2) bad.Add($"{t}the card ({slab.Width}) is not as wide as the table ({L.Table.Width})");
        }
        return bad;
    }

    [Check]
    public static string SoaTotalsRight_TableAndCard_AreRightAlignedAndCompact()
    {
        Fresh(); RunBackfill(); LockClient();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new VdBoxes();
            var (view, host) = LockOpen();
            using var _ = host;
            var T = typeof(StatementOfAccountView);
            T.GetMethod("OpenNewStatement", SwF)!.Invoke(view, null); Pump(500);
            T.GetMethod("SetClientQuietly", SwF)!.Invoke(view, new object[] { "CLIENT A" }); Pump(400);
            T.GetMethod("AutoFillClientTrips", SwF)!.Invoke(view, null); Pump(400);
            if (!view.TryNextStep()) return "could not reach step 2: " + string.Join(" | ", boxes.Boxes);
            Pump(500);
            var bad = SoaTotalsRightProbe(view, host, "normal");
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string SoaTotalsRight_RowButtonsHidden_ViewOnlyAndEdit()
    {
        Fresh(); RunBackfill();
        int d = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d);
        int paidSoa = SoaWithInvoice(d, "SI-9611", 1000m, out int invId);
        Exec("UPDATE StatementsOfAccount SET Status='Paid' WHERE Id=@i", ("@i", paidSoa));
        Exec("UPDATE Invoices SET Status='Paid' WHERE Id=@i", ("@i", invId));
        Seed.Receipt(invId, 1000m, "7011", paidSoa);
        int d2 = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(d2);
        int openSoa = SoaWithInvoice(d2, "SI-9612", 500m, out _);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var view = new StatementOfAccountView();
            using var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), Size = new Size(1500, 900), Opacity = 0 };
            view.Dock = DockStyle.Fill; host.Controls.Add(view); host.Show();
            Pump(800);
            var T = typeof(StatementOfAccountView);
            void Open(int id) => T.GetMethod("OpenEditStatement", SwF)!.Invoke(view, new object[] { MJdatabase.GetStatementOfAccountById(id)! });
            var btns = (Button[])T.GetField("soaBarButtons", SwF)!.GetValue(view)!;
            var bad = new List<string>();
            if (btns.Length != 6) return "expected 6 toolbar buttons, found " + btns.Length;
            Open(paidSoa); Pump(900);
            view.GoToStep(2); Pump(300);
            foreach (var b in btns) if (b.Visible) bad.Add($"view-only: '{b.Text}' is still shown");
            T.GetMethod("SetFormVisibility", SwF)!.Invoke(view, new object[] { false });
            Open(openSoa); Pump(900);
            view.GoToStep(2); Pump(300);
            foreach (var b in btns)
            {
                if (b.Visible) bad.Add($"edit mode: '{b.Text}' is shown");
            }
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string SoaTotalsRight_LargePrint_NoClipping()
    {
        Fresh(); RunBackfill(); LockClient();
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            float was = UiZoom.Factor; bool persist = UiZoom.PersistToDisk;
            try
            {
                UiZoom.PersistToDisk = false;
                using var boxes = new VdBoxes();
                var (view, host) = LockOpen();
                using var _ = host;
                var T = typeof(StatementOfAccountView);
                T.GetMethod("OpenNewStatement", SwF)!.Invoke(view, null); Pump(500);
                T.GetMethod("SetClientQuietly", SwF)!.Invoke(view, new object[] { "CLIENT A" }); Pump(400);
                T.GetMethod("AutoFillClientTrips", SwF)!.Invoke(view, null); Pump(400);
                if (!view.TryNextStep()) return "could not reach step 2";
                Pump(400);
                UiZoom.Set(1.5f); UiZoom.Apply(view); Pump(800);
                return string.Join("; ", SoaTotalsRightProbe(view, host, "large print"));
            }
            finally { UiZoom.Set(was); UiZoom.PersistToDisk = persist; }
        });
    }
}
