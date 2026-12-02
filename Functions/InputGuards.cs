using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions
{
    /// <summary>Keystroke-level guards: whole numbers only in crate fields, and duplicate-free key columns in grids.</summary>
    public static class InputGuards
    {
        private static readonly Regex UnsignedInt = new Regex(@"^\d{0,6}$");
        private static void BlockNonDigits(object? sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true;
        }
        /// <summary>Text boxes and number boxes: only the digits 0-9 can be typed or pasted (no letters, signs or decimals).</summary>
        public static void DigitsOnly(params Control?[] controls)
        {
            foreach (var c in controls)
            {
                if (c == null) continue;
                c.KeyPress -= BlockNonDigits;
                c.KeyPress += BlockNonDigits;
                if (c is NumericUpDown n)
                {
                    n.DecimalPlaces = 0;
                    if (n.Minimum < 0) n.Minimum = 0;
                    // Pasted text: keep the digits only.
                    n.Validating += (s, e) =>
                    {
                        string digits = new string((n.Text ?? "").Where(char.IsDigit).ToArray());
                        if (digits != n.Text) n.Text = digits.Length == 0 ? "0" : digits;
                    };
                }
                else if (c is TextBox t)
                {
                    t.TextChanged += (s, e) =>
                    {
                        if (UnsignedInt.IsMatch(t.Text)) return;
                        int caret = t.SelectionStart;
                        string digits = new string(t.Text.Where(char.IsDigit).ToArray());
                        if (digits.Length > 6) digits = digits.Substring(0, 6);
                        t.Text = digits;
                        t.SelectionStart = Math.Min(caret, t.TextLength);
                    };
                }
            }
        }
        /// <summary>Nov 17: the length of a Philippine mobile number (09XXXXXXXXX).</summary>
        public const int MobileDigits = 11;

        /// <summary>
        /// Nov 17: contact number boxes take a mobile number of 11 digits only (09XXXXXXXXX): letters, spaces and signs can't be typed,
        /// pasted text keeps its digits ("+63 917 123 4567" becomes 09171234567) and anything past 11 digits is cut off.
        /// </summary>
        public static void MobileNumber(params TextBox?[] boxes)
        {
            foreach (var t in boxes)
            {
                if (t == null) continue;
                t.MaxLength = MobileDigits;
                t.KeyPress -= BlockNonDigits;
                t.KeyPress += BlockNonDigits;
                if (string.IsNullOrEmpty(t.PlaceholderText) || t.PlaceholderText.Contains(' ') || t.PlaceholderText.Contains('-')) t.PlaceholderText = "09XXXXXXXXX";
                bool busy = false;
                t.TextChanged += (s, e) =>
                {
                    if (busy) return;
                    string clean = CleanMobile(t.Text);
                    if (clean == t.Text) return;
                    busy = true;
                    try
                    {
                        int caret = t.SelectionStart;
                        t.Text = clean;
                        t.SelectionStart = Math.Min(caret, t.TextLength);
                    }
                    finally { busy = false; }
                };
                string first = CleanMobile(t.Text);
                if (first != t.Text) t.Text = first;
            }
        }

        /// <summary>Digits only, a leading +63 / 63 turned into 0, at most 11 digits.</summary>
        public static string CleanMobile(string? text)
        {
            string raw = (text ?? "").Trim();
            string digits = new string(raw.Where(char.IsDigit).ToArray());
            if ((raw.StartsWith("+63") || (digits.StartsWith("63") && digits.Length == 12)) && digits.StartsWith("63")) digits = "0" + digits.Substring(2);
            return digits.Length > MobileDigits ? digits.Substring(0, MobileDigits) : digits;
        }

        /// <summary>Grid columns that hold counts: typing is limited to digits, and a non-number can't be committed.</summary>
        public static void DigitsOnlyColumns(DataGridView grid, params string[] columnNames)
        {
            var names = new HashSet<string>(columnNames, StringComparer.OrdinalIgnoreCase);
            grid.EditingControlShowing += (s, e) =>
            {
                if (e.Control is not TextBox tb) return;
                tb.KeyPress -= BlockNonDigits;
                var col = grid.CurrentCell?.OwningColumn;
                if (col != null && names.Contains(col.Name)) tb.KeyPress += BlockNonDigits;
            };
            grid.CellValidating += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || !names.Contains(grid.Columns[e.ColumnIndex].Name)) return;
                string v = (e.FormattedValue?.ToString() ?? "").Trim();
                grid.Rows[e.RowIndex].ErrorText = "";
                if (!UnsignedInt.IsMatch(v))
                {
                    grid.Rows[e.RowIndex].ErrorText = $"{grid.Columns[e.ColumnIndex].HeaderText.Replace("✎", "").Trim()} must be a whole number (0 or more).";
                    // Dec 3: no e.Cancel: a cancelled validation traps the focus in the grid (no other box can be clicked); CellEndEdit puts the old value back
                }
            };
            var beforeEdit = new Dictionary<(int, int), string>();
            grid.CellBeginEdit += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && names.Contains(grid.Columns[e.ColumnIndex].Name))
                    beforeEdit[(e.RowIndex, e.ColumnIndex)] = (grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString() ?? "").Trim();
            };
            grid.CellEndEdit += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || !names.Contains(grid.Columns[e.ColumnIndex].Name)) return;
                var cell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
                if (!string.IsNullOrWhiteSpace(cell.Value?.ToString()) && !UnsignedInt.IsMatch(cell.Value!.ToString()!.Trim()))
                    cell.Value = beforeEdit.TryGetValue((e.RowIndex, e.ColumnIndex), out var old) && UnsignedInt.IsMatch(old) ? old : "0";   // Dec 3: a non-number is put back
                if (string.IsNullOrWhiteSpace(cell.Value?.ToString())) cell.Value = "0";
            };
        }
        // ------------------------------------------------------------------ Dec 3: amounts (peso values typed into a text box or a grid cell)
        /// <summary>The bubble text shown when a letter, space or symbol is typed or pasted into an amount.</summary>
        public const string MoneyMessage = "Enter digit amount only, e.g. 1000.";

        private sealed class MoneyState { public string Last = ""; public bool Busy; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TextBox, MoneyState> moneyStates = new();
        private static MoneyState StateOf(TextBox tb) => moneyStates.GetValue(tb, _ => new MoneyState { Last = tb.Text });

        /// <summary>Digits, commas and at most one decimal point with at most 2 decimals (an empty text is fine).</summary>
        public static bool IsMoneyShape(string s)
        {
            int dot = -1;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '.') { if (dot >= 0) return false; dot = i; }
                else if (!(c >= '0' && c <= '9') && c != ',') return false;
            }
            return dot < 0 || s.Length - dot - 1 <= 2;
        }

        /// <summary>A committed amount: a number of 0 or more, as typed ("8,500.50" and "8500." are fine).</summary>
        public static bool IsMoneyValue(string? s)
        {
            string t = (s ?? "").Replace(",", "").Replace("₱", "").Trim();
            return t.Length > 0 && IsMoneyShape(t) && t.Any(char.IsDigit);
        }

        /// <summary>Pasted text cut down to digits and the first decimal point (2 decimals at most): "₱8,500.50abc" becomes 8500.50.</summary>
        public static string CleanMoney(string? text)
        {
            var sb = new System.Text.StringBuilder();
            bool dot = false; int decimals = 0;
            foreach (char c in text ?? "")
            {
                if (c >= '0' && c <= '9') { if (dot) { if (decimals >= 2) continue; decimals++; } sb.Append(c); }
                else if (c == '.' && !dot) { dot = true; sb.Append(c); }
            }
            return sb.ToString();
        }

        private static void MoneyBubble(TextBox tb, string message)
        {
            if (ValidationBubble.IsShowing && ValidationBubble.CurrentMessage == message && (ReferenceEquals(ValidationBubble.CurrentField, tb) || ReferenceEquals(ValidationBubble.CurrentField, tb.Parent))) return;
            // never the "Check this field" pop-up: under the box, else under the grid's current cell, else just the row's error text
            if (tb.IsHandleCreated && tb.Visible && tb.Width > 0 && tb.Height > 0 && ValidationBubble.ShowAt(tb, tb.RectangleToScreen(tb.ClientRectangle), message)) return;
            if (tb.Parent is DataGridView g && g.CurrentCell != null)
            {
                var cell = g.CurrentCell;
                var r = g.GetCellDisplayRectangle(cell.ColumnIndex, cell.RowIndex, false);
                if (r.Width > 0 && r.Height > 0 && ValidationBubble.ShowAt(g, g.RectangleToScreen(r), message)) return;
                if (cell.RowIndex >= 0) g.Rows[cell.RowIndex].ErrorText = message;
            }
        }

        private static void MoneyKey(TextBox tb, KeyPressEventArgs e)
        {
            char c = e.KeyChar;
            if (char.IsControl(c)) return;
            if (!(c >= '0' && c <= '9') && c != '.' && c != ',') { e.Handled = true; MoneyBubble(tb, MoneyMessage); return; }
            int start = Math.Min(tb.SelectionStart, tb.TextLength), len = Math.Min(tb.SelectionLength, tb.TextLength - start);
            string next = tb.Text.Remove(start, len).Insert(start, c.ToString());
            if (!IsMoneyShape(next)) { e.Handled = true; MoneyBubble(tb, MoneyMessage); }
        }

        private static void MoneyText(TextBox tb)
        {
            var st = StateOf(tb);
            if (st.Busy) return;
            string t = tb.Text;
            if (IsMoneyShape(t)) { st.Last = t; return; }
            // A paste with letters or symbols: keep its number; with no number in it the old text stays.
            string clean = CleanMoney(t);
            if (clean.Length == 0 || !clean.Any(char.IsDigit)) clean = st.Last;
            st.Busy = true;
            try { tb.Text = clean; tb.SelectionStart = tb.TextLength; st.Last = clean; }
            finally { st.Busy = false; }
            MoneyBubble(tb, MoneyMessage);
        }

        /// <summary>Plain text box for an amount: only digits, commas and one decimal point (2 decimals at most) can be typed; a paste keeps its number only. A blocked key shows the validation bubble.</summary>
        public static void MoneyBox(TextBox tb, Func<bool>? active = null)
        {
            tb.KeyPress += (s, e) => { if (active == null || active()) MoneyKey(tb, e); };
            tb.TextChanged += (s, e) => { if (active == null || active()) MoneyText(tb); };
        }

        private static void MoneyGridKey(object? s, KeyPressEventArgs e) { if (s is TextBox tb) MoneyKey(tb, e); }
        private static void MoneyGridText(object? s, EventArgs e) { if (s is TextBox tb) MoneyText(tb); }

        /// <summary>
        /// Grid columns that hold an amount: only digits, commas and one decimal point can be typed (a blocked key shows the validation bubble under the
        /// cell's box), a paste keeps its number only, and a committed value that is not a number of 0 or more is put back. Nothing is cancelled
        /// (a cancelled validation traps the focus in the grid). Call it BEFORE hooking handlers on the editing box's TextChanged (live totals),
        /// so a paste is cleaned before it is committed.
        /// </summary>
        public static void MoneyColumns(DataGridView grid, params string[] columnNames)
        {
            var names = new HashSet<string>(columnNames, StringComparer.OrdinalIgnoreCase);
            grid.EditingControlShowing += (s, e) =>
            {
                if (e.Control is not TextBox tb) return;
                tb.KeyPress -= MoneyGridKey; tb.TextChanged -= MoneyGridText;
                var col = grid.CurrentCell?.OwningColumn;
                if (col == null || !names.Contains(col.Name)) return;
                StateOf(tb).Last = tb.Text;
                tb.KeyPress += MoneyGridKey; tb.TextChanged += MoneyGridText;
            };
            grid.CellValidating += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || !names.Contains(grid.Columns[e.ColumnIndex].Name)) return;
                string v = (e.FormattedValue?.ToString() ?? "").Trim();
                grid.Rows[e.RowIndex].ErrorText = v.Length == 0 || IsMoneyValue(v) ? "" : "Enter an amount of 0 or more, e.g. 8500 or 8500.50";
                // no e.Cancel: a cancelled validation traps the focus in the grid; CellEndEdit puts the old value back
            };
            var before = new Dictionary<(int, int), object?>();
            grid.CellBeginEdit += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && names.Contains(grid.Columns[e.ColumnIndex].Name))
                    before[(e.RowIndex, e.ColumnIndex)] = grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
            };
            grid.CellEndEdit += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || !names.Contains(grid.Columns[e.ColumnIndex].Name)) return;
                var cell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
                string v = (cell.Value?.ToString() ?? "").Trim();
                if (v.Length > 0 && !IsMoneyValue(v))
                    cell.Value = before.TryGetValue((e.RowIndex, e.ColumnIndex), out var old) ? old : null;
                grid.Rows[e.RowIndex].ErrorText = "";
            };
        }
        /// <summary>Grid columns that hold a person's name: typing is limited to letters, spaces and the marks . - ' , and a name with numbers can't be committed.</summary>
        public static void PersonNameColumns(DataGridView grid, params string[] columnNames)
        {
            var names = new HashSet<string>(columnNames, StringComparer.OrdinalIgnoreCase);
            void BlockNonLetters(object? s, KeyPressEventArgs e)
            {
                if (char.IsControl(e.KeyChar) || char.IsLetter(e.KeyChar) || " .-',".IndexOf(e.KeyChar) >= 0) return;
                e.Handled = true;
            }
            grid.EditingControlShowing += (s, e) =>
            {
                if (e.Control is not TextBox tb) return;
                tb.KeyPress -= BlockNonLetters;
                var col = grid.CurrentCell?.OwningColumn;
                if (col != null && names.Contains(col.Name)) tb.KeyPress += BlockNonLetters;
            };
            grid.CellValidating += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || !names.Contains(grid.Columns[e.ColumnIndex].Name)) return;
                string v = (e.FormattedValue?.ToString() ?? "").Trim();
                grid.Rows[e.RowIndex].ErrorText = "";
                if (v.Length > 0 && v.Any(char.IsDigit))
                {
                    grid.Rows[e.RowIndex].ErrorText = $"{grid.Columns[e.ColumnIndex].HeaderText.Replace("✎", "").Trim()} must be a person's name: letters only, no numbers.";
                    // Dec 3: no e.Cancel (it traps the focus in the grid); CellEndEdit puts the old value back
                }
            };
            var nameBefore = new Dictionary<(int, int), string>();
            grid.CellBeginEdit += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && names.Contains(grid.Columns[e.ColumnIndex].Name))
                    nameBefore[(e.RowIndex, e.ColumnIndex)] = (grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString() ?? "").Trim();
            };
            grid.CellEndEdit += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || !names.Contains(grid.Columns[e.ColumnIndex].Name)) return;
                var cell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
                if ((cell.Value?.ToString() ?? "").Any(char.IsDigit))
                    cell.Value = nameBefore.TryGetValue((e.RowIndex, e.ColumnIndex), out var old) && !old.Any(char.IsDigit) ? old : "";   // Dec 3: a name with numbers is put back
            };
        }
        /// <summary>A grid column whose values must be unique (case-insensitive), checked while typing.</summary>
        public static void UniqueColumn(DataGridView grid, string columnName, string label, Func<int, string, string?>? extraCheck = null)
        {
            grid.CellValidating += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Name != columnName) return;
                string v = (e.FormattedValue?.ToString() ?? "").Trim();
                if (v.Length == 0) return;
                for (int i = 0; i < grid.Rows.Count; i++)
                {
                    if (i == e.RowIndex || grid.Rows[i].IsNewRow) continue;
                    if (string.Equals((grid.Rows[i].Cells[columnName].Value?.ToString() ?? "").Trim(), v, StringComparison.OrdinalIgnoreCase))
                    {
                        grid.Rows[e.RowIndex].ErrorText = $"{label} {v} is already used on row {i + 1}.";
                        MessageBox.Show(grid.FindForm(), $"{label} \"{v}\" is already used on row {i + 1}. Each {label.ToLowerInvariant()} must be unique.", label + " Already Exists", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        e.Cancel = true;
                        return;
                    }
                }
                string? problem = extraCheck?.Invoke(e.RowIndex, v);
                if (!string.IsNullOrEmpty(problem))
                {
                    grid.Rows[e.RowIndex].ErrorText = problem;
                    MessageBox.Show(grid.FindForm(), problem, "Check " + label.ToLowerInvariant(), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    e.Cancel = true;
                }
            };
        }
    }
}
