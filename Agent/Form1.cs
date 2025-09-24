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
            AgentBuss.OnWordCount += updatewordcount;
            AgentBuss.OnMostWord += updatemostword;

            var serverInfo = await GetAPI.GetServerInfo();
            txtIP.Text = serverInfo.ip;
            txtPort.Text=serverInfo.port.ToString();

            bool connected = await AgentBuss.ConnectMASTER();

            status.Text = connected ? "Connected" : "Disconnected";
        }

        private void AddLog(String log)
        {
            this.Invoke((Action)(() =>
            {
                richTextBox1.AppendText(log + Environment.NewLine);
            }));
        }
        private void ShowMess(String mess)
        {
            this.Invoke((Action)(() =>
            {
                txt1.Text = mess;
            }));
        } 
        private void updatewordcount(int count)
        {
            this.Invoke((Action)(() =>
            {
                txtResult.Text = $"Tong so tu: {count}";
            }));
            }
        private void updatemostword(String word, int freq)
            {
            this.Invoke((Action)(() =>
                {
                txtResult.Text += $"  | Tu nhieu nhat: {word} ({freq} lan)";
                }));
            };
            tcpClient.Connect(serverInfo.ip, serverInfo.port);
        }
    }
}
