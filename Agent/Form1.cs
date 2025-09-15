using System;
using System.Windows.Forms;

namespace Agent
{
    public partial class Form1 : Form
    {
        private ConnectTCP tcpClient;

        public Form1()
        {
            InitializeComponent();
        }

        private async void Form1_Load(object sender, EventArgs e)
        {
            // Lấy IP/Port của Master từ API Django
            var serverInfo = await GetAPI.GetServerInfo();
            if (serverInfo.ip == null || serverInfo.port == 0)
            {
                MessageBox.Show("Không lấy được thông tin server từ API.");
                return;
            }
            txtIP.Text = serverInfo.ip;
            txtPort.Text = serverInfo.port.ToString();

            // Kết nối TCP tới Master
            tcpClient = new ConnectTCP();
            tcpClient.OnMessageReceived += (msg) =>
            {
                this.Invoke((MethodInvoker)(() =>
                {
                    MessageBox.Show("Nhận từ Master: " + msg);
                }));
            };
            tcpClient.Connect(serverInfo.ip, serverInfo.port);
        }
    }
}
