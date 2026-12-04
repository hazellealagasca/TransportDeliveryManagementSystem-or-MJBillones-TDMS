using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions
{
    public static class RecordDetailsDialog
    {
        private static Form? _activeInspector = null;

        public static void ShowDetails(Control parent, object record)
        {
            if (record == null) return;

            if (record is Delivery deliveryRecord)
            {
                Forms.DispatchDetailsDialog.ShowFor(parent, deliveryRecord);
                return;
            }
            if (_activeInspector != null && !_activeInspector.IsDisposed)
            {
                _activeInspector.Close();
                _activeInspector = null;
            }

            Form? parentForm = parent.FindForm();

            Form dlg = new Form
            {
                Text = "🔍 System Record Details & Activity Inspector",
                Size = new Size(880, 640),
                FormBorderStyle = FormBorderStyle.Sizable,
                MinimumSize = new Size(760, 520),
                BackColor = Pal.C(248, 250, 252),
                MaximizeBox = true,
                MinimizeBox = true,
                ShowInTaskbar = true
            };

            if (parentForm?.Icon != null)
            {
                dlg.Icon = parentForm.Icon;
                dlg.ShowIcon = true;
            }
            else
            {
                try
                {
                    dlg.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                    dlg.ShowIcon = true;
                }
                catch
                {
                    dlg.ShowIcon = false;
                }
            }

            if (parentForm != null && !parentForm.IsDisposed)
            {
                dlg.StartPosition = FormStartPosition.Manual;
                int x = parentForm.Location.X + (parentForm.Width - dlg.Width) / 2;
                int y = parentForm.Location.Y + (parentForm.Height - dlg.Height) / 2;
                Rectangle screenArea = Screen.FromControl(parentForm).WorkingArea;
                x = Math.Max(screenArea.X, Math.Min(x, screenArea.Right - dlg.Width));
                y = Math.Max(screenArea.Y, Math.Min(y, screenArea.Bottom - dlg.Height));
                dlg.Location = new Point(x, y);

                parentForm.SizeChanged += (s, e) =>
                {
                    if (dlg.IsDisposed) return;
                    if (parentForm.WindowState == FormWindowState.Minimized && dlg.WindowState != FormWindowState.Minimized)
                    {
                        dlg.WindowState = FormWindowState.Minimized;
                    }
                };

                parentForm.FormClosed += (s, e) =>
                {
                    if (!dlg.IsDisposed) dlg.Close();
                };
            }
            else
            {
                dlg.StartPosition = FormStartPosition.CenterScreen;
            }

            dlg.Resize += (s, e) =>
            {
                if (dlg.WindowState == FormWindowState.Minimized)
                {
                    if (parentForm != null && !parentForm.IsDisposed)
                    {
                        if (parentForm.WindowState == FormWindowState.Minimized)
                        {
                            parentForm.WindowState = FormWindowState.Normal;
                        }
                        parentForm.Activate();
                    }
                }
            };

            string title = "Record Details";
            string subtitle = "M.J. Billones Transport Service Management System";
            string statusBadge = "Active";
            Color badgeBg = Pal.C(220, 252, 231);
            Color badgeFg = Pal.C(22, 101, 52);
            var keyValues = new List<(string Label, string Value)>();
            var historyData = new List<object>();
            string historyTitle = "Related Operational Activity";

            if (record is Truck truck)
            {
                title = $"🚚 Vehicle Profile: {truck.PlateNumber}";
                subtitle = $"Vehicle • Category: {truck.TruckType}";
                statusBadge = truck.Status;
                if (truck.Status == "Available" || truck.Status == "Active") { badgeBg = Pal.C(220, 252, 231); badgeFg = Pal.C(22, 101, 52); }
                else if (truck.Status == "In Use" || truck.Status == "On Trip") { badgeBg = Pal.C(254, 243, 199); badgeFg = Pal.C(180, 83, 9); }
                else { badgeBg = Pal.C(254, 226, 226); badgeFg = Pal.C(185, 28, 28); }
                var allDel = MJdatabase.GetDeliveries().Where(d => d.TruckId == truck.Id || (!string.IsNullOrEmpty(d.TruckInfo) && d.TruckInfo.Contains(truck.PlateNumber))).ToList();
                int totalCratesHailed = allDel.Sum(d => d.TotalCrates);

                keyValues.Add(("Plate Number", truck.PlateNumber));
                keyValues.Add(("Truck Category / Type", truck.TruckType));
                keyValues.Add(("Crate / Temperature Zone", truck.CargoType));
                keyValues.Add(("Max Crate Capacity", $"{truck.CapacityCrates:N0} Crates"));
                keyValues.Add(("Current Operational Status", truck.Status));
                keyValues.Add(("Total Dispatches Logged", $"{allDel.Count} Trips"));
                keyValues.Add(("Total Crates Hauled", $"{totalCratesHailed:N0} Crates"));
                keyValues.Add(("Vehicle Remarks / Condition", string.IsNullOrEmpty(truck.Remarks) ? "None" : truck.Remarks));

                historyTitle = $"Trip & Dispatch History for {truck.PlateNumber} ({allDel.Count} Dispatches)";
                foreach (var d in allDel.OrderByDescending(x => x.DispatchDate))
                {
                    historyData.Add(new {
                        Dispatch = d.DispatchNumber,
                        Date = Fmt.Date(d.DispatchDate),
                        Driver = d.DriverName,
                        Crates = $"{d.TotalCrates} Crates",
                        Status = d.Status,
                        Schedule = d.LoadingScheduleInfo
                    });
                }
            }
            else if (record is Crew crew)
            {
                title = $"👤 Crew Profile: {crew.FullName}";
                subtitle = $"Staff Member • Role: {crew.Role}";
                statusBadge = crew.AvailabilityStatus;
                if (crew.IsAvailable) { badgeBg = Pal.C(220, 252, 231); badgeFg = Pal.C(22, 101, 52); }
                else { badgeBg = Pal.C(254, 243, 199); badgeFg = Pal.C(180, 83, 9); }
                var allDel = MJdatabase.GetDeliveries().Where(d => d.DriverId == crew.Id || (!string.IsNullOrEmpty(d.AideIds) && d.AideIds.Split(',').Contains(crew.Id.ToString())) || (!string.IsNullOrEmpty(d.DriverName) && d.DriverName.Contains(crew.FullName))).ToList();

                keyValues.Add(("Full Name", crew.FullName));
                keyValues.Add(("Designated Role", crew.Role));
                keyValues.Add(("Contact Mobile #", crew.ContactNumber));
                keyValues.Add(("Driver's License", crew.HasLicense ? crew.LicenseDisplay : "None"));
                keyValues.Add(("Employment Type", crew.IsSeasonal ? "Seasonal / Extra" : "Regular Active"));
                                                keyValues.Add(("Current Availability", crew.AvailabilityStatus));
                keyValues.Add(("Total Dispatches Assigned", $"{allDel.Count} Trips"));

                historyTitle = $"Assigned Dispatch History for {crew.FullName} ({allDel.Count} Trips)";
                foreach (var d in allDel.OrderByDescending(x => x.DispatchDate))
                {
                    historyData.Add(new {
                        Dispatch = d.DispatchNumber,
                        Date = Fmt.Date(d.DispatchDate),
                        Truck = d.TruckInfo,
                        Crates = $"{d.TotalCrates} Crates",
                        Status = d.Status
                    });
                }
            }
            else if (record is LoadingSchedule sch)
            {
                title = $"📅 Loading Schedule: {sch.ScheduleNumber}";
                subtitle = $"Client Haul Order • {sch.ClientName}";
                statusBadge = sch.Status;
                if (sch.Status == "Dispatched" || sch.Status == "Completed") { badgeBg = Pal.C(220, 252, 231); badgeFg = Pal.C(22, 101, 52); }
                else if (sch.Status == "Cancelled" || sch.Status == "Past Due") { badgeBg = Pal.C(254, 226, 226); badgeFg = Pal.C(185, 28, 28); }
                else if (sch.Status == "Rescheduled") { badgeBg = Pal.C(238, 242, 255); badgeFg = Pal.C(67, 56, 202); }
                else { badgeBg = Pal.C(254, 243, 199); badgeFg = Pal.C(180, 83, 9); }
                var matchDel = MJdatabase.GetDeliveries().FirstOrDefault(d => d.LoadingScheduleId == sch.Id || (!string.IsNullOrEmpty(d.LoadingScheduleInfo) && d.LoadingScheduleInfo.Contains(sch.ScheduleNumber)));
                var cl = MJdatabase.GetClientByCompanyName(sch.ClientName);

                keyValues.Add(("Client / Principal", sch.ClientName));
                if (cl != null && (!string.IsNullOrEmpty(cl.ContactPerson) || !string.IsNullOrEmpty(cl.ContactNumber)))
                {
                    keyValues.Add(("Client Contact Person", $"{cl.ContactPerson} {cl.ContactNumber}".Trim()));
                    if (!string.IsNullOrEmpty(cl.Address)) keyValues.Add(("Client Head Office Address", cl.Address));
                }
                keyValues.Add(("Delivery Destination", sch.Destination));
                keyValues.Add(("Schedule Reference Number", sch.ScheduleNumber));
                keyValues.Add(("Scheduled Date", Fmt.Date(sch.ScheduleDate)));
                keyValues.Add(("Target Departure Time", sch.DepartureTime));
                keyValues.Add(("G-Crates (Goods)", $"{sch.GCrate:N0} Crates"));
                keyValues.Add(("E-Crates (Empty)", $"{sch.ECrate:N0} Crates"));
                keyValues.Add(("Total Crates Volume", $"{sch.TotalCrates:N0} Crates"));
                keyValues.Add(("Season Rate Tier", sch.IsPeak ? "🔥 Peak Season Rate" : "Regular Season Rate"));
                keyValues.Add(("Crate / Temperature Zone", sch.CargoType));
                keyValues.Add(("Schedule Status", sch.Status));
                keyValues.Add(("Operational Remarks", string.IsNullOrEmpty(sch.Remarks) ? "None" : sch.Remarks));
                if (!string.IsNullOrEmpty(sch.CancellationReason))
                {
                    keyValues.Add(("Cancellation Reason", sch.CancellationReason));
                }
                if (sch.RescheduleCount > 0)
                {
                    keyValues.Add(("Reschedule Count", $"{sch.RescheduleCount} time(s)"));
                    if (sch.OriginalScheduleDate.HasValue)
                    {
                        keyValues.Add(("Original Scheduled Date", Fmt.Date(sch.OriginalScheduleDate.Value)));
                    }
                    if (!string.IsNullOrWhiteSpace(sch.RescheduleReason))
                    {
                        keyValues.Add(("Reschedule Reason", sch.RescheduleReason));
                    }
                }
                keyValues.Add(("Dispatched Vehicle Order", matchDel != null ? matchDel.DispatchNumber : "Not yet dispatched"));
                if (matchDel != null)
                {
                    keyValues.Add(("Assigned Truck", matchDel.TruckInfo));
                    keyValues.Add(("Assigned Driver", matchDel.DriverName));
                    keyValues.Add(("Assigned Helpers / Aides", string.IsNullOrEmpty(matchDel.AideNames) ? (string.IsNullOrEmpty(matchDel.AideName) ? "None" : matchDel.AideName) : matchDel.AideNames));
                }

                historyTitle = "Linked Dispatch & Haul Record";
                if (matchDel != null)
                {
                    historyData.Add(new {
                        Dispatch = matchDel.DispatchNumber,
                        Date = Fmt.Date(matchDel.DispatchDate),
                        Truck = matchDel.TruckInfo,
                        Driver = matchDel.DriverName,
                        Status = matchDel.Status
                    });
                }
            }
            else if (record is Delivery del)
            {
                var matchSched = del.LoadingScheduleId > 0
                    ? MJdatabase.GetLoadingSchedules().FirstOrDefault(s => s.Id == del.LoadingScheduleId)
                    : null;
                string clientName = !string.IsNullOrWhiteSpace(del.ClientName) ? del.ClientName : (matchSched?.ClientName ?? "");
                if (string.IsNullOrEmpty(clientName) && del.Stops != null && del.Stops.Count > 0)
                {
                    clientName = string.Join(", ", del.Stops.Select(s => s.ClientName).Where(c => !string.IsNullOrEmpty(c)).Distinct());
                }
                if (string.IsNullOrEmpty(clientName)) clientName = "General / Direct Client";
                var cl = MJdatabase.GetClientByCompanyName(clientName);

                title = $"📦 Delivery Dispatch: {del.DispatchNumber}";
                subtitle = $"Transit Order • Client: {clientName}";
                statusBadge = StatusText.Display(del.Status);
                if (del.Status == "Completed") { badgeBg = Pal.C(220, 252, 231); badgeFg = Pal.C(22, 101, 52); }
                else if (del.Status == "Delayed") { badgeBg = Pal.C(254, 226, 226); badgeFg = Pal.C(185, 28, 28); }
                else if (del.Status == "In Transit") { badgeBg = Pal.C(254, 243, 199); badgeFg = Pal.C(180, 83, 9); }
                else { badgeBg = Pal.C(241, 245, 249); badgeFg = Pal.C(51, 65, 85); }
                var matchTrip = MJdatabase.GetTripReports().FirstOrDefault(t => t.DeliveryId == del.Id || (!string.IsNullOrEmpty(t.DispatchNumber) && t.DispatchNumber == del.DispatchNumber));
                var matchInv = MJdatabase.GetInvoices().FirstOrDefault(i => i.DeliveryId == del.Id);

                keyValues.Add(("Client / Account Name", clientName));
                if (cl != null && (!string.IsNullOrEmpty(cl.ContactPerson) || !string.IsNullOrEmpty(cl.ContactNumber)))
                {
                    keyValues.Add(("Client Contact Person", $"{cl.ContactPerson} {cl.ContactNumber}".Trim()));
                }
                string destDisplay = !string.IsNullOrWhiteSpace(del.Destination) ? del.Destination : (string.IsNullOrEmpty(del.LoadingScheduleInfo) ? (matchSched?.Destination ?? "N/A") : del.LoadingScheduleInfo);
                keyValues.Add(("Delivery Destination", destDisplay));
                keyValues.Add(("Peak Season", del.IsPeak ? "⚡ Peak season surcharge applied" : "Regular season rate"));
                if (Features.On(Features.DeliveryRoutes)) keyValues.Add(("Route Type", del.RouteTypeDisplay));   // Nov 19
                keyValues.Add(("Order Reference #", del.DispatchNumber));
                if (matchSched != null || del.LoadingScheduleId > 0)
                {
                    keyValues.Add(("Legacy Schedule Reference", matchSched != null ? matchSched.ScheduleNumber : $"#{del.LoadingScheduleId}"));
                }
                keyValues.Add(("Dispatch Date", Fmt.Date(del.DispatchDate)));
                keyValues.Add(("Scheduled Departure Time", del.DepartureTime));
                keyValues.Add(("Assigned Truck", del.TruckInfo));
                keyValues.Add(("Assigned Driver", del.DriverName));
                keyValues.Add(("Assigned Helpers / Aides", string.IsNullOrEmpty(del.AideNames) ? (string.IsNullOrEmpty(del.AideName) ? "None" : del.AideName) : del.AideNames));
                keyValues.Add(("G-Crates (Goods)", $"{del.GCrate:N0}"));
                keyValues.Add(("E-Crates (Empty)", $"{del.ECrate:N0}"));
                keyValues.Add(("Total Dispatched Crates", $"{del.TotalCrates:N0} Crates"));
                keyValues.Add(("Crate / Temp Category", del.CargoType));
                keyValues.Add(("Current Dispatch Status", del.Status));
                keyValues.Add(("Delivery Remarks", string.IsNullOrEmpty(del.Remarks) ? "None" : del.Remarks));
                if (!string.IsNullOrEmpty(del.CancellationReason))
                {
                    keyValues.Add(("Cancellation Reason", del.CancellationReason));
                }
                keyValues.Add(("Linked Invoice", matchInv != null ? $"{matchInv.InvoiceNumber} ({matchInv.Status} - ₱{matchInv.NetAmount:N2})" : "Not yet billed"));
                keyValues.Add(("Trip Completion Sign-Off", matchTrip != null ? $"Delivered by {matchTrip.StoreManagerName} on {Fmt.Date(matchTrip.ReportDate)}" : "Pending Trip Report"));

                historyTitle = "Linked Downstream Documents & Route Stops";
                if (del.Stops != null && del.Stops.Count > 0)
                {
                    foreach (var stop in del.Stops)
                    {
                        historyData.Add(new {
                            Type = $"Stop #{stop.StopSequence}",
                            Reference = stop.ClientName,
                            Delivered = stop.Destination,
                            Returned = $"{stop.TotalCrates} Crates",
                            SignOff = stop.Status
                        });
                    }
                }
                if (matchTrip != null)
                {
                    historyData.Add(new {
                        Type = "Trip Report",
                        Reference = matchTrip.TripReportNumber,
                        Delivered = $"{matchTrip.DeliveredCrates} Crates",
                        Returned = $"{matchTrip.ReturnedCrates} Crates",
                        SignOff = matchTrip.StoreManagerName
                    });
                }
                if (matchInv != null)
                {
                    historyData.Add(new {
                        Type = "Service Invoice",
                        Reference = matchInv.InvoiceNumber,
                        Delivered = matchInv.ClientName,
                        Returned = $"₱{matchInv.NetAmount:N2}",
                        SignOff = matchInv.Status
                    });
                }
            }
            else if (record is TripReport tr)
            {
                var matchDel = MJdatabase.GetDeliveries().FirstOrDefault(d => d.Id == tr.DeliveryId || d.DispatchNumber == tr.DispatchNumber);
                var matchSched = matchDel != null && matchDel.LoadingScheduleId > 0
                    ? MJdatabase.GetLoadingSchedules().FirstOrDefault(s => s.Id == matchDel.LoadingScheduleId)
                    : null;
                // The dispatch's own client first (most dispatches have no loading schedule).
                string clientName = !string.IsNullOrWhiteSpace(matchDel?.ClientName) ? matchDel!.ClientName : (matchSched?.ClientName ?? "");
                if (string.IsNullOrEmpty(clientName) && matchDel?.Stops != null && matchDel.Stops.Count > 0)
                {
                    clientName = string.Join(", ", matchDel.Stops.Select(s => s.ClientName).Where(c => !string.IsNullOrEmpty(c)).Distinct());
                }
                if (string.IsNullOrEmpty(clientName)) clientName = "—"; // never a made-up client name
                title = $"📝 Trip Report: {tr.TripReportNumber}";
                subtitle = $"Delivery Audit • Client: {clientName}";
                statusBadge = "Recorded";
                badgeBg = Pal.C(220, 252, 231); badgeFg = Pal.C(22, 101, 52);
                int totalDisp = matchDel != null ? matchDel.TotalCrates : (tr.DeliveredCrates);
                int variance = totalDisp - tr.DeliveredCrates;

                keyValues.Add(("Client / Account Name", clientName));
                keyValues.Add(("Delivery Destination", matchSched?.Destination ?? (matchDel?.LoadingScheduleInfo ?? "N/A")));
                keyValues.Add(("Trip Report #", tr.TripReportNumber));
                keyValues.Add(("Dispatch Reference #", tr.DispatchNumber));
                keyValues.Add(("Assigned Truck", matchDel?.TruckInfo ?? "N/A"));
                keyValues.Add(("Assigned Driver", matchDel?.DriverName ?? "N/A"));
                keyValues.Add(("Assigned Helpers / Aides", matchDel != null ? (string.IsNullOrEmpty(matchDel.AideNames) ? (string.IsNullOrEmpty(matchDel.AideName) ? "None" : matchDel.AideName) : matchDel.AideNames) : "None"));
                keyValues.Add(("Report / Audit Date", Fmt.Date(tr.ReportDate)));
                keyValues.Add(("Store Arrival Time", Fmt.Time(tr.ArrivalTime)));
                keyValues.Add(("Store Departure Time", Fmt.Time(tr.DepartureTime)));
                keyValues.Add(("Dispatched Volume", $"{totalDisp:N0} Crates"));
                keyValues.Add(("Delivered G-Crates", $"{tr.DeliveredGCrates:N0}"));
                keyValues.Add(("Delivered E-Crates", $"{tr.DeliveredECrates:N0}"));
                keyValues.Add(("Total Delivered Crates", $"{tr.DeliveredCrates:N0}"));
                keyValues.Add(("Returned G-Crates", $"{tr.ReturnedGCrates:N0}"));
                keyValues.Add(("Returned E-Crates", $"{tr.ReturnedECrates:N0}"));
                keyValues.Add(("Total Returned Crates", $"{tr.ReturnedCrates:N0}"));
                keyValues.Add(("Crate Discrepancy / Variance", variance == 0 ? "0 Crates (Exact Match ✓)" : $"⚠️ {variance} Crates Difference"));
                keyValues.Add(("Store Manager Sign-Off", tr.StoreManagerName));
                keyValues.Add(("Trip Condition Remarks", string.IsNullOrEmpty(tr.Remarks) ? "None" : tr.Remarks));

                historyTitle = "Delivery Assignment Details";
                if (matchDel != null)
                {
                    historyData.Add(new {
                        Dispatch = matchDel.DispatchNumber,
                        Date = Fmt.Date(matchDel.DispatchDate),
                        Truck = matchDel.TruckInfo,
                        Driver = matchDel.DriverName,
                        Status = matchDel.Status
                    });
                }
            }
            else if (record is Invoice inv)
            {
                title = $"💰 Service Invoice: {inv.InvoiceNumber}";
                subtitle = $"Client Delivery Statement • {inv.ClientName}";
                statusBadge = StatusText.Billing(inv.Status, inv.NetAmount);
                if (inv.Status == "Paid") { badgeBg = Pal.C(220, 252, 231); badgeFg = Pal.C(22, 101, 52); }
                else if (inv.Status == "Draft") { badgeBg = Pal.C(254, 243, 199); badgeFg = Pal.C(180, 83, 9); }
                else if (inv.Status == "Unpaid" && inv.DueDate.Date < DateTime.Today) { statusBadge = StatusText.Display("Unpaid") + " · overdue"; badgeBg = Pal.C(254, 226, 226); badgeFg = Pal.C(185, 28, 28); }
                else { badgeBg = Pal.C(241, 245, 249); badgeFg = Pal.C(51, 65, 85); }
                var matchReceipts = MJdatabase.GetCollectionReceipts().Where(c => c.InvoiceId == inv.Id).ToList();
                decimal totalPaid = matchReceipts.Sum(c => c.AmountPaid);

                keyValues.Add(("Invoice Number", inv.InvoiceNumber));
                if (!string.IsNullOrEmpty(inv.DispatchNumber))
                {
                    keyValues.Add(("Delivery Dispatch #", inv.DispatchNumber));
                }
                keyValues.Add(("Client / Account Name", inv.ClientName));
                keyValues.Add(("Invoice Date", Fmt.Date(inv.IssueDate)));
                keyValues.Add(("Due Date", Fmt.Date(inv.DueDate)));
                if (!string.IsNullOrWhiteSpace(inv.TripReportNumber)) keyValues.Add(("Trip report #", inv.TripReportNumber));
                keyValues.Add(("Amount (freight tariff)", $"₱{inv.Freight:N2}"));
                keyValues.Add(("Fuel surcharge", $"₱{inv.FuelSurcharge:N2}"));
                // The computation (VAT, withholding tax, total due) is on the statement of account that compiles the invoices, not on the invoice.
                if (inv.SoaId > 0 && inv.Deductions > 0) keyValues.Add(("Withholding tax (its share of the statement's)", $"-₱{inv.Deductions:N2}"));
                if (inv.SoaId > 0) keyValues.Add(("To collect (on its statement)", $"₱{inv.NetAmount:N2}"));
                if (inv.SoaId > 0)
                {
                    // Dec 4: the sign-off names typed on the invoice are kept on its statement; the printed invoice shows them.
                    try
                    {
                        var own = MJdatabase.GetStatementOfAccountById(inv.SoaId);
                        if (own != null)
                        {
                            keyValues.Add(("Prepared by", own.PreparedBy ?? ""));
                            keyValues.Add(("Received by 1", own.ReceivedBy1 ?? ""));
                            keyValues.Add(("Received by 2", own.ReceivedBy2 ?? ""));
                        }
                    }
                    catch (Exception ex) { ErrLog.Swallowed(ex); }
                }
                keyValues.Add(("Amount Paid", totalPaid > 0 ? $"₱{totalPaid:N2} (in full)" : "Not yet paid"));
                keyValues.Add(("Payment Settlement Status", StatusText.Billing(inv.Status, inv.NetAmount)));

                historyTitle = $"Payment Receipts Log ({matchReceipts.Count} Collections)";
                foreach (var cr in matchReceipts.OrderByDescending(x => x.PaymentDate))
                {
                    historyData.Add(new {
                        Receipt = cr.ReceiptNumber,
                        Date = Fmt.Date(cr.PaymentDate),
                        Mode = cr.PaymentMethod,
                        RefNo = string.IsNullOrEmpty(cr.ReferenceNumber) ? "N/A" : cr.ReferenceNumber,
                        Amount = $"₱{cr.AmountPaid:N2}"
                    });
                }
            }
            else if (record is CollectionReceipt cr)
            {
                title = $"🧾 Collection Receipt: {cr.ReceiptNumber}";
                subtitle = $"Official Payment Receipt • Invoice: {cr.InvoiceNumber}";
                statusBadge = "Collected ✓";
                badgeBg = Pal.C(220, 252, 231); badgeFg = Pal.C(22, 101, 52);
                var matchInv = MJdatabase.GetInvoices().FirstOrDefault(i => i.Id == cr.InvoiceId || i.InvoiceNumber == cr.InvoiceNumber);

                keyValues.Add(("Receipt Number (OR)", cr.ReceiptNumber));
                keyValues.Add(("Payment Settlement Date", Fmt.Date(cr.PaymentDate)));
                keyValues.Add(("Payment Mode", cr.PaymentMethod));
                keyValues.Add(("Check / Ref / Trans #", string.IsNullOrEmpty(cr.ReferenceNumber) ? "Cash / Standard" : cr.ReferenceNumber));
                keyValues.Add(("Amount Collected", $"₱{cr.AmountPaid:N2}"));
                keyValues.Add(("Settled Invoice #", matchInv != null ? matchInv.InvoiceNumber : cr.InvoiceNumber));
                keyValues.Add(("Client / Account Name", matchInv != null ? matchInv.ClientName : "Client"));
                keyValues.Add(("Invoice Total Amount", matchInv != null ? $"₱{matchInv.NetAmount:N2}" : "N/A"));
                keyValues.Add(("Cashier / Collector Notes", string.IsNullOrEmpty(cr.Notes) ? "None" : cr.Notes));

                historyTitle = "Applied Invoice Summary";
                if (matchInv != null)
                {
                    historyData.Add(new {
                        Invoice = matchInv.InvoiceNumber,
                        Date = Fmt.Date(matchInv.IssueDate),
                        Client = matchInv.ClientName,
                        Total = $"₱{matchInv.NetAmount:N2}",
                        Status = matchInv.Status
                    });
                }
            }
            else if (record is IncidentReport inc)
            {
                var matchDel = MJdatabase.GetDeliveries().FirstOrDefault(d => d.Id == inc.DeliveryId || d.DispatchNumber == inc.DispatchNumber);
                var matchSched = matchDel != null && matchDel.LoadingScheduleId > 0
                    ? MJdatabase.GetLoadingSchedules().FirstOrDefault(s => s.Id == matchDel.LoadingScheduleId)
                    : null;
                // The dispatch's own client first (most dispatches have no loading schedule).
                string clientName = !string.IsNullOrWhiteSpace(matchDel?.ClientName) ? matchDel!.ClientName : (matchSched?.ClientName ?? "");
                if (string.IsNullOrEmpty(clientName) && matchDel?.Stops != null && matchDel.Stops.Count > 0)
                {
                    clientName = string.Join(", ", matchDel.Stops.Select(s => s.ClientName).Where(c => !string.IsNullOrEmpty(c)).Distinct());
                }
                if (string.IsNullOrEmpty(clientName)) clientName = "—"; // never a made-up client name
                title = $"⚠️ Incident Report: #{inc.Id}";
                subtitle = $"Transit Discrepancy & Claims • Client: {clientName}";
                statusBadge = inc.Status;
                if (inc.Status == "Resolved") { badgeBg = Pal.C(220, 252, 231); badgeFg = Pal.C(22, 101, 52); }
                else { badgeBg = Pal.C(254, 226, 226); badgeFg = Pal.C(185, 28, 28); }
                keyValues.Add(("Client / Account Name", clientName));
                keyValues.Add(("Delivery Destination", matchSched?.Destination ?? (matchDel?.LoadingScheduleInfo ?? "N/A")));
                keyValues.Add(("Incident ID", $"INC-{inc.Id:D5}"));
                keyValues.Add(("Dispatch Number", inc.DispatchNumber));
                keyValues.Add(("Assigned Truck", matchDel?.TruckInfo ?? "N/A"));
                keyValues.Add(("Assigned Driver", matchDel?.DriverName ?? "N/A"));
                keyValues.Add(("Assigned Helpers / Aides", matchDel != null ? (string.IsNullOrEmpty(matchDel.AideNames) ? (string.IsNullOrEmpty(matchDel.AideName) ? "None" : matchDel.AideName) : matchDel.AideNames) : "None"));
                keyValues.Add(("Incident Date", Fmt.Date(inc.IncidentDate)));
                keyValues.Add(("Damaged Crates Quantity", $"{inc.DamagedQuantity:N0} Crates"));
                keyValues.Add(("Estimated Damage Cost", $"₱{inc.EstimatedCost:N2}"));
                keyValues.Add(("Root Cause / Category", inc.Cause));
                keyValues.Add(("Chargeable to Crew", inc.ChargeableToCrew ? "Yes (record only: any deduction is written as a note in the crew's trip pay, never in billing)" : "No (Company Liability / Client Damage)"));
                keyValues.Add(("Investigation Status", inc.Status));
                keyValues.Add(("Photo Evidence Attached", !string.IsNullOrEmpty(inc.PhotoPath) ? $"Attached ✓ ({System.IO.Path.GetFileName(inc.PhotoPath)})" : "None"));
                keyValues.Add(("Incident Narrative", inc.Description));

                historyTitle = "Dispatched Haul Context";
                if (matchDel != null)
                {
                    historyData.Add(new {
                        Dispatch = matchDel.DispatchNumber,
                        Date = Fmt.Date(matchDel.DispatchDate),
                        Truck = matchDel.TruckInfo,
                        Driver = matchDel.DriverName,
                        Status = matchDel.Status
                    });
                }
            }
            else if (record is AuditTrailEntry log)
            {
                title = $"📜 Audit Log: {log.ActionType} on {log.TableName}";
                subtitle = $"Operational History Entry • Reference: {log.RecordIdentifier}";
                statusBadge = log.ActionType;
                if (log.ActionType.Equals("ADD", StringComparison.OrdinalIgnoreCase)) { badgeBg = Pal.C(220, 252, 231); badgeFg = Pal.C(22, 101, 52); }
                else if (log.ActionType.Equals("DELETE", StringComparison.OrdinalIgnoreCase) || log.ActionType.Equals("CANCEL", StringComparison.OrdinalIgnoreCase)) { badgeBg = Pal.C(254, 226, 226); badgeFg = Pal.C(185, 28, 28); }
                else if (log.ActionType.Equals("RESCHEDULE", StringComparison.OrdinalIgnoreCase)) { badgeBg = Pal.C(254, 243, 199); badgeFg = Pal.C(180, 83, 9); }
                else { badgeBg = Pal.C(224, 231, 255); badgeFg = Pal.C(49, 46, 129); }
                keyValues.Add(("Audit Log ID", $"#LOG-{log.Id:D6}"));
                keyValues.Add(("Logged Timestamp", log.Timestamp.ToString(Fmt.DateFormat + " hh:mm:ss tt", System.Globalization.CultureInfo.InvariantCulture)));
                keyValues.Add(("Operator Username", log.Username));
                keyValues.Add(("Operator Role", log.UserRole));
                keyValues.Add(("Action Executed", log.ActionType));
                keyValues.Add(("Target Module / Table", log.TableName));
                keyValues.Add(("Target Reference #", log.RecordIdentifier));
                keyValues.Add(("Target Record ID", log.RecordId.ToString()));
                keyValues.Add(("Field Name Modified", string.IsNullOrEmpty(log.FieldName) ? "Entire Record" : log.FieldName));
                keyValues.Add(("Previous Recorded Value", string.IsNullOrEmpty(log.OldValue) ? "N/A" : log.OldValue));
                keyValues.Add(("New / Updated Value", string.IsNullOrEmpty(log.NewValue) ? "N/A" : log.NewValue));
                keyValues.Add(("Activity Notes / Reason", string.IsNullOrEmpty(log.ReasonOrNotes) ? "None" : log.ReasonOrNotes));
                keyValues.Add(("Workstation / Host Machine", string.IsNullOrEmpty(log.IpOrMachine) ? "Local Station" : log.IpOrMachine));

                historyTitle = $"Related Audit Trail for {log.RecordIdentifier}";
                var relatedLogs = MJdatabase.GetAuditTrail(new[] { log.TableName }, null, 50).Where(a => a.RecordIdentifier == log.RecordIdentifier && a.Id != log.Id).ToList();
                foreach (var rl in relatedLogs)
                {
                    historyData.Add(new {
                        Timestamp = Fmt.DateTimeText(rl.Timestamp),
                        User = rl.Username,
                        Action = rl.ActionType,
                        Field = rl.FieldName,
                        Details = rl.ReasonOrNotes
                    });
                }
            }
            else if (record is RateMatrix rm)
            {
                title = $"🏷️ Rate: {rm.RouteName}";
                subtitle = $"Delivery rate • Destination: {rm.Destination}";
                statusBadge = rm.IsPeakSeason ? "Peak Season" : "Regular";
                badgeBg = rm.IsPeakSeason ? Pal.C(254, 243, 199) : Pal.C(220, 252, 231);
                badgeFg = rm.IsPeakSeason ? Pal.C(180, 83, 9) : Pal.C(22, 101, 52);
                keyValues.Add(("Route Name / Code", rm.RouteName));
                keyValues.Add(("Destination Drop", rm.Destination));
                keyValues.Add(("Truck Category / Type", rm.TruckType));
                keyValues.Add(("Season Rate Tier", rm.IsPeakSeason ? "🔥 Peak Season Rate" : "Regular Season Rate"));
                keyValues.Add(("Rate Amount", $"₱{rm.RateAmount:N2}"));
                historyTitle = "Rate Details";
            }
            else if (record is User usr)
            {
                title = $"👤 User Account: {usr.Username}";
                subtitle = $"System User Profile • {usr.FullName}";
                statusBadge = usr.IsActive ? "Active" : "Inactive";
                badgeBg = usr.IsActive ? Pal.C(220, 252, 231) : Pal.C(254, 226, 226);
                badgeFg = usr.IsActive ? Pal.C(22, 101, 52) : Pal.C(185, 28, 28);
                keyValues.Add(("Username", usr.Username));
                keyValues.Add(("Full Name", usr.FullName));
                keyValues.Add(("Designated System Role", usr.Role));
                keyValues.Add(("Contact Number", string.IsNullOrEmpty(usr.ContactNumber) ? "N/A" : usr.ContactNumber));
                keyValues.Add(("Account Status", usr.IsActive ? "Active" : "Inactive"));
                keyValues.Add(("Account Created On", Fmt.DateTimeText(usr.CreatedAt)));

                historyTitle = $"Audit Activity for User {usr.Username}";
                var userLogs = MJdatabase.GetAuditTrail(null, null, 30).Where(a => a.Username.Equals(usr.Username, StringComparison.OrdinalIgnoreCase)).ToList();
                foreach (var ul in userLogs)
                {
                    historyData.Add(new {
                        Timestamp = Fmt.DateTimeText(ul.Timestamp),
                        Action = ul.ActionType,
                        Module = ul.TableName,
                        RefNo = ul.RecordIdentifier,
                        Details = ul.ReasonOrNotes
                    });
                }
            }
            else if (record is ClientCompany cc)
            {
                title = $"🏢 Client Profile: {cc.CompanyName}";
                subtitle = $"Registered Client Company • Contact: {cc.ContactPerson}";
                statusBadge = "Registered";
                badgeBg = Pal.C(220, 252, 231);
                badgeFg = Pal.C(22, 101, 52);
                keyValues.Add(("Company Name", cc.CompanyName));
                keyValues.Add(("Primary Contact Person", string.IsNullOrEmpty(cc.ContactPerson) ? "N/A" : cc.ContactPerson));
                keyValues.Add(("Contact Number / Mobile", string.IsNullOrEmpty(cc.ContactNumber) ? "N/A" : cc.ContactNumber));
                keyValues.Add(("Office / Delivery Address", string.IsNullOrEmpty(cc.Address) ? "N/A" : cc.Address));
                keyValues.Add(("Email Address", string.IsNullOrEmpty(cc.Email) ? "N/A" : cc.Email));
                if (!string.IsNullOrEmpty(cc.Accountant1)) keyValues.Add(("Accountant 1", cc.Accountant1));
                if (!string.IsNullOrEmpty(cc.Accountant2)) keyValues.Add(("Accountant 2", cc.Accountant2));

                var clientSchedules = MJdatabase.GetLoadingSchedules().Where(s => s.ClientName.Equals(cc.CompanyName, StringComparison.OrdinalIgnoreCase)).ToList();
                int totalCrates = clientSchedules.Sum(s => s.TotalCrates);
                keyValues.Add(("Total Loading Orders", $"{clientSchedules.Count} Orders"));
                keyValues.Add(("Total Crate Volume", $"{totalCrates:N0} Crates"));

                historyTitle = $"Recent Loading Orders for {cc.CompanyName}";
                foreach (var clientSched in clientSchedules.Take(10))
                {
                    historyData.Add(new {
                        Order = clientSched.ScheduleNumber,
                        Date = Fmt.Date(clientSched.ScheduleDate),
                        Destination = clientSched.Destination,
                        Crates = $"{clientSched.TotalCrates} Crates",
                        Status = clientSched.Status
                    });
                }
            }

            Panel pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Width = dlg.ClientSize.Width,
                Height = 80,
                BackColor = Pal.C(15, 23, 42),
                Padding = new Padding(20, 14, 20, 14)
            };

            Label lblTitle = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                ForeColor = Pal.White,
                Location = new Point(18, 12),
                AutoSize = true
            };

            Label lblSubtitle = new Label
            {
                Text = subtitle,
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                ForeColor = Pal.C(148, 163, 184),
                Location = new Point(20, 42),
                AutoSize = true
            };

            Label lblBadge = new Label
            {
                Text = statusBadge.ToUpperInvariant(),
                Font = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold),
                BackColor = badgeBg,
                ForeColor = badgeFg,
                Padding = new Padding(10, 4, 10, 4),
                AutoSize = true,
                Location = new Point(dlg.ClientSize.Width - 140, 24)
            };

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSubtitle);
            pnlHeader.Controls.Add(lblBadge);
            pnlHeader.Resize += (s, e) =>
            {
                lblBadge.Location = new Point(pnlHeader.ClientSize.Width - lblBadge.Width - 20, 24);
            };

            TabControl tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold),
                Padding = new Point(16, 8)
            };

            TabPage tabOverview = new TabPage("📋 Full Record Specifications")
            {
                BackColor = Pal.White,
                Padding = new Padding(12)
            };

            DataGridView gridProps = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Pal.White,
                BorderStyle = BorderStyle.None,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                Font = new Font("Segoe UI", 9.5F),
                RowTemplate = { Height = 32 }
            };
            gridProps.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Field Specification / Parameter", FillWeight = 38 });
            gridProps.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Recorded Data Value", FillWeight = 62 });
            gridProps.ColumnHeadersDefaultCellStyle.BackColor = Pal.C(241, 245, 249);
            gridProps.ColumnHeadersDefaultCellStyle.ForeColor = Pal.C(51, 65, 85);
            gridProps.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold);
            gridProps.EnableHeadersVisualStyles = false;
            gridProps.AlternatingRowsDefaultCellStyle.BackColor = Pal.C(248, 250, 252);
            foreach (var kv in keyValues)
            {
                gridProps.Rows.Add(kv.Label, kv.Value);
            }
            tabOverview.Controls.Add(gridProps);
            tabs.TabPages.Add(tabOverview);

            TabPage tabHistory = new TabPage($"📊 {historyTitle}")
            {
                BackColor = Pal.White,
                Padding = new Padding(12)
            };

            DataGridView gridHist = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Pal.White,
                BorderStyle = BorderStyle.None,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                Font = new Font("Segoe UI", 9F),
                RowTemplate = { Height = 28 }
            };
            gridHist.ColumnHeadersDefaultCellStyle.BackColor = Pal.C(241, 245, 249);
            gridHist.ColumnHeadersDefaultCellStyle.ForeColor = Pal.C(51, 65, 85);
            gridHist.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
            gridHist.EnableHeadersVisualStyles = false;
            gridHist.AlternatingRowsDefaultCellStyle.BackColor = Pal.C(248, 250, 252);
            if (historyData.Count > 0)
            {
                gridHist.DataSource = historyData;
            }
            else
            {
                Label lblNoHist = new Label
                {
                    Text = "No previous activity or linked records found for this entry.",
                    ForeColor = Pal.C(148, 163, 184),
                    Font = new Font("Segoe UI", 10F, FontStyle.Italic),
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter
                };
                tabHistory.Controls.Add(lblNoHist);
            }
            if (historyData.Count > 0) tabHistory.Controls.Add(gridHist);
            tabs.TabPages.Add(tabHistory);

            Panel pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Width = dlg.ClientSize.Width,
                Height = 56,
                BackColor = Pal.C(241, 245, 249),
                Padding = new Padding(16, 10, 16, 10)
            };

            Button btnPrint = new Button
            {
                Text = "🖨️ Print summary",
                Height = 36,
                Width = 140,
                Location = new Point(16, 10),
                BackColor = Pal.C(30, 41, 59),
                ForeColor = Pal.White,
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                Cursor = Cursors.Hand
            };

            if (record is Delivery targetDel)
            {
                Button btnUpdate = new Button
                {
                    Text = "✏️ Update order",
                    Height = 36,
                    Width = 145,
                    Location = new Point(16, 10),
                    BackColor = Pal.C(30, 41, 59),
                    ForeColor = Pal.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnUpdate.FlatAppearance.BorderSize = 0;
                btnUpdate.Click += (s, e) =>
                {
                    dlg.Close();
                    if (parent is DispatchManagementView dispView)
                    {
                        dispView.EditDeliveryOrder(targetDel);
                    }
                    else if (MainForm.Instance != null)
                    {
                        MainForm.Instance.EditDeliveryOrderInDispatch(targetDel);
                    }
                };

                Button btnCancelOrder = new Button
                {
                    Text = "🚫 Cancel order",
                    Height = 36,
                    Width = 145,
                    Location = new Point(169, 10),
                    BackColor = Pal.C(220, 38, 38),
                    ForeColor = Pal.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnCancelOrder.FlatAppearance.BorderSize = 0;
                btnCancelOrder.Click += (s, e) =>
                {
                    if (targetDel.Status == "Cancelled")
                    {
                        QuietBox.Show("This dispatch order is already cancelled.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }

                    string? reason = CancellationReasonDialog.PromptCancellationReason(dlg, "Dispatch Order", targetDel.DispatchNumber, targetDel.ClientName);
                    if (string.IsNullOrEmpty(reason)) return;

                    targetDel.Status = "Cancelled";
                    targetDel.CancellationReason = reason;
                    MJdatabase.SaveDelivery(targetDel);
                    ToastHelper.ShowToast(parentForm ?? dlg, $"Dispatch order {targetDel.DispatchNumber} cancelled ✓", ToastType.Warning);

                    if (parent is IRefreshable refView) refView.RefreshData();
                    else if (parent is DispatchManagementView dv) dv.RefreshData();

                    dlg.Close();
                };

                btnPrint.Location = new Point(322, 10);
                pnlFooter.Controls.Add(btnUpdate);
                pnlFooter.Controls.Add(btnCancelOrder);
            }
            btnPrint.FlatAppearance.BorderSize = 0;
            btnPrint.Click += (s, e) =>
            {
                // Same print window as every other printout (readable options, preview, PDF / print).
                var sheet = keyValues.ToList();
                PrintStudio.Show(() => record is Invoice printInv ? PrintForms.ServiceInvoiceSheet(title, subtitle, sheet, printInv) : PrintForms.RecordSheet(title, subtitle, sheet));
            };

            Button btnClose = new Button
            {
                Text = "✕ Close",
                Height = 36,
                Width = 100,
                Location = new Point(dlg.ClientSize.Width - 116, 10),
                BackColor = Pal.C(226, 232, 240),
                ForeColor = Pal.C(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) => dlg.Close();

            pnlFooter.Controls.Add(btnPrint);
            pnlFooter.Controls.Add(btnClose);
            // Buttons size to their text (fixed widths cut "Print summary" off on scaled screens) and sit one after another.
            foreach (var b in pnlFooter.Controls.OfType<Button>())
            {
                b.MinimumSize = new Size(b.Width, b.Height);
                b.AutoSize = true;
                b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                b.Padding = new Padding(6, 0, 6, 0);
            }
            void LayFooter()
            {
                int x = 16;
                foreach (var b in pnlFooter.Controls.OfType<Button>().Where(b => b != btnClose).OrderBy(b => b == btnPrint ? 1 : 0).ThenBy(b => b.TabIndex))
                {
                    b.Location = new Point(x, Math.Max(4, (pnlFooter.ClientSize.Height - b.Height) / 2));
                    x = b.Right + 10;
                }
                btnClose.Location = new Point(pnlFooter.ClientSize.Width - btnClose.Width - 16, Math.Max(4, (pnlFooter.ClientSize.Height - btnClose.Height) / 2));
            }
            pnlFooter.Resize += (s, e) => LayFooter();
            pnlFooter.Layout += (s, e) => LayFooter();
            dlg.Controls.Add(tabs);
            dlg.Controls.Add(pnlFooter);
            dlg.Controls.Add(pnlHeader);

            _activeInspector = dlg;
            dlg.FormClosed += (s, e) =>
            {
                if (_activeInspector == dlg)
                {
                    _activeInspector = null;
                }
            };

            dlg.Show();
            dlg.BringToFront();
            dlg.Activate();
        }
    }
}
