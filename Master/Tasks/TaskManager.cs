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

        public async Task DistributeAsync(DataTable dtAgents, string TaskType)
        {
            if (currentTask == null)
            {
                MessageBox.Show("Chưa có file dữ liệu để phân chia.",
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            int agentCount = dtAgents.Rows.Count;
            if (agentCount == 0)
            {
                MessageBox.Show("Chưa có agent nào kết nối.",
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            List<string> chunks;

            // 1.Phân chia file theo loại tác vụ
            if (TaskType == "Trung bình cộng")
            {
                chunks = FileSplitter.SplitNumbers(currentTask.FilePath, agentCount);
            }
            else if (TaskType == "Cộng ma trận")
            {
                chunks = FileSplitter.SplitMatrices(currentTask.FilePath, agentCount);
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
                fileUrl = Config.ApiUpload + fileUrl;

                if (string.IsNullOrEmpty(fileUrl))
                {
                    Console.WriteLine($"❌ Lỗi upload file part_{i + 1}");
                    continue;
                }

                // 3️⃣ Tạo chuỗi dữ liệu gửi cho Agent
                string message = $"Task | {TaskType} | {fileUrl}";
                // hoặc dùng JSON:
                // string message = $"{{\"task\": \"{TaskType}\", \"url\": \"{fileUrl}\", \"index\": {i + 1}}}";

                // 4️⃣ Lấy IP & Port của agent và gửi
                string ip = dtAgents.Rows[i]["IP"].ToString();
                int port = int.Parse(dtAgents.Rows[i]["Port"].ToString());

                tcpClient.SendMessage(ip, port, message);
                Console.WriteLine($"✅ Đã gửi task {i + 1}/{agentCount} đến {ip}:{port}");
            }

            Console.WriteLine("🎯 Phân chia và gửi task hoàn tất!");
        }

    }
}
