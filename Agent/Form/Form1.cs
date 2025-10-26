using System;
using System.Windows.Forms;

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
            AgentBuss.OnMasterMess += ShowMess;
            
            AgentBuss.OnConnectionStatusChanged += UpdateConnectionStatus;

            var serverInfo = await GetAPI.GetServerInfo();
            if (serverInfo.ip != null)
            {
                txtIP.Text = serverInfo.ip;
                txtPort.Text = serverInfo.port.ToString();
            }

            await AgentBuss.ConnectMASTER();
        }

        private void UpdateConnectionStatus(bool connected)
        {
            this.Invoke((Action)(() =>
            {
                status.Text = connected ? "Connected" : "Disconnected";
                status.ForeColor = connected ? System.Drawing.Color.Green : System.Drawing.Color.Red;
            }));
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

        private void ShowMess(String mess)
        {
            this.Invoke((Action)(() =>
            {
                // Hiển thị tin nhắn gốc từ Master
                txt1.Text = mess;

                // Phân tích tin nhắn để hiển thị kết quả
                var parts = mess.Split('|');
                if (parts.Length == 4 && parts[0] == "TASK")
                {
                    txtResult.Text = $"Task ID: {parts[1]}, Type: {parts[2]}, Params: {parts[3]}";
                }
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
    }
}