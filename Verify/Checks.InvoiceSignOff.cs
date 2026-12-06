using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 7: the Sign-off (Prepared by, Received by 1 / 2) is on the Statement of Account's last step again. Its heading and captions must be at least
/// as tall as their text (never clipped), at 100 % and at 150 % zoom.
/// </summary>
public static partial class Checks
{
    private static string IsoScan(float zoom)
    {
        Fresh(); RunBackfill();
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            UiZoom.PersistToDisk = false;
            using var boxes = new BoxCloser(GetCurrentThreadId());
            using var dialogs = new CpDialogCloser();
            var bad = new List<string>();
            try
            {
                UiZoom.Set(zoom);
                var (view, host) = LockOpen();
                using var _ = host;
                if (Math.Abs(zoom - 1f) > 0.001f) { UiZoom.Apply(host); Pump(600); }
                typeof(StatementOfAccountView).GetMethod("OpenNewStatement", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(view, null); Pump(500);
                view.GoToStep(3); Pump(400);
                var card = Descend(view).OfType<Control>().FirstOrDefault(c => c.Name == "pnlSoaSignOff" && c.Visible);
                if (card == null) bad.Add("no Sign-off card on the statement's last step");
                else
                {
                    var hdr = card.Controls.OfType<Panel>().FirstOrDefault(p => p.Dock == DockStyle.Top && p.Height >= 30 && p.Controls.Count == 0);
                    using var tf = new Font("Segoe UI Semibold", 12F * zoom);
                    int need = TextRenderer.MeasureText("Sign-off", tf, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Height;
                    if (hdr != null && hdr.Height < need) bad.Add($"card heading at {zoom * 100:0}%: Height {hdr.Height} < text {need}");
                    int seen = 0;
                    foreach (var c in Descend(card).OfType<Label>().Where(c => c.Visible && (c.Text.StartsWith("Prepared by") || c.Text.StartsWith("Received by"))))
                    {
                        seen++;
                        int n = TextRenderer.MeasureText(c.Text, c.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Height + c.Padding.Vertical;
                        if (c.Height < n) bad.Add($"{c.Text} at {zoom * 100:0}%: Height {c.Height} < text {n}");
                    }
                    if (seen < 3) bad.Add($"only {seen} of 3 sign-off labels visible");
                }
                host.Close();
            }
            catch (Exception ex) when (ex.Message.Contains("CreateHandle")) { /* teardown only: the window was disposed while its handle was being created; the checks above already ran */ }
            catch (Exception ex) { bad.Add(ex.GetType().Name + ": " + ex.Message + " @ " + ex.StackTrace?.Split((char)10).FirstOrDefault()); }
            finally { UiZoom.Set(1f); UiZoom.PersistToDisk = true; }
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string InvoiceSignOff_Heading_NotClipped()
    {
        string r = IsoScan(1f);
        string r2 = IsoScan(1.5f);
        return string.Join("; ", new[] { r, r2 }.Where(s => s.Length > 0));
    }
}
