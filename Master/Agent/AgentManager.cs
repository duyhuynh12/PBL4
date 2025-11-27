using System;
using System.Collections.Generic;
using Master.Agent;
using Master.Tasks;
using Microsoft.Data.Sqlite;

namespace Master.Agent
{
    public class AgentManager
    {
        private string connectionString = DatabaseHelper.ConnectionString;

        // Hàm hỗ trợ đọc dữ liệu từ SQL ra Object
        private AgentInfo MapReaderToAgent(SqliteDataReader reader)
        {
            var agent = new AgentInfo(
                reader["Ip"].ToString(),
                Convert.ToInt32(reader["Port"])
            );
            agent.Status = (AgentStatus)Enum.Parse(typeof(AgentStatus), reader["Status"].ToString());
            agent.LastHeartbeat = Convert.ToDateTime(reader["LastHeartbeat"]);
            return agent;
        }

        public List<AgentInfo> GetAllAgents()
        {
            var agents = new List<AgentInfo>();
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = "SELECT Ip, Port, Status, LastHeartbeat FROM Agents";
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read()) agents.Add(MapReaderToAgent(reader));
                }
            }
            return agents;
        }

        public AgentInfo GetIdleAgent()
        {
            AgentInfo agent = null;
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                // Tìm Agent đang Rảnh và còn "sống" (có nhịp tim trong 45s gần nhất)
                command.CommandText = @"
                    SELECT * FROM Agents 
                    WHERE Status = 'Idle' AND LastHeartbeat > $timeout 
                    LIMIT 1";
                command.Parameters.AddWithValue("$timeout", DateTime.Now.AddSeconds(-45));

                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read()) agent = MapReaderToAgent(reader);
                }
            }
            return agent;
        }

        public void RegisterAgent(string ip, int port)
        {
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = @"
                    INSERT OR REPLACE INTO Agents (Ip, Port, Status, LastHeartbeat)
                    VALUES ($ip, $port, 'Idle', $time)";
                command.Parameters.AddWithValue("$ip", ip);
                command.Parameters.AddWithValue("$port", port);
                command.Parameters.AddWithValue("$time", DateTime.Now);
                command.ExecuteNonQuery();
            }
        }

        public void UpdateHeartbeat(string ip, int port)
        {
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = "UPDATE Agents SET LastHeartbeat = $time WHERE Ip = $ip AND Port = $port";
                command.Parameters.AddWithValue("$time", DateTime.Now);
                command.Parameters.AddWithValue("$ip", ip);
                command.Parameters.AddWithValue("$port", port);
                command.ExecuteNonQuery();
            }
        }

        // Cập nhật trạng thái BẬN khi giao việc
        public void AssignTaskToAgent(AgentInfo agent, MasterTask task)
        {
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = "UPDATE Agents SET Status = 'Busy', CurrentTaskId = $tid WHERE Ip = $ip AND Port = $port";
                command.Parameters.AddWithValue("$tid", task.TaskId);
                command.Parameters.AddWithValue("$ip", agent.Ip);
                command.Parameters.AddWithValue("$port", agent.Port);
                command.ExecuteNonQuery();
            }
        }

        // Cập nhật trạng thái RẢNH khi xong việc
        public void SetAgentIdle(string ip, int port)
        {
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = "UPDATE Agents SET Status = 'Idle', CurrentTaskId = NULL WHERE Ip = $ip AND Port = $port";
                command.Parameters.AddWithValue("$ip", ip);
                command.Parameters.AddWithValue("$port", port);
                command.ExecuteNonQuery();
            }
        }

        public void RemoveAgent(string ip, int port)
        {
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = "DELETE FROM Agents WHERE Ip = $ip AND Port = $port";
                command.Parameters.AddWithValue("$ip", ip);
                command.Parameters.AddWithValue("$port", port);
                command.ExecuteNonQuery();
            }
        }
    }
}