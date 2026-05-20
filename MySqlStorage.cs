using System;
using System.Collections.Generic;
using MySql.Data.MySqlClient;
using Logger = Rocket.Core.Logging.Logger;

namespace Teleportation2
{
    // MySQL-backed storage. Schema is auto-created on construction:
    //   CREATE TABLE IF NOT EXISTS <TableName> (
    //     OwnerId  BIGINT UNSIGNED NOT NULL,
    //     TargetId BIGINT UNSIGNED NOT NULL,
    //     PRIMARY KEY (OwnerId, TargetId)
    //   )
    // Connection is opened on demand for every call and closed afterwards.
    public class MySqlStorage : IStorage
    {
        private readonly string _conn;
        private readonly string _table;

        public MySqlStorage(string connectionString, string tableName)
        {
            _conn = connectionString;
            _table = SanitizeTable(tableName);
            EnsureSchema();
        }

        // Only allow simple identifiers in the table name to avoid SQL injection
        // via the configuration file.
        private static string SanitizeTable(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "TPAStore";
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (char c in raw)
                if (char.IsLetterOrDigit(c) || c == '_') sb.Append(c);
            return sb.Length == 0 ? "TPAStore" : sb.ToString();
        }

        private void EnsureSchema()
        {
            try
            {
                using (MySqlConnection c = new MySqlConnection(_conn))
                {
                    c.Open();
                    string sql = "CREATE TABLE IF NOT EXISTS `" + _table + "` ("
                        + "`OwnerId` BIGINT UNSIGNED NOT NULL,"
                        + "`TargetId` BIGINT UNSIGNED NOT NULL,"
                        + "PRIMARY KEY (`OwnerId`, `TargetId`)"
                        + ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";
                    using (MySqlCommand cmd = new MySqlCommand(sql, c)) cmd.ExecuteNonQuery();
                }
                Logger.Log("[Teleportation2] MySQL table '" + _table + "' ready.");
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, "[Teleportation2] EnsureSchema failed for table " + _table);
            }
        }

        public bool Add(ulong owner, ulong target)
        {
            try
            {
                using (MySqlConnection c = new MySqlConnection(_conn))
                {
                    c.Open();
                    // INSERT IGNORE returns rows affected = 0 if duplicate
                    using (MySqlCommand cmd = new MySqlCommand(
                        "INSERT IGNORE INTO `" + _table + "` (OwnerId, TargetId) VALUES (@o, @t);", c))
                    {
                        cmd.Parameters.AddWithValue("@o", owner);
                        cmd.Parameters.AddWithValue("@t", target);
                        return cmd.ExecuteNonQuery() > 0;
                    }
                }
            }
            catch (Exception ex) { Logger.LogException(ex, "[Teleportation2] MySQL Add"); return false; }
        }

        public bool Remove(ulong owner, ulong target)
        {
            try
            {
                using (MySqlConnection c = new MySqlConnection(_conn))
                {
                    c.Open();
                    using (MySqlCommand cmd = new MySqlCommand(
                        "DELETE FROM `" + _table + "` WHERE OwnerId=@o AND TargetId=@t;", c))
                    {
                        cmd.Parameters.AddWithValue("@o", owner);
                        cmd.Parameters.AddWithValue("@t", target);
                        return cmd.ExecuteNonQuery() > 0;
                    }
                }
            }
            catch (Exception ex) { Logger.LogException(ex, "[Teleportation2] MySQL Remove"); return false; }
        }

        public bool Contains(ulong owner, ulong target)
        {
            try
            {
                using (MySqlConnection c = new MySqlConnection(_conn))
                {
                    c.Open();
                    using (MySqlCommand cmd = new MySqlCommand(
                        "SELECT 1 FROM `" + _table + "` WHERE OwnerId=@o AND TargetId=@t LIMIT 1;", c))
                    {
                        cmd.Parameters.AddWithValue("@o", owner);
                        cmd.Parameters.AddWithValue("@t", target);
                        object r = cmd.ExecuteScalar();
                        return r != null;
                    }
                }
            }
            catch (Exception ex) { Logger.LogException(ex, "[Teleportation2] MySQL Contains"); return false; }
        }

        public List<ulong> List(ulong owner)
        {
            List<ulong> result = new List<ulong>();
            try
            {
                using (MySqlConnection c = new MySqlConnection(_conn))
                {
                    c.Open();
                    using (MySqlCommand cmd = new MySqlCommand(
                        "SELECT TargetId FROM `" + _table + "` WHERE OwnerId=@o;", c))
                    {
                        cmd.Parameters.AddWithValue("@o", owner);
                        using (MySqlDataReader r = cmd.ExecuteReader())
                            while (r.Read()) result.Add(Convert.ToUInt64(r["TargetId"]));
                    }
                }
            }
            catch (Exception ex) { Logger.LogException(ex, "[Teleportation2] MySQL List"); }
            return result;
        }
    }
}
