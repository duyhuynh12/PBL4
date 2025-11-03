using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Agent
{
    public class Bussiness
    {
        private ConnectTCP tcp;
        private ParallelProcessor processor;
        private readonly DataDownloader downloader;

        private const string TASK_DATA_FILENAME = "current_task_data.dat";

        public event Action<string> OnLog;
        public event Action<MathTask> OnTaskReceived;
        public event Action<string, object> OnTaskResult; 
        public event Action<bool> OnConnectionStatusChanged;
        public event Action<AgentStatus> OnStatusUpdate;

        public Bussiness()
        {
            processor = new ParallelProcessor();
            processor.OnProcessingCompleted += HandleProcessingCompleted;
            processor.OnLog += (log) => OnLog?.Invoke(log);

            downloader = new DataDownloader();
            downloader.OnLog += (log) => OnLog?.Invoke(log);
        }

        private void HandleProcessingCompleted(MathTask task)
        {
            string resultMessage;

            // KIỂM TRA KẾT QUẢ LỖI
            if (task.Result.ToString().StartsWith("ERROR:"))
            {
                resultMessage = $"RESULT|{task.Result}";
                OnLog?.Invoke($"Task processing failed: {task.Result}");
            }
            else
            {
                resultMessage = $"RESULT|{task.Result}";
                OnLog?.Invoke($"Task processing complete. Result: {task.Result}");
            }

            _ = sendmess(resultMessage);
            OnLog?.Invoke($"Sent result to Master.");
            OnStatusUpdate?.Invoke(AgentStatus.Idle); // Chuyển về trạng thái rảnh

            // Xóa file tạm
            try
            {
                if (File.Exists(task.LocalFilePath))
                {
                    //File.Delete(task.LocalFilePath);
                    OnLog?.Invoke($"Cleaned up data file: {task.LocalFilePath}");
                }
            }
            catch (Exception ex)
            {
                OnLog?.Invoke($"Error cleaning up file {task.LocalFilePath}: {ex.Message}");
            }
            _ = sendmess(resultMessage);
            OnLog?.Invoke($"Sent result to Master.");
            OnStatusUpdate?.Invoke(AgentStatus.Idle);
        }

        public async Task<bool> ConnectMASTER()
        {
            var Info = await GetAPI.GetServerInfo();

            if (string.IsNullOrEmpty(Info.ip) || Info.port == 0)
            {
                OnLog?.Invoke("Don't get information to APT");
                OnStatusUpdate?.Invoke(AgentStatus.Disconnected);
                return false;
            }

            tcp = new ConnectTCP();
            tcp.OnMessageReceived += HandleMess;
            tcp.OnDisconnected += HandleDisconnection;

            bool connected = await tcp.Connect(Info.ip, Info.port);

            if (connected)
            {
                OnLog?.Invoke($"Connected to master {Info.ip}:{Info.port}");

                //GỬI REGISTER 
                OnStatusUpdate?.Invoke(AgentStatus.Registering);
                await sendmess("REGISTER");
                OnLog?.Invoke("Sent: REGISTER");
                OnStatusUpdate?.Invoke(AgentStatus.Idle); // Chuyển sang rảnh

                // CHẠY TASK HEARTBEAT 
                _ = Task.Run(HeartbeatLoop);
            }
            else
            {
                OnLog?.Invoke("Connect to Master fail!");
                OnStatusUpdate?.Invoke(AgentStatus.Disconnected);
                _ = Reconnect();
            }
            return connected;
        }
        private async Task HeartbeatLoop()
        {
            try
            {
                while (tcp != null && tcp.isConnect)
                {
                    await Task.Delay(10000); // Đợi 10 giây
                    await sendmess("HEARTBEAT");
                    OnLog?.Invoke("Sent: HEARTBEAT");
                }
            }
            catch (Exception ex)
            {
                OnLog?.Invoke($"Heartbeat task stopped: {ex.Message}");
            }
        }
        private async Task Reconnect()
        {
            OnLog?.Invoke("Starting reconnection process...");
            OnStatusUpdate?.Invoke(AgentStatus.Reconnecting);
            while (tcp == null || !tcp.isConnect)
            {
                
                await Task.Delay(5000);
                OnLog?.Invoke("Attempting to reconnect...");
                OnStatusUpdate?.Invoke(AgentStatus.Connecting);
                await ConnectMASTER();
            }
        }

        private void HandleDisconnection()
        {
            OnLog?.Invoke("Connection to Master lost.");
            OnConnectionStatusChanged?.Invoke(false);
         
        }

        public void Disconnect()
        {
            tcp?.Disconnect();
            OnLog?.Invoke("Disconnected !!!");
            OnStatusUpdate?.Invoke(AgentStatus.Disconnected);
        }

        public async Task sendmess(string message)
        {
            if (tcp != null && tcp.isConnect)
            {
                await tcp.Send(message);
               
            }
            else
            {
                OnLog?.Invoke("Not connected Master");
            }
        }

        private void HandleMess(string message)
        {
            if (message == "HEARTBEAT" || message == "REGISTER") return;

            OnLog?.Invoke("Received: " + message);

            var parts = message.Split(new[] { " | " }, StringSplitOptions.None);

            if (parts.Length == 3 && parts[0].Equals("task", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    
                    string taskTypeStr = parts[1];
                    string dataUrl = parts[2];
                    OnLog?.Invoke($"Received new job. Type: {taskTypeStr}");

                    var task = new MathTask { DataUrl = dataUrl };

                    if (Enum.TryParse<TaskType>(taskTypeStr, true, out var taskType))
                    {
                        task.Type = taskType;
                    }
                    else
                    {
                        task.Type = TaskType.UNKNOWN;
                    }

                    _ = Task.Run(async () =>
                    {
                        OnStatusUpdate?.Invoke(AgentStatus.Downloading); // Cập nhật GUI
                        string localPath = await downloader.DownloadDataFileAsync(task.DataUrl, TASK_DATA_FILENAME);

                        if (!string.IsNullOrEmpty(localPath))
                        {
                            task.LocalFilePath = localPath;
                            OnTaskReceived?.Invoke(task);
                            OnStatusUpdate?.Invoke(AgentStatus.Processing); // Cập nhật GUI
                            processor.EnqueueTask(task);
                        }
                        else
                        {
                            OnLog?.Invoke($"Failed to download data. Task aborted.");
                            _ = sendmess("RESULT|Error: Failed to download data");
                            OnStatusUpdate?.Invoke(AgentStatus.Idle); // Về trạng thái rảnh
                        }
                    });
                }
                catch (Exception ex)
                {
                    OnLog?.Invoke($"Error parsing task from master: {ex.Message}");
                    _ = sendmess($"RESULT|Error: {ex.Message}");
                    OnStatusUpdate?.Invoke(AgentStatus.Idle); // Về trạng thái rảnh
                }
            }
            else
            {
                OnLog?.Invoke($"Received a non-task or malformed message: {message}");
            }
        }
    }
    
}