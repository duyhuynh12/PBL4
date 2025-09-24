using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Agent
{
    public class Bussiness
    {
        private ConnectTCP tcp;

        public event Action<string> OnLog;        //Log ra GUI
        public event Action<string> OnMasterMess; //Hien thi noi dung nhan
        public event Action<int> OnWordCount;     //Ket qua
        public event Action<string,int> OnMostWord;//tu xuat hien nhieu nhat
        
        public async Task<bool> ConnectMASTER()
        {
            var Info = await GetAPI.GetServerInfo();

            if (string.IsNullOrEmpty(Info.ip) || Info.port == 0)
            {
                OnLog?.Invoke("Khong lay duoc thong tin tu API");
                return false;
            }

            tcp = new ConnectTCP();
            tcp.OnMessageReceived += HandleMess;

            bool connectd = await tcp.Connect(Info.ip, Info.port);

            if (connectd)
            {
                OnLog?.Invoke($"Connected to master {Info.ip}:{Info.port}");
            }
            else
            {
                OnLog?.Invoke("Ket noi master that bai");
            }
            return connectd;
        }

        public void Disconnect()
        {
            tcp?.Disconnect();
            OnLog?.Invoke("Disconnected !!!");
        }

        public async Task sendmess(string message)
        {
            if (tcp != null && tcp.isConnect)
            {
                await tcp.Send(message);
                OnLog?.Invoke("Sent: " + message);
            }
            else
            {
                OnLog?.Invoke("Chua ket noi Master");
            }
        }

        private void HandleMess(string message)
        {
            OnLog?.Invoke("Received: "+ message);
            OnMasterMess?.Invoke(message);

            int count = Text.CountWords(message);
            OnWordCount?.Invoke(count);

            var most = Text.GetMost(message);
            if (most.Value > 0)
            {
                OnMostWord?.Invoke(most.Key, most.Value);
            }
        }
    }
}
