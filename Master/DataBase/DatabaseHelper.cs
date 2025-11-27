using Microsoft.Data.Sqlite;
using System;
using System.IO;

namespace Master
{
    public static class DatabaseHelper
    {
        private static string dbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "master.db");
        public static string ConnectionString = $"Data Source={dbPath}";

        public static void InitializeDatabase()
        {
            using (var connection = new SqliteConnection(ConnectionString))
            {
                connection.Open();
                SqliteCommand command = connection.CreateCommand();

                // Tạo bảng lưu Agent
                command.CommandText = @"
                    CREATE TABLE IF NOT EXISTS Agents (
                        Ip TEXT NOT NULL,
                        Port INTEGER NOT NULL,
                        Status TEXT NOT NULL,
                        LastHeartbeat DATETIME NOT NULL,
                        CurrentTaskId TEXT,
                        PRIMARY KEY (Ip, Port)
                    );";
                command.ExecuteNonQuery();

                // Tạo bảng lưu Task
                command.CommandText = @"
                    CREATE TABLE IF NOT EXISTS Tasks (
                        TaskId TEXT PRIMARY KEY,
                        TaskType TEXT NOT NULL,
                        Status TEXT NOT NULL,
                        FilePath TEXT,
                        DataUrl TEXT,
                        AssignedAgentKey TEXT,
                        Result TEXT
                    );";
                command.ExecuteNonQuery();

                // Reset trạng thái về Dead khi khởi động lại để tránh bị kẹt trạng thái Busy
                command.CommandText = "UPDATE Agents SET Status = 'Dead' WHERE Status != 'Idle'";
                command.ExecuteNonQuery();
            }
        }
    }
}