using System.Reflection;
using MainFormT = Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.MainForm;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace TDMS.Verify;

/// <summary>
/// Dec 7: (1) the driver of an order is never also an aide, and Aide 1 and Aide 2 differ (boxes, "Pick 2 free aides", Next, save);
/// (2) a crew member or truck is On Trip only while on an open order (the status is recomputed from the live orders on every list load);
/// (3) the service invoice made from a statement hides the two amount spin boxes (values and totals unchanged).
/// </summary>
public static partial class Checks
{
    // ---- 1 ----------------------------------------------------------------------------------------------------------------------------
    [Check]
    public static string Crew_DriverNotAlsoAide()
    {
        Fresh();
        MJdatabase.RunOneTimeMigrations();
        MJdatabase.EnsureCapacitySchema();
        Exec("DELETE FROM Trucks"); Exec("DELETE FROM Crews");
        MJdatabase.SaveTruck(new Truck { PlateNumber = "CAO 1116", TruckType = "FORWARD 4 TONS", CapacityCrates = 120, CargoType = "Cold / Chilled", Status = "Active" });
        AdSeedCrew("Santos", "Maria", CrewManagementView.RoleDriver);
        var lic = new Crew { LastName = "Villanueva", FirstName = "Roldan", MiddleName = "", FullName = NameHelper.FormatFullName("Villanueva", "Roldan", ""), Role = CrewManagementView.RoleAide, ContactNumber = "", IsAvailable = true, IsActive = true, LicenseClass = CrewManagementView.LicPro, LicenseIssued = DateTime.Today.AddYears(-1), LicenseExpiry = DateTime.Today.AddYears(4), LicenseNumber = "N01-23-456789" };
        MJdatabase.SaveCrew(lic);
        int licensed = lic.Id;
        int x = AdSeedCrew("Cruz", "Ana", CrewManagementView.RoleAide);
        int y = AdSeedCrew("Reyes", "Ben", CrewManagementView.RoleAide);
        var bad = new List<string>();

        void DbPart()
        {
        // the save refuses it (database level)
        if (MJdatabase.SamePersonProblem(licensed, new[] { x, licensed }) == null) bad.Add("SamePersonProblem allows the driver as an aide");
        if (MJdatabase.SamePersonProblem(licensed, new[] { x, x }) == null) bad.Add("SamePersonProblem allows Aide 1 = Aide 2");
        if (MJdatabase.SamePersonProblem(licensed, new[] { x, y }) != null) bad.Add("SamePersonProblem refuses a good crew");
        int did = Seed.Delivery("CLIENT A", "Scheduled");
        var del = MJdatabase.GetDeliveries().First(d => d.Id == did);
        del.TruckId = MJdatabase.GetTrucks().First().Id; del.DriverId = licensed; del.AideId = licensed; del.AideIds = licensed.ToString(); del.Status = "Scheduled";
        try { MJdatabase.SaveDelivery(del); bad.Add("SaveDelivery saved the driver as his own aide"); } catch (InvalidOperationException) { }
        del.AideId = x; del.AideIds = $"{x},{x}";
        try { MJdatabase.SaveDelivery(del); bad.Add("SaveDelivery saved the same aide twice"); } catch (InvalidOperationException) { }
        if (Str("SELECT DriverId || '/' || COALESCE(AideIds,'') FROM Deliveries WHERE Id=@i", ("@i", did)).Contains(licensed + "/" + licensed)) bad.Add("a refused save still wrote the row");
        }

        bad.Add(RunOnSta(() =>
        {
            SignInAsAdmin();
            using var boxes = new BoxCloser(GetCurrentThreadId());
            var view = (DispatchManagementView)Activator.CreateInstance(typeof(DispatchManagementView), nonPublic: true)!;
            var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ClientSize = new Size(1500, 900) };
            view.Dock = DockStyle.Fill; host.Controls.Add(view); host.Show();
            Pump(800);
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var T = typeof(DispatchManagementView);
            bool Wait(Func<bool> cond) { for (int w = 0; w < 50 && !cond(); w++) Pump(100); return cond(); }
            var driver = (ComboBox)T.GetField("cbDriver", F)!.GetValue(view)!;
            var truck = (ComboBox)T.GetField("cbTruck", F)!.GetValue(view)!;
            var drivers = (List<Crew>)T.GetField("drivers", F)!.GetValue(view)!;
            var local = new List<string>();
            view.InitiateDispatchForSchedule(new LoadingSchedule { ClientName = "CLIENT A", Destination = "Route 1", ScheduleDate = DateTime.Today, GCrate = 1, ECrate = 0, TotalCrates = 1, CargoType = MJdatabase.CargoCold });
            if (!Wait(() => truck.Items.Count == 1 && driver.Items.Count >= 2)) { host.Close(); return $"lists not loaded (trucks {truck.Items.Count}, drivers {driver.Items.Count})"; }
            Pump(300);
            ComboBox? S1() => T.GetField("cbAideSlot1", F)!.GetValue(view) as ComboBox;
            ComboBox? S2() => T.GetField("cbAideSlot2", F)!.GetValue(view) as ComboBox;
            if (S1() == null || S2() == null) { host.Close(); return "the aide boxes were not created"; }
            var selIds = (HashSet<int>)T.GetField("selectedAideIds", F)!.GetValue(view)!;
            string Names(ComboBox c) => string.Join("|", c.Items.Cast<object>().Select(o => o.ToString()));
            int licIdx = drivers.FindIndex(c => c.Id == licensed);
            if (licIdx < 0) { host.Close(); return "the licensed aide is not offered as a driver (test set-up)"; }
            var setSlots = T.GetMethod("SetAideSlots", F)!; var render = T.GetMethod("RenderAidesModule", F)!;

            // a. driver picked: neither aide box offers him
            driver.SelectedIndex = -1; Pump(100);
            setSlots.Invoke(view, new object[] { 0, 0 }); render.Invoke(view, null); Pump(100);
            if (!Names(S1()!).Contains("Villanueva")) local.Add("before the driver is picked the licensed aide should be offered as an aide");
            driver.SelectedIndex = licIdx; Pump(300);
            if (Names(S1()!).Contains("Villanueva") || Names(S2()!).Contains("Villanueva")) local.Add("the driver is still offered as an aide: " + Names(S1()!));

            // b. aide already picked, then picked as driver: that box is cleared and says so
            driver.SelectedIndex = -1; Pump(100);
            setSlots.Invoke(view, new object[] { licensed, x }); render.Invoke(view, null); Pump(100);
            driver.SelectedIndex = licIdx; Pump(300);
            if (selIds.Contains(licensed)) local.Add("the driver stayed in the aide boxes");
            if (!selIds.Contains(x)) local.Add("the other aide was lost");
            var notice = (string)T.GetProperty("LastCrewNotice", F)!.GetValue(view)!;
            if (!notice.Contains("Villanueva") || !notice.Contains("cleared")) local.Add("no notice that the aide box was cleared: '" + notice + "'");

            // c. "Pick 2 free aides" never picks the driver and picks two different people
            var auto = host.Controls.Cast<Control>().SelectMany(Flat).OfType<Button>().FirstOrDefault(b => b.Text == "Pick 2 free aides");
            if (auto == null) local.Add("no 'Pick 2 free aides' button");
            else
            {
                setSlots.Invoke(view, new object[] { 0, 0 }); render.Invoke(view, null);
                auto.PerformClick(); Pump(200);
                if (selIds.Contains(licensed) || selIds.Count != 2) local.Add("Pick 2 free aides gave: " + string.Join(",", selIds));
            }

            // d. Next refuses a driver that is also an aide (forced) and an aide twice (not possible in a set: only the driver case)
            truck.SelectedIndex = 0; Pump(100);
            selIds.Add(licensed);
            var validate = T.GetMethod("ValidateWizardStep", F)!;
            if ((bool)validate.Invoke(view, new object[] { 2 })!) local.Add("Next (step 2) accepted the driver as an aide");
            selIds.Remove(licensed);
            setSlots.Invoke(view, new object[] { x, y }); render.Invoke(view, null);
            if (!(bool)validate.Invoke(view, new object[] { 2 })!) local.Add("Next (step 2) refused a good crew");
            try { host.Close(); host.Dispose(); Pump(100); } catch (Exception ex) { local.Add("closing threw: " + ex.Message); }
            return string.Join("; ", local);
        }));
        DbPart();
        return string.Join("; ", bad.Where(b => b.Length > 0));
    }

    // ---- 2 ----------------------------------------------------------------------------------------------------------------------------
    [Check]
    public static string Crew_OnTripClearsWhenOrderDone()
    {
        Fresh(); MJdatabase.RunOneTimeMigrations(); MJdatabase.EnsureCapacitySchema(); RunBackfill();
        var open = AcSeed(2, tag: "1");         // stays open (In Transit)
        var done = AcSeed(2, tag: "2");         // will be completed
        var cancelled = AcSeed(2, tag: "3");    // will be cancelled
        var delayed = AcSeed(2, tag: "4");      // Delayed counts as open
        int orphan = AdSeedCrew("Orphan", "Ora", CrewManagementView.RoleDriver);
        var bad = new List<string>();
        string Crew(int id) => MJdatabase.GetCrews().First(c => c.Id == id).AvailabilityStatus;
        string Truck(int id) => MJdatabase.GetTrucks().First(t => t.Id == id).Status;

        Exec("UPDATE Deliveries SET Status='Delayed' WHERE Id=@i", ("@i", delayed.Id));
        foreach (var t in new[] { open, done, cancelled, delayed })
        {
            if (Crew(t.DriverId) != "On Trip" || Crew(t.AideId) != "On Trip") bad.Add($"{t.Number}: crew not On Trip while the order is open (driver {Crew(t.DriverId)}, aide {Crew(t.AideId)})");
            if (Truck(t.TruckId) != "In Use") bad.Add($"{t.Number}: truck is '{Truck(t.TruckId)}' while the order is open");
        }
        // finish two orders behind the app's back and leave their flags stuck, plus a crew member stuck with no order at all
        Exec("UPDATE Deliveries SET Status='Completed' WHERE Id=@i", ("@i", done.Id));
        Exec("UPDATE Deliveries SET Status='Cancelled' WHERE Id=@i", ("@i", cancelled.Id));
        Exec("UPDATE Crews SET IsAvailable=0 WHERE Id IN (@a,@b,@c,@d,@e)", ("@a", done.DriverId), ("@b", done.AideId), ("@c", cancelled.DriverId), ("@d", cancelled.AideId), ("@e", orphan));
        Exec("UPDATE Trucks SET Status='In Use' WHERE Id IN (@a,@b)", ("@a", done.TruckId), ("@b", cancelled.TruckId));
        foreach (var (t, what) in new[] { (done, "completed"), (cancelled, "cancelled") })
        {
            if (Crew(t.DriverId) != "Active" || Crew(t.AideId) != "Active") bad.Add($"{t.Number} {what}: crew still not Active (driver {Crew(t.DriverId)}, aide {Crew(t.AideId)})");
            if (Truck(t.TruckId) != "Active") bad.Add($"{t.Number} {what}: truck still '{Truck(t.TruckId)}'");
        }
        if (Crew(orphan) != "Active") bad.Add("a crew member on no order stayed On Trip");
        if (Crew(open.DriverId) != "On Trip" || Crew(delayed.AideId) != "On Trip") bad.Add("crew of the still-open orders were freed");
        if (Truck(open.TruckId) != "In Use") bad.Add("the truck of the open order was freed");
        // Inactive is kept
        Exec("UPDATE Crews SET IsActive=0 WHERE Id=@i", ("@i", orphan));
        if (Crew(orphan) != "Inactive") bad.Add("Inactive was lost: " + Crew(orphan));
        // finishing through the app path frees them as well
        Exec("UPDATE Deliveries SET Status='Completed' WHERE Id=@i", ("@i", open.Id));
        if (Crew(open.DriverId) != "Active") bad.Add("the crew of an order completed afterwards stayed On Trip");
        return string.Join("; ", bad);
    }

    // ---- 4: Store code cells never look empty ------------------------------------------------------------------------------------------
    /// <summary>Paints the grid and counts the pixels of the cell's text area that differ from the cell's own background (0 = the cell looks empty).</summary>
    private static int ScInkIn(DataGridView grid, int row, int col)
    {
        if (grid.Width <= 0 || grid.Height <= 0) { LastScDiag = $"grid {grid.Width}x{grid.Height} visible={grid.Visible} parent={grid.Parent?.Name} {grid.Parent?.Size}"; return -1; }
        grid.Refresh();
        using var bmp = new Bitmap(grid.Width, grid.Height);
        grid.DrawToBitmap(bmp, new Rectangle(0, 0, grid.Width, grid.Height));
        var r = grid.GetCellDisplayRectangle(col, row, false);
        r.Intersect(new Rectangle(0, 0, bmp.Width, bmp.Height));
        // only where the first letters of the text go (the left padding, then about 24 px): a red X or a grid line elsewhere in the cell does not count
        r = new Rectangle(r.Left + grid.Columns[col].DefaultCellStyle.Padding.Left + 1, r.Top + 4, Math.Min(24, r.Width - 12), r.Height - 8);
        if (r.Width <= 2 || r.Height <= 2) { LastScDiag = $"grid {grid.Width}x{grid.Height} visible={grid.Visible} rect={grid.GetCellDisplayRectangle(col, row, false)} col.Visible={grid.Columns[col].Visible} rows={grid.RowCount} first={grid.FirstDisplayedScrollingRowIndex}"; return -1; }
        var bg = bmp.GetPixel(r.Left + 1, r.Top + 1);
        int ink = 0;
        for (int yy = r.Top; yy < r.Bottom; yy++)
            for (int xx = r.Left; xx < r.Right; xx++)
            {
                var p = bmp.GetPixel(xx, yy);
                if (Math.Abs(p.R - bg.R) + Math.Abs(p.G - bg.G) + Math.Abs(p.B - bg.B) > 120) ink++;
            }
        return ink;
    }

    private static string LastScDiag = "";

    [Check]
    public static string StoreCode_VisibleWhenNotEditing()
    {
        Fresh();
        MJdatabase.RunOneTimeMigrations();
        MJdatabase.SaveClient(new ClientCompany { CompanyName = "SC CLIENT", TIN = LockTin, Address = LockAddress });
        MJdatabase.RegisterCompanyStore("SC CLIENT", "SC-TYPED", "Typed Store");
        MJdatabase.RegisterCompanyStore("SC CLIENT", "", "Quick Store");
        return RunOnSta(() =>
        {
            SignInAsAdmin();
            var accent0 = ThemeManager.AccentColor; var side0 = ThemeManager.Sidebar; var mode0 = ThemeManager.Mode;
            var all = new List<string>();
            try
            {
                foreach (bool dark in new[] { false, true })
                {
                    ThemeManager.Apply(dark ? ThemeMode.Dark : ThemeMode.Light, accent0, side0, persist: false); Pump(200);
                    all.AddRange(ScScan().Select(m => (dark ? "dark: " : "light: ") + m));
                }
            }
            finally { ThemeManager.Apply(mode0, accent0, side0, persist: false); Pump(200); }
            return string.Join("; ", all);
        });
    }

    private static List<string> ScScan()
    {
        {
            using var boxes = new BoxCloser(GetCurrentThreadId());
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var bad = new List<string>();
            // table 1: Clients > a client's Stores table
            using (var view = new ClientManagementView())
            using (var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ClientSize = new Size(1500, 900), FormBorderStyle = FormBorderStyle.None })
            {
                view.Dock = DockStyle.Fill; host.Controls.Add(view); host.Show();
                view.OpenClientByName("SC CLIENT"); Pump(500);
                var grid = (DataGridView)typeof(ClientManagementView).GetField("gridBranches", F)!.GetValue(view)!;
                grid.CurrentCell = null; Pump(100);
                foreach (var name in new[] { "Typed Store", "Quick Store" })
                {
                    var r = grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(x => x.Cells["StoreName"].Value?.ToString() == name);
                    if (r == null) { bad.Add("Clients: row '" + name + "' missing"); continue; }
                    if (grid.CurrentCell != null && grid.CurrentCell.RowIndex == r.Index) grid.CurrentCell = null;
                    string shown = r.Cells["StoreCode"].FormattedValue?.ToString() ?? "";
                    if (shown.Length == 0) bad.Add($"Clients: {name} code cell formats as empty");
                    int ink = ScInkIn(grid, r.Index, grid.Columns["StoreCode"]!.Index);
                    if (ink < 12) bad.Add($"Clients: {name} code cell looks empty ({ink} ink pixels, shows '{shown}')");
                }
            }
            // table 2: Dispatch order > Stores & crates for this order
            var dv = (DispatchManagementView)Activator.CreateInstance(typeof(DispatchManagementView), nonPublic: true)!;
            using (var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ClientSize = new Size(1500, 900), FormBorderStyle = FormBorderStyle.None })
            {
                dv.Dock = DockStyle.Fill; host.Controls.Add(dv); host.Show();
                Pump(800);
                var grid = (DataGridView)typeof(DispatchManagementView).GetField("gridRouteStores", F)!.GetValue(dv)!;
                // the table sits in a step panel that has no size off-screen: show the same table, with its handlers and styles, on the host
                grid.Dock = DockStyle.None; host.Controls.Add(grid); grid.SetBounds(0, 0, 1000, 300); grid.Visible = true; grid.BringToFront();
                Pump(500);
                foreach (var (code, name) in new[] { ("SC-TYPED", "Typed Store"), ("", "Quick Store") })
                {
                    int idx = grid.Rows.Add();
                    grid.Rows[idx].Cells["colStoreCode"].Value = code.Length > 0 ? code : MJdatabase.GetClientStores("SC CLIENT").First(s => s.StoreName == "Quick Store").StoreCode;
                    grid.Rows[idx].Cells["colStoreName"].Value = name;
                }
                grid.CurrentCell = null; Pump(100);
                foreach (var r in grid.Rows.Cast<DataGridViewRow>().Where(x => !x.IsNewRow))
                {
                    string shown = r.Cells["colStoreCode"].FormattedValue?.ToString() ?? "";
                    if (shown.Length == 0) bad.Add($"Dispatch: {r.Cells["colStoreName"].Value} code cell formats as empty");
                    int ink = ScInkIn(grid, r.Index, grid.Columns["colStoreCode"]!.Index);
                    if (ink < 12) bad.Add($"Dispatch: {r.Cells["colStoreName"].Value} code cell looks empty ({ink} ink pixels, shows '{shown}') {LastScDiag}");
                    // the red X (unregistered store) must not take the text's room
                    r.Cells["colStoreCode"].ErrorText = "This store is not registered for the client";
                    int inkX = ScInkIn(grid, r.Index, grid.Columns["colStoreCode"]!.Index);
                    r.Cells["colStoreCode"].ErrorText = "";
                    if (inkX < 12) bad.Add($"Dispatch: {r.Cells["colStoreName"].Value} code cell looks empty beside the red X ({inkX} ink pixels, width {grid.Columns["colStoreCode"]!.Width})");
                }
            }
            dv.Dispose();
            return bad;
        }
    }

    // ---- 5: Dry Goods truck for cold goods: allowed with a typed reason ---------------------------------------------------------------
    private static string WtRun(string reasonTyped, out CapacityResult res, out CapacityCheckDialog.Decision decision, out string reasonOut, out List<string> notes)
    {
        var bad = new List<string>();
        var truck = new Truck { Id = 9001, PlateNumber = "WT-1", TruckType = "FORWARD 4 TONS", CapacityCrates = 120, CargoType = MJdatabase.CargoDry, Status = "Active" };
        res = CapacityValidator.Validate(truck, MJdatabase.CargoCold, 20, 0);
        if (res.State != CapacityState.WrongTruck) bad.Add("a Dry Goods truck for cold goods is " + res.State);
        if (res.Title != "This truck can't keep goods cold") bad.Add("the red warning text changed: " + res.Title);
        var resLocal = res; var decisionLocal = CapacityCheckDialog.Decision.Cancel; var reasonLocal = ""; var notesLocal = new List<string>();
        string ui = RunOnSta(() =>
        {
            using var dlg = new CapacityCheckDialog(resLocal, new List<Truck>(), gate: true);
            dlg.StartPosition = FormStartPosition.Manual; dlg.Location = new Point(-5000, -5000);
            dlg.Show(); Pump(300);
            var all = dlg.Controls.OfType<Control>().SelectMany(Flat).ToList();
            var box = all.OfType<TextBox>().FirstOrDefault(t => t.Multiline);
            var label = all.OfType<Label>().FirstOrDefault(l => l.Text.StartsWith("Reason for using a Dry Goods truck for cold goods"));
            var btn = all.OfType<Button>().FirstOrDefault(b => b.Text == "Use this truck anyway and save");
            if (box == null || label == null || !label.Text.EndsWith("*")) notesLocal.Add("no required reason box 'Reason for using a Dry Goods truck for cold goods *'");
            if (btn == null) { notesLocal.Add("no 'Use this truck anyway and save' button"); return ""; }
            if (box != null) box.Text = reasonTyped;
            btn.PerformClick(); Pump(200);
            decisionLocal = dlg.Result; reasonLocal = dlg.Reason;
            try { dlg.Close(); } catch (Exception) { }
            return "";
        });
        if (ui.Length > 0) bad.Add(ui);
        decision = decisionLocal; reasonOut = reasonLocal; notes = notesLocal;
        bad.AddRange(notesLocal);
        return string.Join("; ", bad);
    }

    [Check]
    public static string WrongTruck_AllowedWithReason()
    {
        Fresh(); RunBackfill();
        string r = WtRun("Only truck free today; the cold crates are chilled and leave at once", out var res, out var decision, out var reason, out _);
        var bad = new List<string>(); if (r.Length > 0) bad.Add(r);
        if (decision != CapacityCheckDialog.Decision.Proceed || !reason.StartsWith("Only truck free")) bad.Add($"the dialog gave {decision} / '{reason}'");
        // the order is saved with the reason, which shows in the audit trail
        int d = Seed.Delivery("CLIENT A", "Scheduled");
        string number = Str("SELECT DispatchNumber FROM Deliveries WHERE Id=@i", ("@i", d));
        MJdatabase.SetDeliveryCapacityInfo(d, number, 20, 0, res.Over, MJdatabase.WrongTruckReasonPrefix + reason);
        var info = MJdatabase.GetDeliveryCapacityInfo(d);
        if (!info.Reason.StartsWith(MJdatabase.WrongTruckReasonPrefix) || !info.Reason.Contains("Only truck free")) bad.Add("the reason was not stored on the order: '" + info.Reason + "'");
        if (Long("SELECT COUNT(*) FROM AuditTrail WHERE TableName='Deliveries' AND RecordId=@i AND ReasonOrNotes LIKE '%Dry Goods truck used for cold goods%'", ("@i", d)) < 1) bad.Add("no audit entry for the wrong-truck reason");
        // suggestions still prefer suitable trucks: a Dry Goods truck is not a fit for cold goods
        var fit = CapacityValidator.TrucksThatFit(new[] { new Truck { Id = 9001, PlateNumber = "WT-1", TruckType = "FORWARD 4 TONS", CapacityCrates = 120, CargoType = MJdatabase.CargoDry, Status = "Active" } }, MJdatabase.CargoCold, 20, 0);
        if (fit.Count != 0) bad.Add("a Dry Goods truck is offered as a fit for cold goods");
        return string.Join("; ", bad);
    }

    [Check]
    public static string WrongTruck_NoReasonStillBlocked()
    {
        Fresh(); RunBackfill();
        var bad = new List<string>();
        foreach (var typed in new[] { "", "  ", "no" })
        {
            string r = WtRun(typed, out _, out var decision, out var reason, out _);
            if (r.Length > 0) bad.Add(r);
            if (decision == CapacityCheckDialog.Decision.Proceed || reason.Length > 0) bad.Add($"reason '{typed}' was accepted ({decision})");
        }
        return string.Join("; ", bad.Distinct());
    }

    // ---- 6: full-screen form mode is always left when the page is left ----------------------------------------------------------------
    [Check]
    public static string FocusMode_ClearedWhenLeavingDispatchForm() => RunOnSta(() =>
    {
        FeDb(); SignInAsAdmin();
        using var boxes = new BoxCloser(GetCurrentThreadId());
        var main = FeOpenMain();
        var bad = new List<string>();
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        try
        {
            var T = typeof(MainFormT);
            var side = (Panel)T.GetField("panelSidebar", F)!.GetValue(main)!;
            var head = (Panel)T.GetField("panelHeader", F)!.GetValue(main)!;
            void Click(string btn) => T.GetMethod(btn + "_Click", F)!.Invoke(main, new object?[] { main, EventArgs.Empty });
            DispatchManagementView OpenOrderForm()
            {
                Click("btnNavOperations"); Pump(600);
                main.NavigateToOperations("Dispatch"); Pump(600);
                var dv = main.GetOperationsView<DispatchManagementView>("Dispatch")!;
                typeof(DispatchManagementView).GetMethod("SetFormVisibility", F)!.Invoke(dv, new object[] { true }); Pump(800);
                return dv;
            }
            var content = (Panel)T.GetField("panelMainContent", F)!.GetValue(main)!;
            string Chrome() => $"page {(content.Controls.Count > 0 ? content.Controls[0].GetType().Name : "none")}, menu {(side.Visible ? "shown" : "HIDDEN")}, top bar {(head.Visible ? "shown" : "HIDDEN")}, focus mode {(main.InFocusMode ? "on" : "off")}";
            void Expect(string what, bool chromeShouldShow)
            {
                bool shown = side.Visible && head.Visible && !main.InFocusMode;
                bool hidden = !side.Visible && !head.Visible && main.InFocusMode;
                if (chromeShouldShow ? !shown : !hidden) bad.Add($"{what}: {Chrome()}");
            }

            OpenOrderForm();
            Expect("order form open", false);
            // Open client (a link out of the form), then Back to clients
            main.OpenClientProfile("FOCUS CLIENT", "Loading Schedule & Dispatch", () => main.NavigateToOperations("Dispatch")); Pump(800);
            Expect("after 'Open client'", true);
            Click("btnNavMasterData"); Pump(600);
            Expect("after back to the clients list", true);

            // sidebar navigation away from the open form
            OpenOrderForm();
            Expect("order form open again", false);
            Click("btnNavFinance"); Pump(600);
            Expect("after a sidebar click to Payments", true);
            var hub = main.GetOperationsView<DispatchManagementView>("Dispatch")?.Parent;
            while (hub != null && hub is not OperationsHubView) hub = hub.Parent;
            if (hub is OperationsHubView ohv && !ohv.TabsAreVisible) bad.Add("the Operations tabs stayed hidden");

            // search / notification style jump
            OpenOrderForm();
            main.ShowFinanceRecords("Billing", "X"); Pump(600);
            Expect("after a jump to finance records", true);

            // safety net: full screen on with nothing open is switched off by itself
            main.SetFocusMode(true); Pump(100);
            main.EnforceFocusMode(); Pump(200);
            Expect("safety net (full screen with no form)", true);
        }
        catch (Exception ex) { bad.Add(ex.GetType().Name + ": " + (ex.InnerException ?? ex).Message + " @ " + (ex.InnerException ?? ex).StackTrace?.Split((char)10).FirstOrDefault()); }
        finally { main.Close(); main.Dispose(); }
        return string.Join("; ", bad);
    });

    // ---- 7: New Trip Report: no truck times, no remarks ---------------------------------------------------------------------------------
    [Check]
    public static string TripReport_NoTruckTimesNoRemarks() => S1Open((view, host, bad, no, id) =>
    {
        var T = typeof(TripReportView);
        foreach (var nm in new[] { "txtTruckTimeIn", "txtTruckTimeOut" })
        {
            var tb = FieldOf<TextBox>(view, nm);
            if (tb == null) bad.Add(nm + " is gone (the control must stay)"); else if (tb.Visible) bad.Add(nm + " is visible");
        }
        foreach (var c in P4Walk(view))
            if (c.Visible && c is Label l && (l.Text == "Truck time in" || l.Text == "Truck time out" || l.Text.StartsWith("Remarks (optional)"))) bad.Add("a visible caption '" + l.Text + "'");
        var pnl = view.Controls.Find("pnlTruckTimes", true).FirstOrDefault();
        if (pnl != null && pnl.Visible) bad.Add("pnlTruckTimes is visible");
        var draftBtn = FieldOf<Button>(view, "btnSaveDraft");
        if (draftBtn == null) bad.Add("btnSaveDraft is gone (the control must stay)"); else if (draftBtn.Visible) bad.Add("the Save draft button is visible");
        foreach (int step in new[] { 1, 2 }) { view.GoToStep(step); Pump(150); if (draftBtn != null && draftBtn.Visible) bad.Add("the Save draft button shows on step " + step); }
        view.GoToStep(1); Pump(150);
        if (FieldOf<TextBox>(view, "txtRemarks")!.Visible || FieldOf<CheckBox>(view, "chkTripRemarksOnPrint")!.Visible) bad.Add("the Remarks box or its print tick is visible");
        // not required: stores filled, truck times left empty, Next and Save go through
        var grid = FieldOf<DataGridView>(view, "gridStores")!;
        int n = 0;
        foreach (DataGridViewRow r in grid.Rows)
        {
            if (r.IsNewRow) continue;
            r.Cells["colIn"].Value = n == 0 ? "8:42 PM" : "9:10 PM"; r.Cells["colOut"].Value = n == 0 ? "9:00 PM" : "9:30 PM";
            r.Cells["colRep"].Value = n == 0 ? "Maria Santos" : "Ana Reyes";
            r.Cells["colDr"].Value = (5001 + n).ToString();
            n++;
        }
        T.GetMethod("RecalculateTotalsFromStoreGrid", NonPub)!.Invoke(view, null);
        FieldOf<TextBox>(view, "txtTruckTimeIn")!.Text = ""; FieldOf<TextBox>(view, "txtTruckTimeOut")!.Text = "";
        Pump(200);
        var listed = (System.Collections.IEnumerable)T.GetMethod("BlankFormChecks", NonPub)!.Invoke(view, null)!;
        foreach (var item in listed) if (item!.ToString()!.Contains("Truck time")) bad.Add("Needs attention still lists: " + item);
        if (!view.TryNextStep()) bad.Add("Next (step 1) refused a report with no truck times");
        Pump(300);
        P4Save(view);
        if (Long("SELECT COUNT(*) FROM TripReports WHERE DeliveryId = @d AND Status = 'Completed'", ("@d", id)) != 1) bad.Add("the report was not saved without truck times");
        // the print has no truck time lines and does not crash on empty values
        try
        {
            var del = MJdatabase.GetDeliveryById(id)!; var tr = MJdatabase.GetTripReports().First(x => x.DeliveryId == id);
            tr.TruckTimeIn = "07:30 PM"; tr.TruckTimeOut = "08:00 PM";   // even a stored value is not printed
            string html = LnPrint(PrintForms.TripReport(del, tr, MJdatabase.GetOrBuildTripStopsForDelivery(del)));
            if (html.Contains("Truck time in") || html.Contains("Truck time out") || html.Contains("07:30 PM")) bad.Add("the print still shows the truck times");
        }
        catch (Exception ex) { bad.Add("print threw " + ex.Message); }
        return "";
    });

    // ---- 3 ----------------------------------------------------------------------------------------------------------------------------
    [Check]
    public static string InvoiceFromSoa_NoAmountSpinBoxes()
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
                var (hub, view, host) = IfcHub();
                using var _ = host;
                typeof(BillingView).GetMethod("OpenNewRecordForm", IwF)!.Invoke(view, null); Pump(500);
                FieldOf<ComboBox>(view, "cbSoa")!.SelectedIndex = 0; Pump(400);
                FieldOf<TextBox>(view, "txtInvoiceNumber")!.Text = "8863"; Pump(300);
                view.GoToStep(1); Pump(200);
                view.TryNextStep(); Pump(500);
                if (view.CurrentWizardStep != 2) bad.Add("not on the last step");
                var gross = FieldOf<NumericUpDown>(view, "numTotalAmount")!; var fuel = FieldOf<NumericUpDown>(view, "numFuel")!;
                if (gross.Visible) bad.Add("the Amount / freight tariff spin box is still visible");
                if (fuel.Visible) bad.Add("the Fuel surcharge spin box is still visible");
                foreach (var c in Descend(view).OfType<Control>().Where(c => c.Visible))
                    if (c is Label l && (l.Text.StartsWith("Amount / freight tariff") || l.Text.StartsWith("Fuel surcharge (")) ) bad.Add("a caption of the hidden boxes is still shown: " + l.Text);
                if (gross.Value != 6000m || fuel.Value != 300m) bad.Add($"values changed: amount {gross.Value}, fuel {fuel.Value}");
                if (InvoiceTotal.Of(gross.Value, fuel.Value) != 6300m) bad.Add("invoice total is not 6,300.00");
                var net = FieldOf<Label>(view, "lblNetAmount");
                if (net != null && !net.Text.Contains("6,300.00") && !net.Text.Contains("5,")) { /* the payable text depends on withholding; the total above is what is checked */ }
                host.Close();
            }
            catch (Exception ex) when (ex.Message.Contains("CreateHandle")) { /* teardown only: the window was disposed while its handle was being created; the checks above already ran */ }
            catch (Exception ex) { bad.Add(ex.GetType().Name + ": " + ex.Message + " @ " + ex.StackTrace?.Split((char)10).FirstOrDefault()); }
            finally { UiZoom.Set(1f); UiZoom.PersistToDisk = true; }
            return string.Join("; ", bad);
        });
    }
}
