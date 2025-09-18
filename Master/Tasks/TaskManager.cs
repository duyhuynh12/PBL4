using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Master.Tasks
{
    public class TaskManager
    {
        private FileTask currentTask;
        private readonly TcpManager tcpClient; // dùng để gửi

        public TaskManager(TcpManager tcpClient)
        {
            this.tcpClient = tcpClient;
        }

        // Load file từ Form1
        public void LoadFile(string path)
        {
            currentTask = new FileTask(path);
        }

        // Phân chia và gửi đến các agent
        public void Distribute(DataTable dtAgents)
        {
            if (currentTask == null)
                throw new InvalidOperationException("Chưa load file");

            int agentCount = dtAgents.Rows.Count;
            if (agentCount == 0)
                throw new InvalidOperationException("Không có agent nào");

            var chunks = FileSplitter.Split(currentTask, agentCount);

            for (int i = 0; i < agentCount; i++)
            {
                string ip = dtAgents.Rows[i]["IP"].ToString();
                int port = int.Parse(dtAgents.Rows[i]["Port"].ToString());

                string data = string.Join(Environment.NewLine, chunks[i]);
                tcpClient.SendMessage(ip, port, data);
            }
        }
    }
}
