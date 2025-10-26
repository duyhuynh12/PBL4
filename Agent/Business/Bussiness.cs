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
        public event Action<string> OnMasterMess;
        public event Action<string, object> OnTaskResult; 
        public event Action<bool> OnConnectionStatusChanged;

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
            // Gửi kết quả về cho Master
            string resultMessage = $"RESULT|{task.Result}";
            _ = sendmess(resultMessage); // Gửi bất đồng bộ
            OnLog?.Invoke($"Sent result to Master.");

            //xoa file du lieu tam sau khi xu ly xong
            try
            {
                if (File.Exists(task.LocalFilePath))
                {
                    File.Delete(task.LocalFilePath);
                    OnLog?.Invoke($"Cleaned up data file: {task.LocalFilePath}");
                }
            }
            catch( Exception e )
            {
                OnLog?.Invoke($"Error cleaning up file {task.LocalFilePath}");
            }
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

                await sendmess("REGISTER");
                _ = Task.Run(async () => {
                    try
                    {
                        // Chạy vòng lặp này chừng nào kết nối TCP còn
                        while (tcp != null && tcp.isConnect)
                        {
                            // Đợi 10 giây
                            await Task.Delay(10000);

                            // Gửi tín hiệu nhịp tim
                            await sendmess("HEARTBEAT");
                        }
                    }
                    catch (Exception ex)
                    {
                        // Log nếu có lỗi (ví dụ: mất kết nối khi đang gửi)
                        OnLog?.Invoke($"Heartbeat task stopped: {ex.Message}");
                    }
                });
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

            var parts = message.Split(new [] {"|"},StringSplitOptions.None);
            // TASK|TASK_TYPE|DATAURL
            if (parts.Length == 3 && parts[0] == "task")
            {
                try
                {
                    string taskTypeStr = parts[1];
                    string dataUrl = parts[2];
                    OnLog?.Invoke($"Received new job. Type: {taskTypeStr}");
                    var task = new MathTask
                    {
                        DataUrl = dataUrl
                    };

                    // Chuyển đổi string TASK_TYPE thành enum TaskType
                    if (Enum.TryParse<TaskType>(taskTypeStr, true, out var taskType))
                    {
                        task.Type = taskType;
                    }
                    else
                    {
                        task.Type = TaskType.UNKNOW;
                    }

                    _ = Task.Run(async () =>
                    {
                        // 1. Tải file (sử dụng tên file cố định)
                        string localPath = await downloader.DownloadDataFileAsync(task.DataUrl, TASK_DATA_FILENAME);

                        if (!string.IsNullOrEmpty(localPath))
                        {
                            // 2. Nếu tải thành công, gán đường dẫn và đưa vào hàng đợi xử lý
                            task.LocalFilePath = localPath;
                            processor.EnqueueTask(task);
                        }
                        else
                        {
                            OnLog?.Invoke($"Failed to download data. Task aborted.");
                            // Gửi tin nhắn lỗi về Master
                            _ = sendmess("RESULT|Error: Failed to download data");
                        }
                    });
                       
                }
                catch (Exception ex)
                {
                    OnLog?.Invoke($"Error parsing task from master: {ex.Message}");
                    _ = sendmess($"RESULT|Error: {ex.Message}");
                }
            }
            else
            {
                OnLog?.Invoke($"Received a non-task or malformed message: {message}");
            }
        }
    }
}