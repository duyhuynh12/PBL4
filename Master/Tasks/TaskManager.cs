using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Master.Agent;
using Microsoft.Data.Sqlite; 

namespace Master.Tasks
{
    public class TaskManager
    {
        private FileTask currentFile;
        private readonly TcpManager tcpClient;
        public event Action OnAllTasksCompleted;

        private readonly Queue<MasterTask> pendingTasks = new Queue<MasterTask>();
        private readonly List<MasterTask> inProgressTasks = new List<MasterTask>();
        private readonly object taskLock = new object();

        private string connectionString = DatabaseHelper.ConnectionString; // <-- Chuỗi kết nối DB

        public int TotalElementCount { get; private set; } = 0;

        public bool HasPendingTasks
        {
            get { lock (taskLock) return pendingTasks.Count > 0; }
        }

        public TaskManager(TcpManager tcpClient)
        {
            this.tcpClient = tcpClient;
        }

        public void LoadFile(string path)
        {
            currentFile = new FileTask(path);
        }

        // HÀM 1: CHIA FILE VÀ LƯU VÀO DB (INSERT)
        public int SplitAndQueueTasks(int agentCount, string taskType)
        {
            if (currentFile == null)
            {
                MessageBox.Show("Chưa có file dữ liệu."); return 0;
            }

            lock (taskLock)
            {
                pendingTasks.Clear();
                inProgressTasks.Clear();
            }

            // Xóa task cũ trong DB (nếu muốn làm mới mỗi lần chia)
            using (var conn = new SqliteConnection(connectionString))
            {
                conn.Open();
                new SqliteCommand("DELETE FROM Tasks", conn).ExecuteNonQuery();
            }

            TotalElementCount = 0;
            string effectiveType = taskType;
            List<string> chunks;

            try
            {
                // Logic chia file giữ nguyên...
                if (taskType == "SUM_RANGE" || taskType == "AVERAGE_RANGE")
                {
                    var splitResult = FileSplitter.SplitNumbers(currentFile.FilePath, agentCount);
                    chunks = splitResult.chunks;
                    TotalElementCount = splitResult.totalCount;
                    if (taskType == "AVERAGE_RANGE") effectiveType = "SUM_RANGE";
                }
                else if (taskType == "SUM_ALL_MATRICES")
                {
                    chunks = FileSplitter.SplitMatrices(currentFile.FilePath, agentCount);
                }
                else
                {
                    throw new InvalidOperationException("Loại task không hợp lệ.");
                }

                using (var conn = new SqliteConnection(connectionString))
                {
                    conn.Open();
                    var transaction = conn.BeginTransaction(); // Dùng Transaction cho nhanh

                    foreach (var chunk in chunks)
                    {
                        var task = new MasterTask(effectiveType, chunk);

                        // 1. Thêm vào Queue (RAM)
                        lock (taskLock) pendingTasks.Enqueue(task);

                        // 2. Thêm vào SQLite (Disk)
                        var cmd = conn.CreateCommand();
                        cmd.CommandText = @"
                            INSERT INTO Tasks (TaskId, TaskType, Status, FilePath)
                            VALUES ($id, $type, 'Pending', $path)";
                        cmd.Parameters.AddWithValue("$id", task.TaskId);
                        cmd.Parameters.AddWithValue("$type", task.TaskType);
                        cmd.Parameters.AddWithValue("$path", task.FilePath);
                        cmd.Transaction = transaction;
                        cmd.ExecuteNonQuery();
                    }
                    transaction.Commit();
                }

                return TotalElementCount;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi chia file: {ex.Message}");
                return 0;
            }
        }

        // HÀM 2: GIAO TASK VÀ CẬP NHẬT DB (UPDATE)
        public async Task TryAssignTask(AgentInfo agent)
        {
            MasterTask task = null;
            lock (taskLock)
            {
                if (pendingTasks.Count > 0)
                {
                    task = pendingTasks.Dequeue();
                    inProgressTasks.Add(task);
                }
            }

            if (task == null) return;

            try
            {
                string url = await PostAPI.PostFileAndGetUrl(task.FilePath);
                if (string.IsNullOrEmpty(url)) throw new Exception("Upload thất bại");

                task.DataUrl = Config.BaseUrl + url;

                // Cập nhật Agent DB
                var am = new AgentManager();
                am.AssignTaskToAgent(agent, task);

                // Cập nhật Task DB: Status -> InProgress
                using (var conn = new SqliteConnection(connectionString))
                {
                    conn.Open();
                    var cmd = conn.CreateCommand();
                    cmd.CommandText = "UPDATE Tasks SET Status = 'InProgress', DataUrl = $url, AssignedAgentKey = $agent WHERE TaskId = $id";
                    cmd.Parameters.AddWithValue("$url", task.DataUrl);
                    cmd.Parameters.AddWithValue("$agent", agent.GetKey());
                    cmd.Parameters.AddWithValue("$id", task.TaskId);
                    cmd.ExecuteNonQuery();
                }

                string msg = $"Task | {task.TaskType} | {task.DataUrl}";
                tcpClient.SendMessage(agent.Ip, agent.Port, msg);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Lỗi giao task: {ex.Message}");
                lock (taskLock)
                {
                    inProgressTasks.Remove(task);
                    pendingTasks.Enqueue(task);
                }
                var am = new AgentManager();
                am.SetAgentIdle(agent.Ip, agent.Port);
            }
        }

      
        public void CompleteTask(string agentIp, int agentPort, string result)
        {
            // Tìm task mà agent này đang làm (đơn giản hóa bằng cách check InProgress)
            // Trong thực tế nên lưu TaskId vào AgentInfo để tìm chính xác hơn
            // Ở đây ta update DB dựa trên AgentKey

            using (var conn = new SqliteConnection(connectionString))
            {
                conn.Open();
                var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    UPDATE Tasks 
                    SET Status = 'Completed', Result = $res 
                    WHERE AssignedAgentKey = $agent AND Status = 'InProgress'";

                cmd.Parameters.AddWithValue("$res", result);
                cmd.Parameters.AddWithValue("$agent", $"{agentIp}:{agentPort}");
                cmd.ExecuteNonQuery();
            }
        }

        public void RequeueTasks(List<MasterTask> tasks)
        {
            lock (taskLock)
            {
                foreach (var task in tasks)
                {
                    if (inProgressTasks.Contains(task))
                    {
                        inProgressTasks.Remove(task);
                        pendingTasks.Enqueue(task);

                        // Cập nhật DB lại thành Pending
                        using (var conn = new SqliteConnection(connectionString))
                        {
                            conn.Open();
                            var cmd = conn.CreateCommand();
                            cmd.CommandText = "UPDATE Tasks SET Status = 'Pending', AssignedAgentKey = NULL WHERE TaskId = $id";
                            cmd.Parameters.AddWithValue("$id", task.TaskId);
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
            }
        }
    }
}