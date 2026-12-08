using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database
{
    /// <summary>Reassign only: change just the truck, or just the driver / aides, of one order. Nothing else on the order is rewritten.</summary>
    public static partial class MJdatabase
    {
        /// <summary>Puts another truck on the order. Returns null when saved, otherwise the reason it was refused (nothing changed).</summary>
        public static string? ReassignDeliveryTruck(int deliveryId, int newTruckId)
        {
            var d = GetDeliveryById(deliveryId);
            if (d == null) return "This order no longer exists.";
            if (d.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase) || d.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
                return "A finished order's truck can't be changed.";
            if (newTruckId <= 0) return "Pick a truck first.";
            if (newTruckId == d.TruckId) return "Pick a different truck first.";
            var aides = AideIdList(d.AideIds);
            if (d.AideId > 0 && !aides.Contains(d.AideId)) aides.Add(d.AideId);
            string? conflict = ValidateDispatchConflict(deliveryId, newTruckId, d.DriverId, aides, d.DispatchDate);
            if (!string.IsNullOrEmpty(conflict)) return conflict;

            using var conn = new SqliteConnection(connectionString);
            conn.Open();
            using var tx = conn.BeginTransaction();
            string info;
            try
            {
                using (var q = conn.CreateCommand())
                {
                    q.Transaction = tx;
                    q.CommandText = "SELECT COALESCE(PlateNumber,''), COALESCE(TruckType,'') FROM Trucks WHERE Id=@id";
                    q.Parameters.AddWithValue("@id", newTruckId);
                    using var r = q.ExecuteReader();
                    if (!r.Read()) return "That truck no longer exists.";
                    info = $"{r.GetString(0)} ({r.GetString(1)})";
                }
                using (var u = conn.CreateCommand())
                {
                    u.Transaction = tx;
                    u.CommandText = "UPDATE Deliveries SET TruckId=@t, TruckInfo=@i WHERE Id=@id";
                    u.Parameters.AddWithValue("@t", newTruckId);
                    u.Parameters.AddWithValue("@i", info);
                    u.Parameters.AddWithValue("@id", deliveryId);
                    u.ExecuteNonQuery();
                }
                ReconcileResourceStatuses(conn, tx);
                tx.Commit();
            }
            catch { tx.Rollback(); throw; }
            try
            {
                LogAuditTrail("UPDATE", "Deliveries", deliveryId, d.DispatchNumber, "Truck", d.TruckInfo, info, $"Dispatch #{d.DispatchNumber} truck reassigned from {d.TruckInfo} to {info}");
                EventNotificationService.Publish("Trip Updated", $"Dispatch #{d.DispatchNumber} now uses {info}", ToastType.Success);
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
            return null;
        }

        /// <summary>Puts another driver and / or aides on the order. Returns null when saved, otherwise the reason it was refused (nothing changed).</summary>
        public static string? ReassignDeliveryCrew(int deliveryId, int driverId, List<int> aideIds)
        {
            var d = GetDeliveryById(deliveryId);
            if (d == null) return "This order no longer exists.";
            if (d.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase) || d.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
                return "A finished order's crew can't be changed.";
            if (driverId <= 0) return "Pick a driver first.";
            aideIds = (aideIds ?? new List<int>()).Where(a => a > 0).ToList();
            if (aideIds.Count == 0) return "Please assign at least 1 aide / helper to this trip. Every driver needs an aide.";
            if (aideIds.Count > MaxAidesPerOrder) return $"Maximum of {MaxAidesPerOrder} Aides allowed per Loading Schedule.";
            var oldAides = AideIdList(d.AideIds);
            if (d.AideId > 0 && !oldAides.Contains(d.AideId)) oldAides.Add(d.AideId);
            if (d.DriverId == driverId && oldAides.OrderBy(x => x).SequenceEqual(aideIds.OrderBy(x => x))) return "Pick a different driver or aide first.";
            string? conflict = ValidateDispatchConflict(deliveryId, d.TruckId, driverId, aideIds, d.DispatchDate);
            if (!string.IsNullOrEmpty(conflict)) return conflict;

            using var conn = new SqliteConnection(connectionString);
            conn.Open();
            using var tx = conn.BeginTransaction();
            string driverName; var aideNames = new List<string>();
            try
            {
                string Name(int id)
                {
                    using var q = conn.CreateCommand();
                    q.Transaction = tx;
                    q.CommandText = "SELECT FullName FROM Crews WHERE Id=@id";
                    q.Parameters.AddWithValue("@id", id);
                    return q.ExecuteScalar()?.ToString() ?? "";
                }
                driverName = Name(driverId);
                if (driverName.Length == 0) return "That driver no longer exists.";
                foreach (int a in aideIds) { var n = Name(a); if (n.Length == 0) return "An aide no longer exists."; aideNames.Add(n); }
                using (var u = conn.CreateCommand())
                {
                    u.Transaction = tx;
                    u.CommandText = "UPDATE Deliveries SET DriverId=@dr, DriverName=@drn, AideId=@a, AideName=@an, AideIds=@aids, AideNames=@ans WHERE Id=@id";
                    u.Parameters.AddWithValue("@dr", driverId);
                    u.Parameters.AddWithValue("@drn", driverName);
                    u.Parameters.AddWithValue("@a", aideIds[0]);
                    u.Parameters.AddWithValue("@an", aideNames[0]);
                    u.Parameters.AddWithValue("@aids", string.Join(",", aideIds));
                    u.Parameters.AddWithValue("@ans", string.Join(", ", aideNames));
                    u.Parameters.AddWithValue("@id", deliveryId);
                    u.ExecuteNonQuery();
                }
                ReconcileResourceStatuses(conn, tx);
                tx.Commit();
            }
            catch { tx.Rollback(); throw; }
            try
            {
                string was = $"{d.DriverName} / {(string.IsNullOrWhiteSpace(d.AideNames) ? d.AideName : d.AideNames)}";
                string now = $"{driverName} / {string.Join(", ", aideNames)}";
                LogAuditTrail("UPDATE", "Deliveries", deliveryId, d.DispatchNumber, "Crew", was, now, $"Dispatch #{d.DispatchNumber} driver / aides reassigned from {was} to {now}");
                EventNotificationService.Publish("Trip Updated", $"Dispatch #{d.DispatchNumber} crew changed to {now}", ToastType.Success);
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
            return null;
        }
    }
}
