using System.Reflection;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;

namespace TDMS.Verify;

/// <summary>
/// Dec 7: attachments belong to one document (trip report, statement, service invoice, collection receipt). The dispatch window's Documents tab
/// lists the whole chain read-only, grouped. Files picked before the first save wait in the panel and are attached right after it.
/// </summary>
public static partial class Checks
{
    private static bool IsInsideAttachments(Control c) { for (var p = c; p != null; p = p.Parent) if (p is AttachmentPanel) return true; return false; }
    private static int attachFileNo;
    private static string AttachTmp()
    {
        string p = Path.Combine(Path.GetTempPath(), $"tdms_att_{Environment.ProcessId}_{++attachFileNo}.txt");
        File.WriteAllText(p, $"attachment {attachFileNo} {Guid.NewGuid()}");
        return p;
    }
    private static Attachment AttachTo(string type, int id, string cat = "Other") => MJdatabase.AddAttachment(type, id, "ref" + id, AttachTmp(), cat);

    [Check]
    public static string Attach_TripReportFiles_NotOnAnotherReportNorTheDispatch()
    {
        Fresh(); MJdatabase.RunOneTimeMigrations();
        int d = Seed.Delivery(); int t1 = Seed.TripReport(d), t2 = Seed.TripReport(d);
        AttachTo("TripReport", t1);
        var bad = new List<string>();
        if (MJdatabase.GetAttachments("TripReport", t1).Count != 1) bad.Add("trip report 1 lost its file");
        if (MJdatabase.GetAttachments("TripReport", t2).Count != 0) bad.Add("the file shows on the other trip report of the same order");
        if (MJdatabase.GetAttachments("Dispatch", d).Count != 0) bad.Add("the file shows in the dispatch's own list");
        var groups = MJdatabase.GetDispatchDocumentFiles(d);
        if (groups.First(g => g.Group == "Trip report").Files.Count != 1) bad.Add("the order's Trip report group does not hold it");
        return string.Join("; ", bad);
    }

    [Check]
    public static string Attach_SoaInvoiceReceipt_EachListsOnlyOwnFiles()
    {
        Fresh(); MJdatabase.RunOneTimeMigrations();
        int s1 = Seed.Soa(), s2 = Seed.Soa();
        int i1 = Seed.Invoice(0, 100m, soaId: s1), i2 = Seed.Invoice(0, 100m, soaId: s2);
        int r1 = Seed.Receipt(i1, 100m, soaId: s1), r2 = Seed.Receipt(i2, 100m, soaId: s2);
        var a = AttachTo("Soa", s1, "Signed / received SOA"); var b = AttachTo("Invoice", i1, "Signed invoice"); var c = AttachTo("Receipt", r1, "Check / deposit slip / 2307");
        var bad = new List<string>();
        void Only(string type, int own, int other, Attachment mine)
        {
            var l = MJdatabase.GetAttachments(type, own);
            if (l.Count != 1 || l[0].Id != mine.Id) bad.Add($"{type}: own list is wrong ({l.Count})");
            if (MJdatabase.GetAttachments(type, other).Count != 0) bad.Add($"{type}: the other record shows the file");
        }
        Only("Soa", s1, s2, a); Only("Invoice", i1, i2, b); Only("Receipt", r1, r2, c);
        if (MJdatabase.GetAttachments("Soa", s1).Any(x => x.OwnerType != "Soa") || MJdatabase.GetAttachments("Invoice", i1).Any(x => x.OwnerType != "Invoice")) bad.Add("a file crossed from one document kind to another");
        if (!MJdatabase.AttachmentCategories.Contains("Signed / received SOA") || !MJdatabase.AttachmentCategories.Contains("Signed invoice") || !MJdatabase.AttachmentCategories.Contains("Check / deposit slip / 2307")) bad.Add("a default category is missing");
        return string.Join("; ", bad);
    }

    [Check]
    public static string Attach_PendingFiles_AttachedAfterFirstSave()
    {
        Fresh(); MJdatabase.RunOneTimeMigrations();
        int d = Seed.Delivery();
        return RunOnSta(() =>
        {
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var bad = new List<string>();
            using var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), Size = new Size(700, 500), Opacity = 0 };
            var panel = new AttachmentPanel("Signed invoice") { AllowPending = true, Dock = DockStyle.Fill };
            host.Controls.Add(panel); host.Show(); Pump(300);
            panel.SetOwner("Invoice", 0, "");
            var add = typeof(AttachmentPanel).GetMethod("AddPending", BindingFlags.Instance | BindingFlags.NonPublic)!;
            string f1 = AttachTmp(), f2 = AttachTmp();
            add.Invoke(panel, new object[] { new List<string> { f1, f2 }, "Signed invoice" }); Pump(200);
            if (panel.PendingCount != 2) bad.Add("the two picked files are not held (" + panel.PendingCount + ")");
            if (panel.Items.Count != 2) bad.Add("held files are not listed in the box");
            int soa = Seed.Soa(); int inv = Seed.Invoice(d, 100m, soaId: soa);
            if (MJdatabase.GetAttachments("Invoice", inv).Count != 0) bad.Add("files were attached before the save");
            int n = panel.AttachPending("Invoice", inv, "9999");
            if (n != 2) bad.Add("AttachPending attached " + n);
            if (MJdatabase.GetAttachments("Invoice", inv).Count != 2) bad.Add("the invoice has " + MJdatabase.GetAttachments("Invoice", inv).Count + " file(s) after the save");
            if (panel.PendingCount != 0) bad.Add("files still pending after the save");
            if (panel.AttachPending("Invoice", inv, "9999") != 0) bad.Add("a second call attached again");
            // a form cleared without saving forgets them
            panel.SetOwner("Invoice", 0, ""); add.Invoke(panel, new object[] { new List<string> { AttachTmp() }, "Other" });
            panel.ClearPending();
            if (panel.PendingCount != 0) bad.Add("ClearPending kept files");
            host.Close();
            return string.Join("; ", bad);
        });
    }

    [Check]
    public static string Attach_DocumentsTab_GroupsTheChainsFiles()
    {
        Fresh(); MJdatabase.RunOneTimeMigrations();
        int d = Seed.Delivery(); int t = Seed.TripReport(d);
        int s = Seed.Soa(); Seed.SoaItem(s, d);
        int i = Seed.Invoice(d, 100m, soaId: s); int r = Seed.Receipt(i, 100m, soaId: s);
        AttachTo("Dispatch", d); AttachTo("TripReport", t); AttachTo("TripReport", t); AttachTo("Soa", s); AttachTo("Invoice", i); AttachTo("Receipt", r);
        var bad = new List<string>();
        var g = MJdatabase.GetDispatchDocumentFiles(d).ToDictionary(x => x.Group, x => x.Files.Count);
        var want = new Dictionary<string, int> { ["Dispatch"] = 1, ["Trip report"] = 2, ["Statement of Account"] = 1, ["Service invoice"] = 1, ["Collection receipt"] = 1 };
        foreach (var kv in want) if (!g.TryGetValue(kv.Key, out var c) || c != kv.Value) bad.Add($"{kv.Key}: {(g.TryGetValue(kv.Key, out var cc) ? cc : -1)} (want {kv.Value})");
        var del = MJdatabase.GetDeliveryById(d)!;
        string shown = RunOnSta(() =>
        {
            var form = ShowForAndGet(p => DispatchDetailsDialog.ShowFor(p, del));
            try
            {
                Pump(800);
                form.GetType().GetMethod("ShowTab", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(form, new object[] { "Documents" }); Pump(400);
                var texts = new List<string>(); CollectTexts(form, texts);
                var b2 = new List<string>();
                foreach (var kv in want) if (!texts.Contains($"{kv.Key}  ({kv.Value})")) b2.Add($"header '{kv.Key}  ({kv.Value})' missing");
                if (!texts.Contains("Documents  6")) b2.Add("tab badge is not the 6 files: " + string.Join("|", texts.Where(x => x.StartsWith("Documents"))));
                var rows = Descend(form).OfType<Control>().Count(c => c.Name == "rowDocFile");
                if (rows != 6) b2.Add("file rows: " + rows);
                return string.Join("; ", b2);
            }
            finally { form.Close(); }
        });
        if (shown.Length > 0) bad.Add(shown);
        return string.Join("; ", bad);
    }

    [Check]
    public static string Attach_Migration_MovesUnambiguousFilesOnce_SafeTwice()
    {
        Fresh(); MJdatabase.RunOneTimeMigrations();
        int one = Seed.Delivery(), two = Seed.Delivery(), none = Seed.Delivery();
        int t1 = Seed.TripReport(one); Seed.TripReport(two); int t2b = Seed.TripReport(two);
        AttachTo("Dispatch", one); AttachTo("Dispatch", two); AttachTo("Dispatch", none);
        var bad = new List<string>();
        int moved = MJdatabase.EnsureTripReportAttachments();
        if (moved != 1) bad.Add("moved " + moved + " (want 1)");
        if (MJdatabase.GetAttachments("TripReport", t1).Count != 1 || MJdatabase.GetAttachments("Dispatch", one).Count != 0) bad.Add("the single-report file did not move");
        if (MJdatabase.GetAttachments("Dispatch", two).Count != 1 || MJdatabase.GetAttachments("TripReport", t2b).Count != 0) bad.Add("an ambiguous file moved (two reports)");
        if (MJdatabase.GetAttachments("Dispatch", none).Count != 1) bad.Add("a file with no trip report moved");
        if (MJdatabase.EnsureTripReportAttachments() != 0) bad.Add("the second run moved something");
        if (MJdatabase.GetAttachments("TripReport", t1).Count != 1) bad.Add("the second run changed the moved file");
        if (Long("SELECT COUNT(*) FROM AuditTrail WHERE TableName = 'Attachments' AND ReasonOrNotes LIKE 'File moved from the dispatch%'") < 1) bad.Add("the move is not logged");
        return string.Join("; ", bad);
    }
}
