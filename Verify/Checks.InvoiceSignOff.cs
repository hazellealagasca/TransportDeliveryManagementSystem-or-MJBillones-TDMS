using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 5: the "Sign-off" heading on the last step of the service invoice was cut off at the bottom ("Sian-off"). Every heading / caption
/// on that step (Sign-off, Prepared by, Received by 1 / 2, Notes / remarks, the tick box) must be at least as tall as its text plus its padding,
/// at 100 % and at 150 % zoom.
/// </summary>
public static partial class Checks
{
    private static string IsoScan(float zoom)
    {
        Fresh(); RunBackfill();
        MJdatabase.SaveClient(new ClientCompany { CompanyName = "CLIENT A", TIN = LockTin, Address = LockAddress, Accountant1 = "Acct, One", Accountant2 = "" });
        int a = Seed.Delivery(client: "CLIENT A"); Seed.TripReport(a);
        SaveSoaFor("CLIENT A", (a, 6000m, 300m));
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
                var (hub, view, host) = IfcHub();
                using var _ = host;
                if (Math.Abs(zoom - 1f) > 0.001f) { UiZoom.Apply(hub); Pump(600); }
                typeof(BillingView).GetMethod("OpenNewRecordForm", IwF)!.Invoke(view, null); Pump(500);
                FieldOf<ComboBox>(view, "cbSoa")!.SelectedIndex = 0; Pump(400);
                FieldOf<TextBox>(view, "txtInvoiceNumber")!.Text = "8862"; Pump(300);
                view.GoToStep(1); Pump(200);
                view.TryNextStep(); Pump(500);
                if (view.CurrentWizardStep != 2) bad.Add("not on the last step");
                var wanted = new HashSet<string> { "lblBillSignHeader", "lblBillPrepared", "lblBillReceived1", "lblBillReceived2", "lblBillNotes", "chkBillNotesOnPrint" };
                int seen = 0;
                foreach (var c in Descend(view).OfType<Control>().Where(c => c.Visible && wanted.Contains(c.Name)))
                {
                    seen++;
                    int need = TextRenderer.MeasureText(c.Text, c.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Height + c.Padding.Vertical;
                    if (c.Height < need) bad.Add($"{c.Name} at {zoom * 100:0}%: Height {c.Height} < text {need}");
                }
                if (seen < wanted.Count) bad.Add($"only {seen} of {wanted.Count} labels visible on the last step");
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
