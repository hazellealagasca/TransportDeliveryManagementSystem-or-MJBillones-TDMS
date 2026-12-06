using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database
{
    /// <summary>Dec 7: attachments belong to one document (trip report, statement, service invoice, collection receipt); the dispatch window lists the whole chain.</summary>
    public static partial class MJdatabase
    {
        public const string OwnerTripReport = "TripReport", OwnerSoa = "Soa", OwnerInvoice = "Invoice", OwnerReceipt = "Receipt";

        /// <summary>The files of one order's documents, grouped: Dispatch, Trip report, Statement of Account, Service invoice, Collection receipt.</summary>
        public static List<(string Group, List<Attachment> Files)> GetDispatchDocumentFiles(int deliveryId)
        {
            var result = new List<(string, List<Attachment>)>();
            var trips = new List<int>(); var soas = new List<int>(); var invs = new List<int>(); var recs = new List<int>();
            try { EnsureReceiptSoaColumn(); } catch (Exception ex) { ErrLog.Swallowed(ex); }
            try
            {
                using var conn = new SqliteConnection(connectionString);
                conn.Open();
                void Fill(List<int> into, string sql, params (string, object)[] ps)
                {
                    using var c = conn.CreateCommand(); c.CommandText = sql;
                    foreach (var (k, v) in ps) c.Parameters.AddWithValue(k, v);
                    using var r = c.ExecuteReader();
                    while (r.Read()) if (!r.IsDBNull(0) && !into.Contains(r.GetInt32(0))) into.Add(r.GetInt32(0));
                }
                Fill(trips, "SELECT Id FROM TripReports WHERE DeliveryId = @d", ("@d", deliveryId));
                Fill(soas, "SELECT SoaId FROM StatementOfAccountItems WHERE DeliveryId = @d AND SoaId > 0 UNION SELECT SoaId FROM Invoices WHERE DeliveryId = @d AND COALESCE(SoaId,0) > 0", ("@d", deliveryId));
                string soaIn = soas.Count > 0 ? string.Join(",", soas) : "0";
                Fill(invs, $"SELECT Id FROM Invoices WHERE DeliveryId = @d OR COALESCE(SoaId,0) IN ({soaIn})", ("@d", deliveryId));
                string invIn = invs.Count > 0 ? string.Join(",", invs) : "0";
                Fill(recs, $"SELECT Id FROM CollectionReceipts WHERE InvoiceId IN ({invIn}) OR COALESCE(SoaId,0) IN ({soaIn})");
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
            List<Attachment> Of(string type, IEnumerable<int> ids) => ids.SelectMany(i => GetAttachments(type, i)).ToList();
            result.Add(("Dispatch", GetAttachments("Dispatch", deliveryId)));
            result.Add(("Trip report", Of(OwnerTripReport, trips)));
            result.Add(("Statement of Account", Of(OwnerSoa, soas)));
            result.Add(("Service invoice", Of(OwnerInvoice, invs)));
            result.Add(("Collection receipt", Of(OwnerReceipt, recs)));
            return result;
        }

        /// <summary>File counts per dispatch id from its trip reports (and any left under the dispatch itself): total and POD / DR.</summary>
        public static Dictionary<int, (int Total, int Pods)> GetTripFileCountsByDelivery()
        {
            var map = new Dictionary<int, (int, int)>(GetAttachmentCounts("Dispatch"));
            try
            {
                var perTrip = GetAttachmentCounts(OwnerTripReport);
                if (perTrip.Count == 0) return map;
                using var conn = new SqliteConnection(connectionString);
                conn.Open();
                using var c = conn.CreateCommand();
                c.CommandText = "SELECT Id, DeliveryId FROM TripReports";
                using var r = c.ExecuteReader();
                while (r.Read())
                {
                    if (!perTrip.TryGetValue(r.GetInt32(0), out var n)) continue;
                    int d = r.GetInt32(1);
                    map.TryGetValue(d, out var cur);
                    map[d] = (cur.Item1 + n.Total, cur.Item2 + n.Pods);
                }
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
            return map;
        }

        public static int TripReportIdByNumber(string number)
        {
            try
            {
                using var conn = new SqliteConnection(connectionString);
                conn.Open();
                using var c = conn.CreateCommand();
                c.CommandText = "SELECT Id FROM TripReports WHERE TripReportNumber = @n ORDER BY Id DESC LIMIT 1";
                c.Parameters.AddWithValue("@n", number ?? "");
                var o = c.ExecuteScalar();
                return o == null || o == DBNull.Value ? 0 : Convert.ToInt32(o);
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); return 0; }
        }

        /// <summary>
        /// One-time and safe to repeat: files saved under "Dispatch" from the trip report move to that trip report, but only where the
        /// dispatch has exactly one trip report. Dispatches with none or several keep them. Returns how many files moved.
        /// </summary>
        public static int EnsureTripReportAttachments()
        {
            int moved = 0;
            try
            {
                EnsureAttachmentsTable();
                var todo = new List<(int AttId, int TripId, string TripNo)>();
                using (var conn = new SqliteConnection(connectionString))
                {
                    conn.Open();
                    using var c = conn.CreateCommand();
                    c.CommandText = @"SELECT a.Id, t.Id, COALESCE(t.TripReportNumber,'') FROM Attachments a
                        JOIN TripReports t ON t.DeliveryId = a.OwnerId
                        WHERE a.OwnerType = 'Dispatch' AND a.IsVoid = 0
                          AND (SELECT COUNT(*) FROM TripReports x WHERE x.DeliveryId = a.OwnerId) = 1
                          AND NOT EXISTS (SELECT 1 FROM Attachments b WHERE b.OwnerType = 'TripReport' AND b.OwnerId = t.Id AND b.Sha256 = a.Sha256 AND b.IsVoid = 0)";
                    using var r = c.ExecuteReader();
                    while (r.Read()) todo.Add((r.GetInt32(0), r.GetInt32(1), r.GetString(2)));
                }
                foreach (var (attId, tripId, tripNo) in todo)
                {
                    try
                    {
                        using var conn = new SqliteConnection(connectionString);
                        conn.Open();
                        using var u = conn.CreateCommand();
                        u.CommandText = "UPDATE Attachments SET OwnerType = 'TripReport', OwnerId = @t, OwnerRef = @r WHERE Id = @id AND OwnerType = 'Dispatch'";
                        u.Parameters.AddWithValue("@t", tripId); u.Parameters.AddWithValue("@r", tripNo); u.Parameters.AddWithValue("@id", attId);
                        if (u.ExecuteNonQuery() == 1)
                        {
                            moved++;
                            LogAuditTrail("UPDATE", "Attachments", attId, $"Attachment #{attId}", "Owner", "Dispatch", $"TripReport {tripNo}", "File moved from the dispatch to its only trip report");
                        }
                    }
                    catch (Exception ex) { ErrLog.Swallowed(ex); }
                }
            }
            catch (Exception ex) { ErrLog.Error("EnsureTripReportAttachments", ex); }
            return moved;
        }
    }
}
