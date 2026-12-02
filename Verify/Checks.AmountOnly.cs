using System;
using System.Linq;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

public static partial class Checks
{
    // Dec 3: Amount and Fuel surcharge of the statement's trips table take numbers only (letters / symbols blocked with the bubble, paste keeps its number).

    private static void AoChar(Control c, char ch) { TsSend(c.Handle, 0x0102, (IntPtr)ch, IntPtr.Zero); Pump(15); }   // WM_CHAR straight to the edit box
    private static void AoType(Control c, string s) { foreach (char ch in s) AoChar(c, ch); Pump(60); }
    private static void AoPaste(TextBox tb, string text) { tb.SelectAll(); Clipboard.SetText(text); TsSend(tb.Handle, 0x0302, IntPtr.Zero, IntPtr.Zero); Pump(80); }   // WM_PASTE

    private static string AoRun(Func<DataGridView, DataGridViewRow, string, Func<TextBox>, string> body)
    {
        Fresh(); RunBackfill();
        int a = SdTrip(3, 1, "Store A");
        return SdView((view, grid) =>
        {
            try {
            SdCall(view, "OpenNewStatement"); Pump(400);
            { var bf = typeof(StatementOfAccountView).GetField("isBindingForm", SdF)!; bf.SetValue(view, true); SdCall(view, "ShowClientName", "CLIENT A"); bf.SetValue(view, false); }
            SdAdd(view, a);
            view.GoToStep(2); Pump(500);
            view.FindForm()!.Activate(); Pump(200);
            var row = SdRows(grid).First(r => SdCell(r, "colDeliveryId") == a.ToString());
            var bad = new System.Collections.Generic.List<string>();
            foreach (var col in new[] { "colAmount", "colFuel" })
            {
                grid.Focus(); grid.CurrentCell = row.Cells[col];
                if (!grid.BeginEdit(true)) { bad.Add(col + ": the cell does not open for typing"); continue; }
                Pump(100);
                TextBox Edit() => (TextBox)grid.EditingControl!;
                string r = body(grid, row, col, Edit);
                if (r.Length > 0) bad.Add(col + ": " + r);
                if (grid.IsCurrentCellInEditMode) grid.EndEdit();
                Pump(60);
                ValidationBubble.CloseAll();
            }
            ValidationBubble.CloseAll(); try { grid.CurrentCell = null; } catch (Exception) { }
            return string.Join(" | ", bad);
            } catch (Exception ex) { return "EX " + string.Join(" // ", ex.ToString().Split((char)10).Take(6)); }
        });
    }

    private static string AoBubble(TextBox tb) => ValidationBubble.IsShowing && ReferenceEquals(ValidationBubble.CurrentField, tb) && ValidationBubble.CurrentMessage == InputGuards.MoneyMessage ? "" : "no amount bubble under the box (showing: " + (ValidationBubble.IsShowing ? ValidationBubble.CurrentMessage : "none") + ", last: " + ValidationBubble.LastMessage + ", gridvis=" + (tb.Parent?.Visible) + " chain=" + string.Join(">", System.Linq.Enumerable.Select(Chain(tb), c => c.Name + (c.Visible ? "+" : "-"))) + ", vis=" + tb.Visible + " h=" + tb.IsHandleCreated + " top=" + tb.TopLevelControl?.GetType().Name + " ownervis=" + (tb.TopLevelControl as Form)?.Visible + ")";

    [Check]
    public static string AmountOnly_Soa_LettersAndSymbols_AreBlocked_CellUnchanged_BubbleShown()
        => AoRun((grid, row, col, edit) =>
        {
            var tb = edit();
            AoType(tb, "hg");
            if (tb.Text != "") return $"'hg' got into the box: '{tb.Text}'";
            string b = AoBubble(tb); if (b.Length > 0) return b;
            ValidationBubble.CloseAll();
            AoType(tb, "-+₱ !@#$%^&*()abcXYZ");
            if (tb.Text != "") return $"symbols got into the box: '{tb.Text}'";
            if (SdCell(row, col).Length > 0) return $"the cell changed to '{SdCell(row, col)}'";
            return AoBubble(tb);
        });

    [Check]
    public static string AmountOnly_Soa_DigitsAndDecimal_AreAccepted_ThirdDecimalBlocked()
        => AoRun((grid, row, col, edit) =>
        {
            var tb = edit();
            AoType(tb, "8500.50");
            if (tb.Text != "8500.50") return $"typed 8500.50, the box holds '{tb.Text}'";
            if (SdCell(row, col) != "8500.50") return $"the live total did not get the figure: cell holds '{SdCell(row, col)}'";
            AoType(tb, "7");
            if (tb.Text != "8500.50") return $"a 3rd decimal was taken: '{tb.Text}'";
            AoType(tb, ".");
            if (tb.Text != "8500.50") return $"a 2nd decimal point was taken: '{tb.Text}'";
            { string b2 = AoBubble(tb); if (b2.Length > 0) return "2nd decimal point: " + b2; }
            return "";
        });

    [Check]
    public static string AmountOnly_Soa_Paste_KeepsTheNumberOnly_AndNothingNumericKeepsTheOldText()
        => AoRun((grid, row, col, edit) =>
        {
            var tb = edit();
            AoPaste(tb, "₱8,500.50abc");
            if (tb.Text != "8500.50") return $"pasted '₱8,500.50abc', the box holds '{tb.Text}'";
            string b = AoBubble(tb); if (b.Length > 0) return b;
            if (SdCell(row, col) != "8500.50") return $"the cell holds '{SdCell(row, col)}' after the paste";
            ValidationBubble.CloseAll();
            AoPaste(tb, "abc!@#");
            if (tb.Text != "8500.50") return $"pasting letters changed the box to '{tb.Text}' (the old text should stay)";
            b = AoBubble(tb); if (b.Length > 0) return b;
            AoPaste(tb, "1.2.3");
            if (tb.Text != "1.23") return $"pasted '1.2.3', the box holds '{tb.Text}'";
            return "";
        });

    [Check]
    public static string AmountOnly_Soa_FocusIsNotTrapped_AndALoneCommaIsPutBack()
        => AoRun((grid, row, col, edit) =>
        {
            var tb = edit();
            AoType(tb, "1200");
            grid.CurrentCell = row.Cells["colDest"]; Pump(100);   // leaving the cell ends the edit (the grid edits on enter)
            if (SdCell(row, col) != "1200") return $"1200 was not kept: '{SdCell(row, col)}'";
            grid.CurrentCell = row.Cells[col]; grid.BeginEdit(true); Pump(60); tb = edit();
            tb.SelectAll(); AoType(tb, "x"); AoType(tb, ",");   // "," alone is not a number
            grid.CurrentCell = row.Cells["colDest"]; Pump(100);
            if (SdCell(row, col) != "1200") return $"[edit={grid.IsCurrentCellInEditMode}] a lone comma was kept: '{SdCell(row, col)}' (should be back to 1200)";
            // after bad typing another box can still be clicked / focused (no trapped cursor)
            grid.CurrentCell = row.Cells[col]; grid.BeginEdit(true); Pump(60); tb = edit(); AoType(tb, "hg");
            var other = SwGet<Button>((StatementOfAccountView)grid.FindForm()!.Controls.Cast<Control>().First(c => c is StatementOfAccountView), "btnNext");
            other.Focus(); Pump(150);
            if (!other.ContainsFocus && !other.Focused) return "the cursor is trapped in the table (another box could not be focused)";
            return "";
        });
}
public static partial class Checks
{
    private static System.Collections.Generic.IEnumerable<Control> Chain(Control c) { for (var p = c; p != null; p = p.Parent) yield return p; }
}
