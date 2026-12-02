using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>Dec 2: a missing / wrong input shows a small bubble under the field (no OK pop-up); email "@", contact number and TIN format are checked the same way.</summary>
public static partial class Checks
{
    private static Form VbHost(params Control[] children)
    {
        var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ClientSize = new Size(600, 400) };
        host.Controls.AddRange(children); host.Show(); Pump(300);
        return host;
    }

    [Check]
    public static string ValidationBubble_MissingInput_ShowsBubbleAndTypingClosesIt()
    {
        return RunOnSta(() =>
        {
            var bad = new List<string>();
            var tb = new TextBox { Location = new Point(20, 20), Width = 200 };
            var other = new TextBox { Location = new Point(20, 80), Width = 200 };
            var host = VbHost(tb, other);
            try
            {
                tb.Focus(); Pump(50);
                using var boxes = new VdBoxes();
                MissingInput.Show(tb, "Please fill in the Name.", host);
                Pump(200);
                if (!ValidationBubble.IsShowing) bad.Add("no bubble was shown");
                if (ValidationBubble.CurrentMessage != "Please fill in the Name.") bad.Add("bubble message was [" + ValidationBubble.CurrentMessage + "]");
                if (ValidationBubble.CurrentField != tb) bad.Add("bubble is not on the field");
                if (boxes.Boxes.Any(b => !b.StartsWith("[Bubble]"))) bad.Add("a modal pop-up appeared: " + string.Join(" / ", boxes.Boxes));
                if (!MissingInput.IsMarked(tb)) bad.Add("the field was not marked");
                if (!tb.Focused) bad.Add("the bubble took the focus from the field");
                tb.Text = "x"; Pump(100);
                if (ValidationBubble.IsShowing) bad.Add("typing in the field did not close the bubble");

                ValidationBubble.Show(tb, "Another one."); Pump(50);
                ValidationBubble.Show(other, "Second bubble."); Pump(50);
                if (ValidationBubble.CurrentField != other) bad.Add("a new bubble did not replace the old one");
                other.Text = "y"; Pump(50);
                if (ValidationBubble.IsShowing) bad.Add("changing the second field did not close the bubble");

                ValidationBubble.Show(tb, "Esc closes me."); Pump(50);
                tb.Focus(); Pump(50);
                other.Focus(); Pump(100);
                if (ValidationBubble.IsShowing) bad.Add("leaving the field did not close the bubble");

                ValidationBubble.Show(tb, "Closing the form closes me."); Pump(50);
                if (!ValidationBubble.IsShowing) bad.Add("bubble not shown for second test");
            }
            finally { host.Close(); host.Dispose(); }
            Pump(100);
            if (ValidationBubble.IsShowing) bad.Add("closing the form left the bubble open");
            // no handle / not visible: no exception (falls back to a message box, which the checker closes)
            using (var boxes = new VdBoxes())
            {
                try { ValidationBubble.Show(new TextBox(), "No handle."); Pump(400); }
                catch (Exception ex) { bad.Add("showing on a field without a handle threw " + ex.GetType().Name); }
                if (boxes.Boxes.Count == 0) bad.Add("no fallback message for a field without a handle");
            }
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string ValidationBubble_FormatMessages()
    {
        var bad = new List<string>();
        var m = InputRules.EmailProblem("abcd");
        if (m == null || !m.Contains("'@'") || !m.Contains("'abcd'")) bad.Add("EmailProblem(abcd) = " + m);
        if (InputRules.EmailProblem("a@b.com") != null) bad.Add("a@b.com refused");
        if (InputRules.EmailProblem("") != null || InputRules.EmailProblem("   ") != null) bad.Add("blank email is a problem");
        var inc = InputRules.EmailProblem("abc@");
        if (inc == null || !inc.Contains("following '@'") || !inc.Contains("'abc@'")) bad.Add("EmailProblem(abc@) = " + inc);
        if (InputRules.EmailProblem("abc@def") == null) bad.Add("abc@def accepted");
        if (InputRules.EmailProblem("a@b@c.com") == null) bad.Add("two @ accepted");
        if (InputRules.PhoneProblem("12345") == null) bad.Add("short phone accepted");
        if (InputRules.PhoneProblem("09171234567") != null) bad.Add("good phone refused");
        if (InputRules.PhoneProblem("") != null) bad.Add("blank phone is a problem");
        if (InputRules.TinProblem("12") == null) bad.Add("TIN 12 accepted");
        if (InputRules.TinProblem("006-896-371-000") != null) bad.Add("12-digit TIN refused");
        if (InputRules.TinProblem("006-896-371") != null) bad.Add("9-digit TIN refused");
        if (InputRules.TinProblem("") != null) bad.Add("blank TIN is a problem here");
        return string.Join("; ", bad);
    }

    [Check]
    public static string ValidationBubble_ClientSave_BadEmailPhoneTin_BubbleOnTheBox()
    {
        Fresh();
        return RunOnSta(() =>
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            var bad = new List<string>();
            var view = new ClientManagementView { Dock = DockStyle.Fill };
            var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ClientSize = new Size(1500, 900) };
            host.Controls.Add(view); host.Show(); Pump(600);
            try
            {
                using var boxes = new VdBoxes();
                var vt = typeof(ClientManagementView);
                TextBox Box(string f) => (TextBox)vt.GetField(f, F)!.GetValue(view)!;
                void Set(string f, string v) => Box(f).Text = v;
                vt.GetMethod("OpenNewClient", F)!.Invoke(view, null); Pump(500);
                Set("txtClientName", "BUBBLE CO"); Set("txtClientTin", "006-896-371-000"); Set("txtClientAddress", "1 Main St");
                Set("txtContactPerson", "Juan Dela Cruz"); Set("txtContactNumber", "09171234567"); Set("txtEmail", "abcd");
                var save = vt.GetMethod("SaveClient", F, null, new[] { typeof(bool) }, null)!;
                bool ok = (bool)save.Invoke(view, new object[] { false })!;
                Pump(200);
                if (ok) bad.Add("a client with email 'abcd' was saved");
                if (!ValidationBubble.IsShowing || ValidationBubble.CurrentField != Box("txtEmail")) bad.Add("no bubble on the email box (field: " + ValidationBubble.CurrentField?.Name + ")");
                else if (!(ValidationBubble.CurrentMessage ?? "").Contains("'@'")) bad.Add("bubble does not mention '@': " + ValidationBubble.CurrentMessage);
                if (boxes.Boxes.Any(b => !b.StartsWith("[Bubble]"))) bad.Add("a modal pop-up appeared: " + string.Join(" / ", boxes.Boxes));
                if (!MissingInput.IsMarked(Box("txtEmail"))) bad.Add("the email box is not marked");

                Set("txtEmail", "billing@bubble.co"); Set("txtContactNumber", "12345"); Pump(100);
                ok = (bool)save.Invoke(view, new object[] { false })!; Pump(200);
                if (ok || ValidationBubble.CurrentField != Box("txtContactNumber")) bad.Add("bad contact number: no bubble on the contact number box");

                Set("txtContactNumber", "09171234567"); Set("txtClientTin", "12"); Pump(100);
                ok = (bool)save.Invoke(view, new object[] { false })!; Pump(200);
                if (ok || ValidationBubble.CurrentField != Box("txtClientTin")) bad.Add("bad TIN: no bubble on the TIN box");

                Set("txtClientTin", "006-896-371-000"); Pump(100);
                ok = (bool)save.Invoke(view, new object[] { false })!; Pump(200);
                if (!ok) bad.Add("a good client was refused: " + string.Join(" / ", boxes.Boxes));
            }
            finally { host.Close(); host.Dispose(); }
            return string.Join("; ", bad);
        });
    }
}
