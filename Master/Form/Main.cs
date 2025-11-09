using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Master.Agent;
using Master.Tasks; 
using System.Threading.Tasks;
using System.Collections.Generic;

namespace Master
{
    public partial class Main : Form
    {
        // *** SỬ DỤNG KIẾN TRÚC MỚI ***
        private TcpManager tcpManager;
        private AgentManager agentManager; // <-- Nguồn dữ liệu chính
        private TaskManager taskManager;

        private DataTable dtAgents; // <-- Chỉ dùng để hiển thị (View)
        private string selectedFilePath;
        private int sum = 0;
        private string currentSentTaskType = "";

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

            await PostAPI.PostServerInfo(localIP);
            tcpManager.Start(Config.TcpPort);

            // *** KHỞI ĐỘNG CÁC VÒNG LẶP NỀN ***
            _ = Task.Run(CheckForDeadAgentsLoop); // Vòng lặp kiểm tra Agent chết
            _ = Task.Run(TaskAssignmentLoop);   // Vòng lặp giao task
        }

        // *** VÒNG LẶP 1: TỰ ĐỘNG GIAO TASK KHI CÓ AGENT RẢNH ***
        private async Task TaskAssignmentLoop()
        {
            while (true)
            {
                try
                {
                    var idleAgent = agentManager.GetIdleAgent();
                    if (idleAgent != null)
                    {
                        // Nếu có agent rảnh, thử gán task
                        await taskManager.TryAssignTask(idleAgent);

                        // Nếu gán xong, cập nhật GUI
                        if (idleAgent.Status == AgentStatus.Busy)
                            this.Invoke((MethodInvoker)RefreshAgentGrid);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Lỗi vòng lặp gán task: {ex.Message}");
                }
                await Task.Delay(1000); // Kiểm tra mỗi giây
            }
        }

        // *** VÒNG LẶP 2: KIỂM TRA AGENT CHẾT ***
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

        // *** HÀM MỚI: CẬP NHẬT GUI TỪ AGENTMANAGER ***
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

        // *** CÁC HÀM XỬ LÝ SỰ KIỆN ĐÃ CẬP NHẬT ***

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
                        int temp = 0;

                        // Xử lý nếu kết quả là lỗi
                        if (resultValue.StartsWith("ERROR:"))
                        {
                            listBox1.Items.Add($"[{ip}:{port}] -> LỖI: {resultValue}");
                            // Gán lại task
                            taskManager.RequeueTasks(new List<MasterTask> { agent.CurrentTask });
                        }
                        else
                        {
                            // Xử lý kết quả thành công
                            int.TryParse(resultValue, out temp);
                            sum += temp;
                            listBox1.Items.Add($"[{ip}:{port}] → {resultValue}");
                        }

                        // Set Agent về Idle
                        agent.CompleteTask();
                        RefreshAgentGrid();

                        // (Tạm thời bỏ logic đếm ngược để vòng lặp tự động xử lý)
                        // Chúng ta cần một logic mới để biết khi nào *toàn bộ* batch task hoàn thành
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
                sum = 0;
                listBox1.Items.Clear();
                listBox1.Items.Add($"Bắt đầu chia task '{TaskType}' cho {agentCount} agent...");

                // 2. "Nhớ" task
                currentSentTaskType = TaskType;

                // 3. Chia task và đưa vào hàng đợi (Queue)
                taskManager.SplitAndQueueTasks(agentCount, TaskType);

                listBox1.Items.Add($"Đã chia thành công. Chờ Agent rảnh để giao...");
                // Vòng lặp TaskAssignmentLoop sẽ tự động nhận và giao việc
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi khi chia task: " + ex.Message);
            }
        }
    }
}