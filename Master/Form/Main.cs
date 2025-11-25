using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Master.Agent;
using Master.Tasks; 
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text;

namespace Master
{
    public partial class Main : Form
    {
        
        private TcpManager tcpManager;
        private AgentManager agentManager; // <-- Nguồn dữ liệu chính
        private TaskManager taskManager;

        private DataTable dtAgents; // <-- Chỉ dùng để hiển thị (View)
        private string selectedFilePath;
        private int sum = 0;
        private string currentSentTaskType = "";
        private int totalTasksSent = 0;
        private int tasksCompleted = 0;
        private int[] resultVector = null;
        private int totalNumber =0;

        public Main()
        {
            InitializeComponent();

            // Khởi tạo DataTable (View)
            dtAgents = new DataTable();
            dtAgents.Columns.Add("IP");
            dtAgents.Columns.Add("Status");
            dtAgents.Columns.Add("Port");
            dgvList.DataSource = dtAgents;

            // Khởi tạo các Manager (Logic)
            tcpManager = new TcpManager();
            agentManager = new AgentManager();
            taskManager = new TaskManager(tcpManager);
        }

        private async void Form1_Load(object sender, EventArgs e)
        {
            ccbOption.Items.AddRange(new string[]
            {
                "SUM_RANGE",
                "AVERAGE_RANGE",
                "SUM_ALL_MATRICES",
            });
            ccbOption.SelectedIndex = 0;
            string localIP = PostAPI.GetLocalIPAddress();
            txtIP.Text = localIP;
            txtPort.Text = Config.TcpPort.ToString();

            // Đăng ký các sự kiện
            tcpManager.OnClientConnected += HandleClientConnected;
            tcpManager.OnClientDisconnected += HandleClientDisconnected;
            tcpManager.OnMessageReceived += HandleMessage;
            taskManager.OnAllTasksCompleted += HandleAllTasksCompleted;

            await PostAPI.PostServerInfo(localIP);
            tcpManager.Start(Config.TcpPort);

           
            _ = Task.Run(CheckForDeadAgentsLoop); // Vòng lặp kiểm tra Agent chết
            _ = Task.Run(TaskAssignmentLoop);   // Vòng lặp giao task
        }


        private async Task TaskAssignmentLoop()
        {
            while (true)
            {
                try
                {
                    // Lấy tất cả agent rảnh
                    var idleAgents = agentManager.GetAllAgents()
                        .Where(a => a.Status == AgentStatus.Idle &&
                                    a.Status != AgentStatus.Dead)
                        .ToList();

                    foreach (var agent in idleAgents)
                    {
                        // Nếu hết task thì thôi khỏi gán tiếp
                        if (!taskManager.HasPendingTasks) break;

                        await taskManager.TryAssignTask(agent);

                        if (agent.Status == AgentStatus.Busy)
                        {
                            this.Invoke((MethodInvoker)RefreshAgentGrid);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Lỗi vòng lặp gán task: {ex.Message}");
                }

                await Task.Delay(500); // delay nhẹ thôi
            }
        }



        private async Task CheckForDeadAgentsLoop()
        {
            while (true)
            {
                await Task.Delay(15000); // Kiểm tra mỗi 15 giây
                try
                {
                    var tasksToReassign = agentManager.FindAndKillDeadAgents(30); // 30s là chết

                    if (tasksToReassign.Any())
                    {
                        taskManager.RequeueTasks(tasksToReassign);
                        this.Invoke((MethodInvoker)RefreshAgentGrid);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Lỗi vòng lặp kiểm tra Agent chết: {ex.Message}");
                }
            }
        }

        
        private void RefreshAgentGrid()
        {
            if (InvokeRequired)
            {
                Invoke(new Action(RefreshAgentGrid));
                return;
            }

            dtAgents.Rows.Clear();
            var agents = agentManager.GetAllAgents();
            foreach (var agent in agents)
            {
                dtAgents.Rows.Add(agent.Ip, agent.Status.ToString(), agent.Port.ToString());
            }
        }

        

        private void HandleClientConnected(string ip, int port)
        {
            Console.WriteLine($"CONNECTED: {ip}:{port}");
            // (Không làm gì ở đây, đợi Agent gửi REGISTER)
        }

        private void HandleClientDisconnected(string ip, int port)
        {
            Console.WriteLine($"DISCONNECTED: {ip}:{port}");
            var agent = agentManager.RemoveAgent(ip, port);
            if (agent != null && agent.CurrentTask != null)
            {
                // Nếu Agent bị ngắt kết nối đột ngột khi đang làm task
                taskManager.RequeueTasks(new List<MasterTask> { agent.CurrentTask });
            }
            this.Invoke((MethodInvoker)RefreshAgentGrid);
        }

        private void HandleMessage(string ip, int port, string msg)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => HandleMessage(ip, port, msg)));
                return;
            }
            string[] parts = msg.Split(new[] { '|' }, 2);
            string command = parts[0].Trim();
            var agent = agentManager.GetAgent(ip, port);

            switch (command.ToUpper())
            {
                case "REGISTER":
                    listBox1.Items.Add($"[{ip}:{port}] -> Gửi REGISTER.");
                    agentManager.AddAgent(ip, port);
                    RefreshAgentGrid();
                    break;

                case "HEARTBEAT":
                    agentManager.UpdateHeartbeat(ip, port);
                    break;

                case "RESULT":
                    if (parts.Length > 1 && agent != null && agent.Status == AgentStatus.Busy)
                    {
                        string resultValue = parts[1].Trim();

                        // 1. Xử lý LỖI CHUNG (Nếu Agent trả về ERROR, ta xử lý trước)
                        if (resultValue.StartsWith("ERROR:"))
                        {
                            listBox1.Items.Add($"[{ip}:{port}] -> LỖI: {resultValue}");
                            taskManager.RequeueTasks(new List<MasterTask> { agent.CurrentTask });
                        }
                        else if (currentSentTaskType == "SUM_RANGE" || currentSentTaskType == "AVERAGE_RANGE")
                        {
                            // Xử lý kết quả là MỘT SỐ NGUYÊN
                            int temp = 0;
                            int.TryParse(resultValue, out temp);
                            sum += temp;
                            listBox1.Items.Add($"[{ip}:{port}] → {resultValue}");

                            tasksCompleted++;
                        }
                        else if (currentSentTaskType == "SUM_ALL_MATRICES")
                        {
                            // Xử lý kết quả là CHUỖI MA TRẬN: "1 2 3|4 5 6|7 8 9"

                            // A. IN CHUỖI MA TRẬN VÀO LISTBOX1
                            listBox1.Items.Add($"[{ip}:{port}] → Ma trận: {resultValue}");

                            // Chuyển chuỗi "1 2 3|4 5 6|7 8 9" thành mảng số
                            int[] arr = resultValue
                                .Replace("|", " ")
                                .Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                                .Select(int.Parse)
                                .ToArray();

                            // Lần đầu nhận kết quả → khởi tạo mảng tổng
                            if (resultVector == null)
                            {
                                resultVector = new int[arr.Length];
                            }

                            // CỘNG DỒN MẢNG
                            for (int i = 0; i < arr.Length; i++)
                            {
                                resultVector[i] += arr[i];
                            }
                            tasksCompleted++;
                        }

                        // Set Agent về Idle sau khi xử lý kết quả (trừ khi là lỗi, nhưng agent.CompleteTask() vẫn cần gọi)
                        agent.CompleteTask();
                        RefreshAgentGrid();

                        // 2. KIỂM TRA HOÀN THÀNH TỔNG THỂ (Đặt ngoài khối if/else if)
                        if (tasksCompleted == totalTasksSent && totalTasksSent > 0)
                        {
                            HandleAllTasksCompleted();
                        }
                    }
                    break;

                case "DISCONNECT":
                    listBox1.Items.Add($"[{ip}:{port}] -> Gửi DISCONNECT.");
                    HandleClientDisconnected(ip, port);
                    break;

                default:
                    listBox1.Items.Add($"[{ip}:{port}] -> Tin nhắn lạ: {msg}");
                    break;
            }
        }

        private void HandleAllTasksCompleted()
        {
            // Đảm bảo cập nhật UI trên luồng chính
            if (InvokeRequired)
            {
                Invoke(new Action(HandleAllTasksCompleted));
                return;
            }

            // Tính toán kết quả cuối cùng và hiển thị
            double finalResult;
            string resultText;

            if (currentSentTaskType == "AVERAGE_RANGE")
            {
                // Tính trung bình: Tổng chia cho tổng số lượng task (phần dữ liệu đã chia)
                finalResult = (double)sum / totalNumber;
                resultText = $"Loại Task: {currentSentTaskType}\n\nĐã hoàn thành task {lbFile.Text}.\nTổng (Sum): {sum}   Số phần tử:{totalNumber}\n\n**Kết quả Trung bình Cuối cùng: {finalResult:F2}**";
            }
            else if (currentSentTaskType == "SUM_RANGE")
            {
                // SUM_RANGE hoặc SUM_ALL_MATRICES: chỉ hiển thị tổng
                finalResult = sum;
                resultText = $"Loại Task: {currentSentTaskType}\n\nĐã hoàn thành task {lbFile.Text}.\n\n**Kết quả Tổng Cuối cùng: {finalResult}**";
            }
            else
            {
                int length = resultVector.Length;
                int n = (int)Math.Sqrt(length);

                StringBuilder sb = new StringBuilder();
                sb.AppendLine($"Loại Task: {currentSentTaskType}");
                sb.AppendLine($"\nĐã hoàn thành task {lbFile.Text}.\n");
                sb.AppendLine("**Kết quả Ma Trận Cuối Cùng:**\n");

                for (int i = 0; i < n; i++)
                {
                    // lấy mỗi dòng n phần tử
                    var row = resultVector
                        .Skip(i * n)
                        .Take(n)
                        .ToArray();

                    sb.AppendLine(string.Join(" ", row));
                }

                resultText = sb.ToString();
            }
            // Hiển thị ra RichTextBox
            rtbResult.Text = resultText;
            btn_export.Enabled = true; // Mở khóa nút Export
        }
        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            tcpManager?.Stop();
        }

        private void btnChooseFile_Click(object sender, EventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Filter = "Text(*.*)|*.txt*";
            openFileDialog.Title = "Chọn file dữ liệu";

            if (openFileDialog.ShowDialog() == DialogResult.OK)
            {
                selectedFilePath = openFileDialog.FileName;
                lbFile.Text = Path.GetFileName(selectedFilePath);
                taskManager.LoadFile(selectedFilePath);
            }
        }

        private void btnDisconnect_Click(object sender, EventArgs e)
        {
            if (dgvList.SelectedRows.Count > 0)
            {
                string ip = dgvList.SelectedRows[0].Cells["IP"].Value.ToString();
                int port = int.Parse(dgvList.SelectedRows[0].Cells["Port"].Value.ToString());
                tcpManager.RemoveConnection(ip, port); // TcpManager sẽ tự gọi HandleClientDisconnected
            }
            else
            {
                MessageBox.Show("Hãy chọn một Agent để ngắt kết nối.");
            }
        }

        private void btnSendTask_Click(object sender, EventArgs e)
        {
            try
            {
                string TaskType = ccbOption.SelectedItem.ToString().Trim();
                int agentCount = agentManager.GetAllAgents().Count(a => a.Status != AgentStatus.Dead);

                if (agentCount == 0)
                {
                    MessageBox.Show("Không có Agent nào (sống) để nhận task.");
                    return;
                }

                // 1. Reset/Xóa
                resultVector = null;
                totalNumber = 0;
                tasksCompleted = 0;
                totalTasksSent = agentCount;
                sum = 0;
                listBox1.Items.Clear();
                listBox1.Items.Add($"Bắt đầu chia task '{TaskType}' cho {agentCount} agent...");

                // 2. "Nhớ" task
                currentSentTaskType = TaskType;

                // 3. Chia task và đưa vào hàng đợi (Queue)
                totalNumber = taskManager.SplitAndQueueTasks(agentCount, TaskType);

                listBox1.Items.Add($"Đã chia thành công. Chờ Agent rảnh để giao...");
                // Vòng lặp TaskAssignmentLoop sẽ tự động nhận và giao việc
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi khi chia task: " + ex.Message);
            }
        }

        private void btn_export_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(rtbResult.Text))
            {
                MessageBox.Show("Chưa có kết quả để xuất!", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "Lưu kết quả task";
                sfd.Filter = "Text file (*.txt)|*.txt|All files (*.*)|*.*";
                sfd.FileName = $"Result_{lbFile.Text}_{currentSentTaskType}";

                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        File.WriteAllText(sfd.FileName, rtbResult.Text, Encoding.UTF8);
                        MessageBox.Show("Xuất file kết quả thành công!", "Thành công",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Lỗi khi ghi file:\n" + ex.Message, "Lỗi",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }
    }
}