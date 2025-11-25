using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Master.Agent;
using System.Collections.Generic;

namespace Master.Tasks
{
    public class TaskManager
    {
        private FileTask currentFile;
        private readonly TcpManager tcpClient;
        public event Action OnAllTasksCompleted;


        private readonly Queue<MasterTask> pendingTasks = new Queue<MasterTask>();
        private readonly List<MasterTask> inProgressTasks = new List<MasterTask>();

        public int TotalElementCount { get; private set; } = 0; // Để tính AVERAGE
        public bool HasPendingTasks
        {
            get
            {
                lock (pendingTasks)
                {
                    return pendingTasks.Count > 0;
                }
            }
        }


        public TaskManager(TcpManager tcpClient)
        {
            this.tcpClient = tcpClient;
        }

        public void LoadFile(string path)
        {
            currentFile = new FileTask(path);
        }



        public int SplitAndQueueTasks(int agentCount, string taskType)
        {
            if (currentFile == null)
            {
                MessageBox.Show("Chưa có file dữ liệu."); return 0;
            }
            if (agentCount == 0)
            {
                MessageBox.Show("Không có Agent nào rảnh."); return 0;
            }

            // Xóa các task cũ
            pendingTasks.Clear();
            TotalElementCount = 0;
            string effectiveTaskType = taskType;

            List<string> chunks;

            if (taskType == "SUM_RANGE" || taskType == "AVERAGE_RANGE")
            {
                var splitResult = FileSplitter.SplitNumbers(currentFile.FilePath, agentCount);
                chunks = splitResult.chunks;
                TotalElementCount = splitResult.totalCount; // <-- "Nhớ" lại tổng số
                if (taskType == "AVERAGE_RANGE")
                {
                    effectiveTaskType = "SUM_RANGE"; // Agent vẫn tính SUM
                }
            }
            else if (taskType == "SUM_ALL_MATRICES")
            {
                chunks = FileSplitter.SplitMatrices(currentFile.FilePath, agentCount);
            }
            else
            {
                throw new InvalidOperationException("Loại task không hợp lệ.");
            }

            // Tạo các MasterTask và đưa vào hàng đợi
            foreach (var chunk in chunks)
            {
                pendingTasks.Enqueue(new MasterTask(effectiveTaskType, chunk));
            }

            Console.WriteLine($"Đã chia file thành {pendingTasks.Count} task con.");
            return TotalElementCount;
        }

     
        public async Task TryAssignTask(AgentInfo agent)
        {
            MasterTask taskToAssign = null;
            lock (pendingTasks)
            {
                if (pendingTasks.Count > 0)
                {
                    taskToAssign = pendingTasks.Dequeue(); // Lấy task ra khỏi hàng đợi
                    inProgressTasks.Add(taskToAssign); // Chuyển sang đang xử lý
                }
            }

            if (taskToAssign == null) return; // Hết task

            try
            {
                // 1. Upload file chunk
                string fileUrl = await PostAPI.PostFileAndGetUrl(taskToAssign.FilePath);
                if (string.IsNullOrEmpty(fileUrl)) throw new Exception("Upload file thất bại");

                taskToAssign.DataUrl = Config.BaseUrl + fileUrl;

                // 2. Gán task cho Agent
                agent.AssignTask(taskToAssign);

                // 3. Gửi tin nhắn
                string message = $"Task | {taskToAssign.TaskType} | {taskToAssign.DataUrl}";
                tcpClient.SendMessage(agent.Ip, agent.Port, message);

                Console.WriteLine($"Đã gửi task {taskToAssign.TaskId} đến {agent.GetKey()}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Lỗi khi gán task {taskToAssign.TaskId}: {ex.Message}");
                // Gặp lỗi, trả task lại hàng đợi
                RequeueTasks(new List<MasterTask> { taskToAssign });
            }
        }

       
        public void RequeueTasks(List<MasterTask> tasks)
        {
            lock (pendingTasks)
            {
                foreach (var task in tasks)
                {
                    inProgressTasks.Remove(task);
                    pendingTasks.Enqueue(task); // Đưa trở lại đầu hàng đợi
                }
            }
        }
    }
}