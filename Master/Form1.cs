using System;
using System.Data;
using System.Windows.Forms;

namespace Master
{
    public partial class Form1 : Form
    {
        private ConnectTCP tcpServer;
        private DataTable dtAgents;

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

            // Khởi tạo TCP server
            tcpServer = new ConnectTCP();
            tcpServer.OnClientConnected += (ip, port) =>
            {
                this.Invoke((MethodInvoker)(() =>
                {
                    dtAgents.Rows.Add(ip, port.ToString());
                }));
            };
            tcpServer.Start();

            //Post IP/ Port lên API Django
            await PostAPI.PostServerInfo(localIP);
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            tcpServer?.Stop();
        }
    }
}