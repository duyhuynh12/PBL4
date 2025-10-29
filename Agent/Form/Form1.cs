using System;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;

namespace Agent
{
    public partial class Form1 : Form
    {
        private Bussiness AgentBuss;

        public Form1()
        {
            InitializeComponent();
        }

        private async void Form1_Load(object sender, EventArgs e)
        {
            AgentBuss = new Bussiness();
            AgentBuss.OnLog += AddLog;
            
            AgentBuss.OnConnectionStatusChanged += UpdateConnectionStatus;

            AgentBuss.OnStatusUpdate += UpdateAgentStatus;
            AgentBuss.OnTaskReceived += UpdateTaskInfo;

            UpdateAgentStatus(AgentStatus.Connecting);

            var serverInfo = await GetAPI.GetServerInfo();
            if (serverInfo.ip != null)
            {
                txtIP.Text = serverInfo.ip;
                txtPort.Text = serverInfo.port.ToString();
            }

            await AgentBuss.ConnectMASTER();
        }
        private void UpdateTaskInfo(MathTask task)
        {
            this.Invoke((Action)(() =>
            {
                if (task != null)
                {
                    lblTaskType.Text = $"Loại Task: {task.Type}";
                    llblDataFile.Text = $"File dữ liệu: {task.LocalFilePath}";
                    llblDataFile.Tag = task.LocalFilePath; // Lưu đường dẫn vào Tag để sử dụng khi click
                    llblDataFile.Enabled = true;
                }
                else // Dọn dẹp thông tin khi task hoàn thành
                {
                    lblTaskType.Text = "Loại Task: ...";
                    llblDataFile.Text = "File dữ liệu: ...";
                    llblDataFile.Tag = null;
                    llblDataFile.Enabled = false;
                }
            }));
        }
        private void UpdateAgentStatus(AgentStatus status)
        {
            this.Invoke((Action)(() =>
            {
                // Cập nhật text của Label
                lblAgentStatus.Text = status.ToString();

                // Cập nhật màu sắc
                switch (status)
                {
                    case AgentStatus.Idle:
                        lblAgentStatus.ForeColor = Color.Green;
                        pbActivity.Visible = false;
                        break;
                    case AgentStatus.Downloading:
                    case AgentStatus.Processing:
                    case AgentStatus.Registering:
                        lblAgentStatus.ForeColor = Color.Orange;
                        pbActivity.Visible = true; // Bật ProgressBar
                        break;
                    case AgentStatus.Disconnected:
                    case AgentStatus.Reconnecting:
                       lblAgentStatus.ForeColor = Color.Red;
                        pbActivity.Visible = false;
                        break;
                    default:
                        lblAgentStatus.ForeColor = Color.Black;
                        pbActivity.Visible = false;
                        break;
                }
            }));
        }

        private void UpdateConnectionStatus(bool connected)
        {
            if (!connected)
            {
                UpdateAgentStatus(AgentStatus.Reconnecting);
            }
        }

        private void AddLog(String log)
        {
            this.Invoke((Action)(() =>
            {
                if (richTextBox1.TextLength > 5000)
                {
                    richTextBox1.Clear();
                }
                richTextBox1.AppendText($"[{DateTime.Now:HH:mm:ss}] {log}{Environment.NewLine}");
                richTextBox1.ScrollToCaret();
            }));
        }


        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (AgentBuss != null)
            {
                // Gửi tin nhắn thông báo rời đi
                _ = AgentBuss.sendmess("DISCONNECT");

                // Tắt kết nối
                AgentBuss.Disconnect();
            }
        }

        private void llblDataFile_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            string filePath = llblDataFile.Tag as string;
            if (!string.IsNullOrEmpty(filePath))
            {
                try
                {
                    // Dùng Process.Start để mở file bằng ứng dụng mặc định
                    Process.Start(filePath);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Không thể mở file: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}