using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;
namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models
{
    /// <summary>Dec 7: a crew incident report (accident, misconduct, late / no-show, damage, other) filed against one or more drivers / aides.</summary>
    public class CrewIncident
    {
        public int Id { get; set; }
        public string ReportNo { get; set; } = "";
        public DateTime IncidentDate { get; set; } = DateTime.Now;
        public string Type { get; set; } = "";
        public string Description { get; set; } = "";
        public string ActionTaken { get; set; } = "";
        public int DeliveryId { get; set; }
        public string DispatchNumber { get; set; } = "";
        public string Status { get; set; } = "Open";
        public string Resolution { get; set; } = "";
        public DateTime? CompletedAt { get; set; }
        public string CompletedBy { get; set; } = "";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public string CreatedBy { get; set; } = "";
        public List<int> CrewIds { get; set; } = new List<int>();
        public string CrewNames { get; set; } = "";
        public bool IsCompleted => string.Equals(Status, "Completed", StringComparison.OrdinalIgnoreCase);
    }
}
namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database
{
    /// <summary>Tables CrewIncidents and CrewIncidentPeople (created on first use) and the save / complete / read methods.</summary>
    public static partial class MJdatabase
    {
        public static readonly string[] CrewIncidentTypes = { "Accident", "Misconduct", "Late / no-show", "Damage", "Other" };

        public static void EnsureCrewIncidentTables()
        {
            try
            {
                using var conn = new SqliteConnection(connectionString);
                conn.Open();
                using var c = conn.CreateCommand();
                c.CommandText = @"
                    CREATE TABLE IF NOT EXISTS CrewIncidents (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        ReportNo TEXT NOT NULL,
                        IncidentDate TEXT NOT NULL,
                        Type TEXT NOT NULL,
                        Description TEXT NOT NULL,
                        ActionTaken TEXT DEFAULT '',
                        DeliveryId INTEGER NULL,
                        Status TEXT NOT NULL DEFAULT 'Open',
                        Resolution TEXT DEFAULT '',
                        CompletedAt TEXT NULL,
                        CompletedBy TEXT DEFAULT '',
                        CreatedAt TEXT DEFAULT CURRENT_TIMESTAMP,
                        CreatedBy TEXT DEFAULT ''
                    );
                    CREATE TABLE IF NOT EXISTS CrewIncidentPeople (
                        IncidentId INTEGER NOT NULL,
                        CrewId INTEGER NOT NULL,
                        PRIMARY KEY (IncidentId, CrewId)
                    );
                    CREATE INDEX IF NOT EXISTS IX_CrewIncidentPeople_Crew ON CrewIncidentPeople (CrewId);";
                c.ExecuteNonQuery();
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
        }

        private static string NextCrewIncidentNo(SqliteConnection conn, SqliteTransaction tx, int year)
        {
            using var c = conn.CreateCommand();
            c.Transaction = tx;
            c.CommandText = "SELECT ReportNo FROM CrewIncidents WHERE ReportNo LIKE @p";
            c.Parameters.AddWithValue("@p", $"CI-{year}-%");
            int max = 0;
            using var r = c.ExecuteReader();
            while (r.Read()) if (int.TryParse(r.GetString(0).Split('-').Last(), out int n) && n > max) max = n;
            return $"CI-{year}-{max + 1:0000}";
        }

        /// <summary>Saves a new report (Open) or edits an Open one. A Completed report can't be changed. Returns the saved report.</summary>
        public static CrewIncident SaveCrewIncident(CrewIncident ci, IEnumerable<int> crewIds)
        {
            EnsureCrewIncidentTables();
            var ids = crewIds.Where(i => i > 0).Distinct().ToList();
            if (ids.Count == 0) throw new InvalidOperationException("Pick at least one crew member.");
            bool isNew = ci.Id <= 0;
            using var conn = new SqliteConnection(connectionString);
            conn.Open();
            using var tx = conn.BeginTransaction();
            if (!isNew)
            {
                using var chk = conn.CreateCommand();
                chk.Transaction = tx;
                chk.CommandText = "SELECT Status FROM CrewIncidents WHERE Id=@id";
                chk.Parameters.AddWithValue("@id", ci.Id);
                var st = chk.ExecuteScalar() as string;
                if (st == null) throw new InvalidOperationException("That incident report no longer exists.");
                if (string.Equals(st, "Completed", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("A completed incident report is locked and can't be edited.");
            }
            else ci.ReportNo = NextCrewIncidentNo(conn, tx, ci.IncidentDate.Year);
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = isNew
                    ? "INSERT INTO CrewIncidents (ReportNo, IncidentDate, Type, Description, ActionTaken, DeliveryId, Status, CreatedAt, CreatedBy) VALUES (@no, @d, @t, @desc, @act, @del, 'Open', @now, @by)"
                    : "UPDATE CrewIncidents SET IncidentDate=@d, Type=@t, Description=@desc, ActionTaken=@act, DeliveryId=@del WHERE Id=@id";
                cmd.Parameters.AddWithValue("@id", ci.Id);
                cmd.Parameters.AddWithValue("@no", ci.ReportNo);
                cmd.Parameters.AddWithValue("@d", ci.IncidentDate.ToString("yyyy-MM-dd HH:mm"));
                cmd.Parameters.AddWithValue("@t", ci.Type.Trim());
                cmd.Parameters.AddWithValue("@desc", ci.Description.Trim());
                cmd.Parameters.AddWithValue("@act", (ci.ActionTaken ?? "").Trim());
                cmd.Parameters.AddWithValue("@del", ci.DeliveryId > 0 ? ci.DeliveryId : DBNull.Value);
                cmd.Parameters.AddWithValue("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.Parameters.AddWithValue("@by", Who);
                cmd.ExecuteNonQuery();
            }
            if (isNew) { using var idc = conn.CreateCommand(); idc.Transaction = tx; idc.CommandText = "SELECT last_insert_rowid()"; ci.Id = Convert.ToInt32(idc.ExecuteScalar()); ci.Status = "Open"; }
            using (var del = conn.CreateCommand()) { del.Transaction = tx; del.CommandText = "DELETE FROM CrewIncidentPeople WHERE IncidentId=@id"; del.Parameters.AddWithValue("@id", ci.Id); del.ExecuteNonQuery(); }
            foreach (int cid in ids)
            {
                using var ins = conn.CreateCommand();
                ins.Transaction = tx;
                ins.CommandText = "INSERT INTO CrewIncidentPeople (IncidentId, CrewId) VALUES (@i, @c)";
                ins.Parameters.AddWithValue("@i", ci.Id);
                ins.Parameters.AddWithValue("@c", cid);
                ins.ExecuteNonQuery();
            }
            tx.Commit();
            ci.CrewIds = ids;
            LogAuditTrail(isNew ? "ADD" : "UPDATE", "CrewIncidents", ci.Id, ci.ReportNo, "Type", "", ci.Type, $"Crew incident report {ci.ReportNo} {(isNew ? "filed (Open)" : "updated")}: {ci.Type}");
            return ci;
        }

        /// <summary>Sets an Open report to Completed with the resolution, date and user. Locks it. Throws when the resolution is empty or it is already completed.</summary>
        public static void CompleteCrewIncident(int id, string resolution)
        {
            EnsureCrewIncidentTables();
            if (string.IsNullOrWhiteSpace(resolution)) throw new InvalidOperationException("A resolution note is required to complete the report.");
            using var conn = new SqliteConnection(connectionString);
            conn.Open();
            using var c = conn.CreateCommand();
            c.CommandText = "UPDATE CrewIncidents SET Status='Completed', Resolution=@r, CompletedAt=@at, CompletedBy=@by WHERE Id=@id AND Status<>'Completed'";
            c.Parameters.AddWithValue("@r", resolution.Trim());
            c.Parameters.AddWithValue("@at", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            c.Parameters.AddWithValue("@by", Who);
            c.Parameters.AddWithValue("@id", id);
            if (c.ExecuteNonQuery() == 0) throw new InvalidOperationException("The report is already completed (or no longer exists).");
            LogAuditTrail("COMPLETE", "CrewIncidents", id, $"Crew incident #{id}", "Status", "Open", "Completed", "Resolution: " + resolution.Trim());
        }

        /// <summary>Crew incident reports, newest first. crewId &gt; 0 = only those that involve this person.</summary>
        public static List<CrewIncident> GetCrewIncidents(int crewId = 0, int id = 0)
        {
            EnsureCrewIncidentTables();
            var list = new List<CrewIncident>();
            using var conn = new SqliteConnection(connectionString);
            conn.Open();
            using (var c = conn.CreateCommand())
            {
                var where = new List<string>();
                if (crewId > 0) { where.Add("ci.Id IN (SELECT IncidentId FROM CrewIncidentPeople WHERE CrewId=@c)"); c.Parameters.AddWithValue("@c", crewId); }
                if (id > 0) { where.Add("ci.Id=@id"); c.Parameters.AddWithValue("@id", id); }
                c.CommandText = "SELECT ci.Id, ci.ReportNo, ci.IncidentDate, ci.Type, ci.Description, COALESCE(ci.ActionTaken,''), COALESCE(ci.DeliveryId,0), COALESCE(d.DispatchNumber,''), ci.Status, COALESCE(ci.Resolution,''), ci.CompletedAt, COALESCE(ci.CompletedBy,''), ci.CreatedAt, COALESCE(ci.CreatedBy,'') FROM CrewIncidents ci LEFT JOIN Deliveries d ON d.Id = ci.DeliveryId"
                    + (where.Count > 0 ? " WHERE " + string.Join(" AND ", where) : "") + " ORDER BY ci.IncidentDate DESC, ci.Id DESC";
                using var r = c.ExecuteReader();
                while (r.Read())
                    list.Add(new CrewIncident
                    {
                        Id = r.GetInt32(0), ReportNo = r.GetString(1), IncidentDate = ParseDate(r.GetValue(2)) ?? DateTime.Now, Type = r.GetString(3), Description = r.GetString(4), ActionTaken = r.GetString(5),
                        DeliveryId = Convert.ToInt32(r.GetValue(6)), DispatchNumber = r.GetString(7), Status = r.GetString(8), Resolution = r.GetString(9), CompletedAt = ParseDate(r.GetValue(10)),
                        CompletedBy = r.GetString(11), CreatedAt = ParseDate(r.GetValue(12)) ?? DateTime.Now, CreatedBy = r.GetString(13)
                    });
            }
            if (list.Count == 0) return list;
            var people = new Dictionary<int, List<int>>();
            using (var c = conn.CreateCommand())
            {
                c.CommandText = "SELECT IncidentId, CrewId FROM CrewIncidentPeople ORDER BY rowid";
                using var r = c.ExecuteReader();
                while (r.Read()) { int i = r.GetInt32(0); if (!people.TryGetValue(i, out var l)) people[i] = l = new List<int>(); l.Add(r.GetInt32(1)); }
            }
            Dictionary<int, string> names;
            try { names = GetCrews().ToDictionary(x => x.Id, x => x.FullName); } catch { names = new Dictionary<int, string>(); }
            foreach (var ci in list)
            {
                ci.CrewIds = people.TryGetValue(ci.Id, out var l) ? l : new List<int>();
                ci.CrewNames = string.Join("; ", ci.CrewIds.Select(i => names.TryGetValue(i, out var n) ? n : "#" + i));
            }
            return list;
        }
    }
}
