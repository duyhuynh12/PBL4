using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Master.Agent;

namespace Master.Tasks
{
    public class TaskManager
    {
        private FileTask currentFile;
        private readonly TcpManager tcpClient;

        private readonly Queue<MasterTask> pendingTasks = new Queue<MasterTask>();
        private readonly List<MasterTask> inProgressTasks = new List<MasterTask>();
        private readonly object taskLock = new object();

        public int TotalElementCount { get; private set; } = 0;

        // Kiểm tra xem còn task nào đang chờ không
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

        // Hàm 1: Chia nhỏ file và đưa vào hàng đợi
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

            TotalElementCount = 0;
            string effectiveType = taskType;
            List<string> chunks;

            try
            {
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

                lock (taskLock)
                {
                    foreach (var chunk in chunks)
                        pendingTasks.Enqueue(new MasterTask(effectiveType, chunk));
                }

                return TotalElementCount;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi chia file: {ex.Message}");
                return 0;
            }
        }

        // Hàm 2: Thử giao task cho 1 Agent (Được gọi liên tục bởi Main)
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
                // Upload file lên API
                string url = await PostAPI.PostFileAndGetUrl(task.FilePath);
                if (string.IsNullOrEmpty(url)) throw new Exception("Upload thất bại");

                task.DataUrl = Config.BaseUrl + url;

                // Cập nhật Database: Agent chuyển sang BẬN
                var am = new AgentManager();
                am.AssignTaskToAgent(agent, task);

                // Gửi tin nhắn qua TCP
                string msg = $"Task | {task.TaskType} | {task.DataUrl}";
                tcpClient.SendMessage(agent.Ip, agent.Port, msg);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Lỗi giao task: {ex.Message}");
                // Nếu lỗi thì trả task về hàng đợi để giao cho người khác
                lock (taskLock)
                {
                    inProgressTasks.Remove(task);
                    pendingTasks.Enqueue(task);
                }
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
                    }
                }
            }
        }
    }
}