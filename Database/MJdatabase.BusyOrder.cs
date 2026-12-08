using System;
using Microsoft.Data.Sqlite;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database
{
    public static partial class MJdatabase
    {
        /// <summary>The open dispatch (Id, number) that is holding a truck. Same rule as IsTruckOnActiveTrip. Null when the truck is free.</summary>
        public static (int Id, string Number)? FindOpenOrderOfTruck(int truckId)
            => FindOpenOrder("TruckId = @rid", truckId, null);

        /// <summary>The open dispatch (Id, number) that holds a crew member, as the driver or as an aide (AideId or AideIds). Null when free.</summary>
        public static (int Id, string Number)? FindOpenOrderOfCrew(int crewId)
            => FindOpenOrder($"(DriverId = @rid OR AideId = @rid OR {AideIdsContainsSql})", crewId, crewId.ToString());

        private static (int Id, string Number)? FindOpenOrder(string where, int id, string? aideToken)
        {
            if (id <= 0) return null;
            using var conn = new SqliteConnection(connectionString);
            conn.Open();
            var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT Id, COALESCE(DispatchNumber,''), Status, DispatchDate, COALESCE(DepartureTime,'') FROM Deliveries WHERE {where} AND Status IN {ActiveDeliveryStatusesSql} ORDER BY DispatchDate, Id";
            cmd.Parameters.AddWithValue("@rid", id);
            if (aideToken != null) cmd.Parameters.AddWithValue("@aidToken", aideToken);
            using var rd = cmd.ExecuteReader();
            var now = DateTime.Now;
            while (rd.Read())
                if (HoldsResourcesRow(rd.GetString(2), rd.IsDBNull(3) ? null : rd.GetValue(3)?.ToString(), rd.GetString(4), now))
                    return (rd.GetInt32(0), rd.GetString(1));
            return null;
        }
    }
}
