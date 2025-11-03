using System;
using System.Data;
using System.IO;
using System.Windows.Forms;

namespace Master
{
    public partial class Main : Form
    {
        private TcpManager tcpManager;
        private DataTable dtAgents;
        private string selectedFilePath;   // Lưu đường dẫn file được chọn
        private Tasks.TaskManager taskManager;

        public Main()
        {
            InitializeComponent();

            dtAgents = new DataTable();
            dtAgents.Columns.Add("IP");
            dtAgents.Columns.Add("Port");
            dgvList.DataSource = dtAgents;
        }

        private async void Form1_Load(object sender, EventArgs e)
        {
            ccbOption.Items.AddRange(new string[]
            {
                "SUM_RANGE",
                "Cộng ma trận",
            });
            ccbOption.SelectedIndex = 0;
            string localIP = PostAPI.GetLocalIPAddress();
            txtIP.Text = localIP;
            txtPort.Text = Config.TcpPort.ToString();

            tcpManager = new TcpManager();  
            taskManager = new Tasks.TaskManager(tcpManager);

            // Sự kiện khi có client kết nối
            tcpManager.OnClientConnected += (ip, port) =>
            {
                tcpManager.SendMessage(ip, port, "WELCOME");
                this.Invoke((MethodInvoker)(() =>
                {
                    dtAgents.Rows.Add(ip, port.ToString());
                }));
            };

            // Sự kiện khi client ngắt kết nối
            tcpManager.OnClientDisconnected += (ip, port) =>
            {
                this.Invoke((MethodInvoker)(() =>
                {
                    foreach (DataRow row in dtAgents.Rows)
                    {
                        if (row["IP"].ToString() == ip && row["Port"].ToString() == port.ToString())
                        {
                            dtAgents.Rows.Remove(row);
                            break;
                        }
                    }
                }));
            };

            // 👉 Khi nhận được message từ client (agent)
            tcpManager.OnMessageReceived += (ip, port, message) =>
            {
                this.Invoke((MethodInvoker)(() =>
                {
                    // In ra console
                    Console.WriteLine($"[{ip}:{port}] -> {message}");

                    // Nếu bạn có TextBox log, ví dụ txtConsole:
                    // txtConsole.AppendText($"[{ip}:{port}] {message}\r\n");
                }));
            };

            // Post IP/Port lên API Django
            await PostAPI.PostServerInfo(localIP);

            // Khởi động server
            tcpManager.Start(Config.TcpPort);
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

                // Load file vào TaskManager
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

                // Xóa luôn khỏi DataTable
                foreach (DataRow row in dtAgents.Rows)
                {
                    if (row["IP"].ToString() == ip && row["Port"].ToString() == port.ToString())
                    {
                        dtAgents.Rows.Remove(row);
                        break;
                    }
                }
            }
            else
            {
                MessageBox.Show("Hãy chọn một Agent để ngắt kết nối.",
                    "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async void btnSendTask_Click(object sender, EventArgs e)
        {
            try
            {
               string TaskType = ccbOption.SelectedItem.ToString();
                taskManager.DistributeAsync(dtAgents, TaskType);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi khi gửi task: " + ex.Message,
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
