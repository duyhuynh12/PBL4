using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.ProgressBar;

namespace Master.Tasks
{
    public class TaskManager
    {
        private FileTask currentTask;
        private readonly TcpManager tcpClient; // dùng để gửi

        public TaskManager(TcpManager tcpClient)
        {
            this.tcpClient = tcpClient;
        }

        // Load file từ Form1
        public void LoadFile(string path)
        {
            currentTask = new FileTask(path);
        }

        // Phân chia và gửi đến các agent

        public async Task DistributeAsync(int agentCount, string TaskType, DataTable dtAgents)
        {
            if (currentTask == null)
            {
                MessageBox.Show("Chưa có file dữ liệu để phân chia.",
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (agentCount == 0)
            {
                MessageBox.Show("Chưa chọn Agent để gửi.",
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            List<string> chunks;

            // 1.Phân chia file theo loại tác vụ
            if (TaskType == "SUM_RANGE")
            {
                chunks = FileSplitter.SplitNumbers(currentTask.FilePath, agentCount);
            }
            else if (TaskType == "SUM_ALL_MATRICES")
            {
                chunks = FileSplitter.SplitMatrices(currentTask.FilePath, agentCount);
            }
            else if (TaskType == "AVERAGE_RANGE")
            {
                chunks = FileSplitter.SplitNumbers(currentTask.FilePath, agentCount);
                TaskType = "SUM_RANGE"; // Gửi SUM_RANGE cho agent, sau đó master sẽ chia trung bình
            }
            else
            {
                throw new InvalidOperationException("Loại task không hợp lệ.");
            }

            // 2️. Lưu từng phần tạm và upload lên server
            for (int i = 0; i < agentCount; i++)
            {
                // Ghi nội dung từng chunk ra file tạm
                string filePath = Path.Combine(Path.GetTempPath(), $"part_{i + 1}.txt");
                File.WriteAllText(filePath, chunks[i]);

                // Upload file -> nhận URL trả về từ Django
                string fileUrl = await PostAPI.PostFileAndGetUrl(filePath);
                fileUrl = Config.BaseUrl + fileUrl;

                if (string.IsNullOrEmpty(fileUrl))
                {
                    Console.WriteLine($"❌ Lỗi upload file part_{i + 1}");
                    continue;
                }

                // 3️⃣ Tạo chuỗi dữ liệu gửi cho Agent
                string message = $"Task | {TaskType} | {fileUrl}";
                // 4️⃣ Lấy IP & Port của agent và gửi
                string ip = dtAgents.Rows[i]["IP"].ToString();
                int port = int.Parse(dtAgents.Rows[i]["Port"].ToString());
                // 5 Gửi xong thì đánh dấu là đang chạy busy
                dtAgents.Rows[i]["Status"] = "Busy";
                tcpClient.SendMessage(ip, port, message);
                Console.WriteLine($"✅ Đã gửi task {i + 1}/{agentCount} đến {ip}:{port}");
            }

            Console.WriteLine("🎯 Phân chia và gửi task hoàn tất!");
        }

    }
}
