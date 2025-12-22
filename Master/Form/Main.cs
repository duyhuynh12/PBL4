using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Master.Agent;
using Master.Tasks;
using SQLitePCL;
using System.Diagnostics;
using System.Numerics;

namespace Master
{
    public partial class Main : Form
    {
        private TcpManager tcpManager;
        private AgentManager agentManager;
        private TaskManager taskManager;
        private DataTable dtAgents;
        private string selectedFilePath;

        private BigInteger sum = 0;
        private int totalNumber = 0; // Tổng số phần tử dùng tính Trung bình
        private string currentSentTaskType = "";
        private double[,] globalMatrixResult = null;
        private Stopwatch executionTimer = new Stopwatch();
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
        private double[,] ParseMatrixString(string rawData)
        {
            try
            {
                var rows = rawData.Trim().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                int rowCount = rows.Length;
                int colCount = rows[0].Trim().Split(' ').Length;

                var matrix = new double[rowCount, colCount];

                for (int i = 0; i < rowCount; i++)
                {
                    var cols = rows[i].Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int j = 0; j < colCount; j++)
                    {
                        matrix[i, j] = double.Parse(cols[j]);
                    }
                }
                return matrix;
            }
            catch
            {
                return null; // Lỗi format
            }
        }

        // Hàm cộng dồn ma trận con vào ma trận tổng
        private void AccumulateMatrix(double[,] partialMatrix)
        {
            if (partialMatrix == null) return;

            int rows = partialMatrix.GetLength(0);
            int cols = partialMatrix.GetLength(1);

            // Nếu đây là ma trận đầu tiên nhận được, khởi tạo ma trận tổng
            if (globalMatrixResult == null)
            {
                globalMatrixResult = new double[rows, cols];
            }

            // Cộng dồn
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < cols; j++)
                {
                    globalMatrixResult[i, j] += partialMatrix[i, j];
                }
            }
        }

        private async Task TaskAssignmentLoop()
        {
            while (true)
            {
                try
                {
                    // 1. Không có task -> nghỉ nhẹ rồi kiểm tra lại
                    if (!taskManager.HasPendingTasks)
                    {
                        await Task.Delay(100);
                        continue;
                    }

                    // 2. Lấy tất cả agent đang rảnh (và không Dead)
                    var idleAgents = agentManager.GetAllAgents()
                        .Where(a => a.Status == AgentStatus.Idle &&
                                    a.Status != AgentStatus.Dead)
                        .ToList();
                    agentManager.SetAllBusyStatus(); // Đánh dấu tất cả là Busy để tránh tranh chấp
                    if (idleAgents.Count == 0)
                    {
                        await Task.Delay(100);
                        continue;
                    }

                    // 3. Giao task cho TỪNG agent rảnh (tuần tự, có nghỉ nhẹ)
                    foreach (var agent in idleAgents)
                    {
                        if (!taskManager.HasPendingTasks)
                            break; // hết task thì dừng

                        await taskManager.TryAssignTask(agent); // <- await trực tiếp

                        // nghỉ 1 tí để giảm lỗi upload/TCP
                        await Task.Delay(30);
                    }

                    // Cập nhật GUI sau 1 "đợt" phân phối
                    this.Invoke((MethodInvoker)RefreshAgentGrid);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Lỗi vòng lặp gán task: {ex.Message}");
                }

                // nghỉ nhẹ giữa các vòng
                await Task.Delay(50);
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
                            var partialMatrix = ParseMatrixString(val);
                            if (partialMatrix != null)
                            {
                                AccumulateMatrix(partialMatrix); // Cộng dồn
                                listBox1.Items.Add($"[{ip}:{port}] -> Đã cộng gộp ma trận ({partialMatrix.GetLength(0)}x{partialMatrix.GetLength(1)})");
                            }
                            else
                            {
                                listBox1.Items.Add($"[{ip}:{port}] -> Lỗi format ma trận");
                            }
                        }
                        else
                        {
                            if (BigInteger.TryParse(val, out var v))
                                sum += v;
                            else
                                listBox1.Items.Add($"[{ip}:{port}] -> Không parse được số: {val}");
                            listBox1.Items.Add($"[{ip}:{port}] -> {val}");
                        }
                        taskManager.CompleteTask(ip, port, val);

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
                executionTimer.Stop();
                TimeSpan ts = executionTimer.Elapsed;

                // Format thời gian cho đẹp: "00:01:23.456"
                string elapsedTime = String.Format("{0:00}:{1:00}:{2:00}.{3:00}",
                    ts.Hours, ts.Minutes, ts.Seconds, ts.Milliseconds / 10);
                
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
                    finalResultText = $"--- HOÀN TẤT ---\r\nĐã cộng xong các ma trận.\n";
                }

                // Hiển thị ra ListBox và cả RichTextBox (rtbResult) nếu có
                listBox1.Items.Add("--------------------");
                listBox1.Items.Add("ĐÃ HOÀN THÀNH TẤT CẢ TASK!");
                btn_export.Enabled = true;
                listBox1.Items.Add("--------------------");
                listBox1.Items.Add($"⏱️ Thời gian thực thi: {elapsedTime}"); // <--- HIỂN THỊ
                listBox1.Items.Add($"Số lượng Agent: {agentManager.GetAllAgents().Count}");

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
            globalMatrixResult = null;
            listBox1.Items.Clear();
            currentSentTaskType = ccbOption.SelectedItem.ToString();

            int agentsCount = agentManager.getCountIdle();
            if (agentsCount > 0)
            {
                executionTimer.Restart();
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
                            sw.WriteLine($"KẾT QUẢ TÍNH TOÁN - {DateTime.Now}");
                            sw.WriteLine($"Loại Task: {currentSentTaskType}");
                            sw.WriteLine("--------------------------------------------------");

                            // Ghi Log chi tiết
                            foreach (var item in listBox1.Items)
                            {
                                sw.WriteLine(item.ToString());
                            }

                            sw.WriteLine("--------------------------------------------------");
                            sw.WriteLine("KẾT QUẢ CUỐI CÙNG:");

                            // *** LOGIC XUẤT FILE ***
                            if (currentSentTaskType == "SUM_ALL_MATRICES" && globalMatrixResult != null)
                            {
                                int rows = globalMatrixResult.GetLength(0);
                                int cols = globalMatrixResult.GetLength(1);

                                sw.WriteLine($"Ma trận tổng ({rows}x{cols}):");
                                for (int i = 0; i < rows; i++)
                                {
                                    for (int j = 0; j < cols; j++)
                                    {
                                        sw.Write(globalMatrixResult[i, j] + "\t"); // Dùng Tab để căn chỉnh
                                    }
                                    sw.WriteLine(); // Xuống dòng
                                }
                            }
                            else if (currentSentTaskType == "AVERAGE_RANGE")
                            {
                                double avg = (totalNumber > 0) ? (double)sum / totalNumber : 0;
                                sw.WriteLine($"Tổng: {sum}");
                                sw.WriteLine($"Trung bình cộng: {avg}");
                            }
                            else
                            {
                                sw.WriteLine($"Tổng cộng: {sum}");
                            }
                        }
                        MessageBox.Show("Xuất file thành công!");
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Lỗi: {ex.Message}");
                    }
                }
            }
        }
    }
}