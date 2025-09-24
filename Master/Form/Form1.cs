using System;
using System.Data;
using System.IO;
using System.Windows.Forms;

namespace Master
{
    public partial class Form1 : Form
    {
        private TcpManager tcpManager;
        private DataTable dtAgents;
        private string selectedFilePath;   // Lưu đường dẫn file được chọn
        private Tasks.TaskManager taskManager;

        public Form1()
        {
            InitializeComponent();

            dtAgents = new DataTable();
            dtAgents.Columns.Add("IP");
            dtAgents.Columns.Add("Port");
            dgvList.DataSource = dtAgents;
        }

        private async void Form1_Load(object sender, EventArgs e)
        {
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

            // Khởi động server
            tcpManager.Start(Config.TcpPort);

            // Post IP/Port lên API Django
            await PostAPI.PostServerInfo(localIP);
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            tcpManager?.Stop();
        }

        private void btnChooseFile_Click(object sender, EventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*";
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

        private void btnAdd_Click(object sender, EventArgs e)
        {
            using (var dlg = new AddAgent())
            {
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    bool ok = tcpManager.AddConnection(dlg.AgentIP, dlg.AgentPort);
                    if (!ok)
                    {
                        MessageBox.Show("Không thể kết nối đến Agent!",
                            "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void btnSendTask_Click(object sender, EventArgs e)
        {
            try
            {
                taskManager.Distribute(dtAgents);
                MessageBox.Show("Đã gửi task cho các Agent.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi khi gửi task: " + ex.Message,
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
