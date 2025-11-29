using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Master.Agent;
using Master.Tasks;
using SQLitePCL;

namespace Master
{
    public partial class Main : Form
    {
        private TcpManager tcpManager;
        private AgentManager agentManager;
        private TaskManager taskManager;
        private DataTable dtAgents;
        private string selectedFilePath;

        private int sum = 0;
        private int totalNumber = 0; // Tổng số phần tử dùng tính Trung bình
        private string currentSentTaskType = "";

        public Main()
        {
            InitializeComponent();
            dtAgents = new DataTable();
            dtAgents.Columns.Add("IP");
            dtAgents.Columns.Add("Status");
            dtAgents.Columns.Add("Port");
            dgvList.DataSource = dtAgents;

            tcpManager = new TcpManager();
            agentManager = new AgentManager();
            taskManager = new TaskManager(tcpManager);
        }

        private async void Form1_Load(object sender, EventArgs e)
        {
            // 1. Khởi tạo Database
            SQLitePCL.Batteries.Init();
            try { DatabaseHelper.InitializeDatabase(); }
            catch (Exception ex) { MessageBox.Show("Lỗi khởi tạo DB: " + ex.Message); }

            ccbOption.Items.AddRange(new string[] { "SUM_RANGE", "AVERAGE_RANGE", "SUM_ALL_MATRICES" });
            ccbOption.SelectedIndex = 0;
            string ip = PostAPI.GetLocalIPAddress();
            txtIP.Text = ip;
            txtPort.Text = Config.TcpPort.ToString();

            // Đăng ký sự kiện mạng
            tcpManager.OnClientConnected += HandleClientConnected;
            tcpManager.OnClientDisconnected += HandleClientDisconnected;
            tcpManager.OnMessageReceived += HandleMessage;

            await PostAPI.PostServerInfo(ip);
            tcpManager.Start(Config.TcpPort);

            // 2. Chạy vòng lặp tự động giao việc (Task nền)
            _ = Task.Run(TaskAssignmentLoop);

            RefreshAgentGrid();
        }

        // Vòng lặp liên tục kiểm tra và giao việc nếu có Agent rảnh
        private async Task TaskAssignmentLoop()
        {
            while (true)
            {
                if (taskManager.HasPendingTasks)
                {
                    var idleAgent = agentManager.GetIdleAgent();
                    if (idleAgent != null)
                    {
                        await taskManager.TryAssignTask(idleAgent);
                        // Cập nhật giao diện sau khi giao việc
                        this.Invoke((MethodInvoker)RefreshAgentGrid);
                    }
                }
                await Task.Delay(500); // Nghỉ 0.5s để tránh quá tải CPU
            }
        }

        private void RefreshAgentGrid()
        {
            if (InvokeRequired) { Invoke(new Action(RefreshAgentGrid)); return; }
            dtAgents.Rows.Clear();
            foreach (var a in agentManager.GetAllAgents())
            {
                dtAgents.Rows.Add(a.Ip, a.Status, a.Port);
            }
        }

        private void HandleClientConnected(string ip, int port)
        {
            // Chờ Agent gửi REGISTER, chưa làm gì ở đây
        }

        private void HandleClientDisconnected(string ip, int port)
        {
            agentManager.RemoveAgent(ip, port);
            RefreshAgentGrid();
        }

        private void HandleMessage(string ip, int port, string msg)
        {
            if (InvokeRequired) { Invoke(new Action(() => HandleMessage(ip, port, msg))); return; }

            string[] parts = msg.Split('|');
            string cmd = parts[0].Trim().ToUpper();

            switch (cmd)
            {
                case "REGISTER":
                    agentManager.RegisterAgent(ip, port);
                    RefreshAgentGrid();
                    break;
                case "HEARTBEAT":
                    agentManager.UpdateHeartbeat(ip, port);
                    break;
                case "RESULT":
                    if (parts.Length > 1)
                    {
                        string val = parts[1].Trim();

                        // 1. Xử lý kết quả từng phần
                        if (currentSentTaskType == "SUM_ALL_MATRICES")
                        {
                            listBox1.Items.Add($"[{ip}:{port}] -> Xong 1 phần Ma trận");
                            // (Bạn cần thêm logic cộng ma trận vào đây nếu muốn hiển thị ma trận tổng)
                        }
                        else
                        {
                            if (int.TryParse(val, out int v)) sum += v;
                            listBox1.Items.Add($"[{ip}:{port}] -> {val}");
                        }

                        // 2. Cập nhật trạng thái Agent về Rảnh
                        agentManager.SetAgentIdle(ip, port);
                        RefreshAgentGrid();

                        // 3. KIỂM TRA HOÀN THÀNH (Logic quan trọng còn thiếu)
                        CheckAllTasksCompleted();
                    }
                    break;
                case "DISCONNECT":
                    HandleClientDisconnected(ip, port);
                    break;
            }
        }
        private void CheckAllTasksCompleted()
        {
            // Điều kiện hoàn thành:
            // 1. Không còn task nào trong hàng đợi (Pending)
            // 2. Không còn Agent nào đang bận (Busy)
            bool isQueueEmpty = !taskManager.HasPendingTasks;
            bool areAllAgentsIdle = agentManager.GetAllAgents().All(a => a.Status != AgentStatus.Busy);

            if (isQueueEmpty && areAllAgentsIdle)
            {
                string finalResultText = "";

                if (currentSentTaskType == "AVERAGE_RANGE")
                {
                    double avg = (totalNumber > 0) ? (double)sum / totalNumber : 0;
                    finalResultText = $"--- HOÀN TẤT ---\r\nTổng (Sum): {sum}\r\nSố lượng (Count): {totalNumber}\r\nTRUNG BÌNH: {avg:F2}";
                }
                else if (currentSentTaskType == "SUM_RANGE")
                {
                    finalResultText = $"--- HOÀN TẤT ---\r\nTỔNG CỘNG: {sum}";
                }
                else if (currentSentTaskType == "SUM_ALL_MATRICES")
                {
                    finalResultText = $"--- HOÀN TẤT ---\r\nĐã cộng xong các ma trận.\n(Kết quả chi tiết chưa được implement hiển thị)";
                }

                // Hiển thị ra ListBox và cả RichTextBox (rtbResult) nếu có
                listBox1.Items.Add("--------------------");
                listBox1.Items.Add("ĐÃ HOÀN THÀNH TẤT CẢ TASK!");
                btn_export.Enabled = true;
                // Giả sử form của bạn có rtbResult (nếu chưa có thì bỏ dòng dưới)
                if (Controls.Find("rtbResult", true).Length > 0)
                {
                    var rtb = Controls.Find("rtbResult", true)[0] as RichTextBox;
                    rtb.Text = finalResultText;
                }
                else
                {
                    MessageBox.Show(finalResultText, "Kết quả cuối cùng");
                }
            }
        }

        private void btnSendTask_Click(object sender, EventArgs e)
        {
            btn_export.Enabled = false;
            sum = 0;
            listBox1.Items.Clear();
            currentSentTaskType = ccbOption.SelectedItem.ToString();

            int agentsCount = agentManager.GetAllAgents().Count;

            if (agentsCount > 0)
            {
                // Chia nhỏ task và đưa vào hàng đợi
                totalNumber = taskManager.SplitAndQueueTasks(agentsCount, currentSentTaskType);
                listBox1.Items.Add($"Đã chia task thành công. Hệ thống đang tự động phân phối...");
            }
            else
            {
                MessageBox.Show("Chưa có Agent nào kết nối.");
            }
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e) => tcpManager?.Stop();

        private void btnChooseFile_Click(object sender, EventArgs e)
        {
            OpenFileDialog fd = new OpenFileDialog();
            if (fd.ShowDialog() == DialogResult.OK)
            {
                selectedFilePath = fd.FileName;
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
                tcpManager.RemoveConnection(ip, port);
            }
        }
        private void btn_export_Click(object sender, EventArgs e)
        {
            if (listBox1.Items.Count == 0)
            {
                MessageBox.Show("Không có dữ liệu để xuất.", "Thông báo");
                return;
            }

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "Text File|*.txt";
                sfd.FileName = $"Result_{currentSentTaskType}_{lbFile.Text}";
                sfd.Title = "Lưu kết quả";

                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        using (StreamWriter sw = new StreamWriter(sfd.FileName))
                        {
                            // Ghi header
                            sw.WriteLine($"KẾT QUẢ TÍNH TOÁN - {DateTime.Now}");
                            sw.WriteLine("--------------------------------------------------");

                            // Ghi từng dòng trong ListBox
                            foreach (var item in listBox1.Items)
                            {
                                sw.WriteLine(item.ToString());
                            }

                            // Ghi tổng kết
                            sw.WriteLine("--------------------------------------------------");
                            sw.WriteLine($"Tổng cộng: {sum}");
                        }
                        MessageBox.Show("Xuất file thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Lỗi khi lưu file: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }
    }
}