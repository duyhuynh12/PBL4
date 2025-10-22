using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Agent
{
    public class Bussiness
    {
        private ConnectTCP tcp;
        private ParallelProcessor processor;

        public event Action<string> OnLog;
        public event Action<string> OnMasterMess;
        public event Action<string, object> OnTaskResult; // Event mới cho kết quả
        public event Action<bool> OnConnectionStatusChanged;

        public Bussiness()
        {
            processor = new ParallelProcessor();
            processor.OnProcessingCompleted += HandleProcessingCompleted;
            processor.OnLog += (log) => OnLog?.Invoke(log);
        }

        private void HandleProcessingCompleted(MathTask task)
        {
            // Gửi kết quả về cho Master
            string resultMessage = $"RESULT|{task.TaskId}|{task.Result}";
            _ = sendmess(resultMessage); // Gửi bất đồng bộ
            OnLog?.Invoke($"Sent result for task '{task.TaskId}' to Master.");
        }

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
            tcp.OnDisconnected += HandleDisconnection;

            bool connected = await tcp.Connect(Info.ip, Info.port);

            if (connected)
            {
                OnLog?.Invoke($"Connected to master {Info.ip}:{Info.port}");
                OnConnectionStatusChanged?.Invoke(true);
            }
            else
            {
                OnLog?.Invoke("Ket noi master that bai");
                OnConnectionStatusChanged?.Invoke(false);
                _ = Reconnect();
            }
            return connected;
        }

        private async Task Reconnect()
        {
            OnLog?.Invoke("Starting reconnection process...");
            while (tcp == null || !tcp.isConnect)
            {
                OnConnectionStatusChanged?.Invoke(false);
                await Task.Delay(5000);
                OnLog?.Invoke("Attempting to reconnect...");
                await ConnectMASTER();
            }
        }

        private void HandleDisconnection()
        {
            OnLog?.Invoke("Connection to Master lost.");
            OnConnectionStatusChanged?.Invoke(false);
            _ = Reconnect();
        }

        public void Disconnect()
        {
            tcp?.Disconnect();
            OnLog?.Invoke("Disconnected !!!");
            OnConnectionStatusChanged?.Invoke(false);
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
            OnLog?.Invoke("Received: " + message);
            OnMasterMess?.Invoke(message);

            var parts = message.Split('|');
            // TASK|TASK_ID|TASK_TYPE|PARAMETERS
            if (parts.Length == 4 && parts[0] == "TASK")
            {
                try
                {
                    var task = new MathTask
                    {
                        TaskId = parts[1],
                        Parameters = new List<string> { parts[3] }
                    };

                    // Chuyển đổi string TASK_TYPE thành enum TaskType
                    if (Enum.TryParse<TaskType>(parts[2], true, out var taskType))
                    {
                        task.Type = taskType;
                    }
              

                    processor.EnqueueTask(task);
                }
                catch (Exception ex)
                {
                    OnLog?.Invoke($"Error parsing task from master: {ex.Message}");
                }
            }
            else
            {
                OnLog?.Invoke("Received a non-task message.");
            }
        }
    }
}