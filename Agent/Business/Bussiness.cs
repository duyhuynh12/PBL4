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
        public bool isReconnecting = false;
        private ParallelProcessor processor;
        private readonly DataDownloader downloader;
        private string _cachedIp = "";
        private int _cachedPort = -1;


        public event Action<string> OnLog;
        public event Action<MathTask> OnTaskReceived;
        public event Action<string, object> OnTaskResult; 
        public event Action<bool> OnConnectionStatusChanged;
        public event Action<AgentStatus> OnStatusUpdate;

        public Bussiness()
        {
            tcp = new ConnectTCP();
           
            tcp.OnDisconnected += HandleDisconnection;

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
            //try
            //{
            //    if (File.Exists(task.LocalFilePath))
            //    {
            //        //File.Delete(task.LocalFilePath);
            //        OnLog?.Invoke($"Cleaned up data file: {task.LocalFilePath}");
            //    }
            //}
            //catch (Exception ex)
            //{
            //    OnLog?.Invoke($"Error cleaning up file {task.LocalFilePath}: {ex.Message}");
            //}
        }

        public async Task ConnectMASTER()
        {
            try
            {
                OnLog?.Invoke("Đang lấy thông tin Server từ API...");

                // Lấy thông tin từ API
                var serverInfo = await GetAPI.GetServerInfo();

                if (serverInfo.ip != null && !string.IsNullOrEmpty(serverInfo.ip))
                {
                    // 2. LƯU LẠI VÀO BIẾN CACHE NGAY KHI LẤY ĐƯỢC
                    _cachedIp = serverInfo.ip;
                    _cachedPort = serverInfo.port;

                    OnLog?.Invoke($"Đã lấy được Server: {_cachedIp}:{_cachedPort}");

                    // Kết nối
                    bool success = await tcp.Connect(_cachedIp, _cachedPort);
                    if (success)
                    {
                        OnLog?.Invoke("Connect");
                        OnConnectionStatusChanged?.Invoke(true);
                        await sendmess("REGISTER");
                        OnStatusUpdate.Invoke(AgentStatus.Idle);
                        // Bắt đầu vòng lặp Heartbeat
                        _ = Task.Run(HeartbeatLoop);
                    }
                    else
                    {
                        OnLog?.Invoke("Kết nối lần đầu thất bại -> Chuyển sang chế độ tự kết nối lại...");
                        StartReconnect();
                    }
                }
                else
                {
                    OnLog?.Invoke("Không lấy được IP từ API.");
                    OnStatusUpdate?.Invoke(AgentStatus.Reconnecting);
                }
            }
            catch (Exception ex)
            {
                OnLog?.Invoke("Lỗi kết nối lần đầu: " + ex.Message);
            }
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
            bool connected = false;
            while (!connected)
            {
                try
                {
                    string targetIp = _cachedIp;
                    int targetPort = _cachedPort;

                    // 3. LOGIC THÔNG MINH:
                    // Nếu chưa có IP lưu (trường hợp rớt ngay lần đầu), thì mới buộc phải gọi API
                    if (string.IsNullOrEmpty(targetIp))
                    {
                        OnLog?.Invoke("Chưa có IP lưu, đang thử lấy lại từ API...");
                        var info = await GetAPI.GetServerInfo();
                        targetIp = info.ip;
                        targetPort = info.port;
                    }

                    if (!string.IsNullOrEmpty(targetIp))
                    {
                        OnLog?.Invoke($"Đang thử kết nối lại tới {targetIp}:{targetPort}...");

                        // Dùng IP đã lưu để kết nối lại (không cần mạng Internet, chỉ cần mạng LAN)
                        connected = await tcp.Connect(targetIp, targetPort);

                        if (connected)
                        {
                            OnLog?.Invoke("Kết nối lại thành công!");
                            OnStatusUpdate?.Invoke(AgentStatus.Idle);
                            OnConnectionStatusChanged?.Invoke(true);

                            // Gửi REGISTER ngay lập tức
                            await sendmess("REGISTER");

                            // Cập nhật lại cache nếu lỡ như IP có thay đổi (tùy chọn)
                            _cachedIp = targetIp;
                            _cachedPort = targetPort;
                        }
                    }
                }
                catch
                {
                    OnLog?.Invoke("Thử kết nối lại thất bại. Chờ 5s...");
                }

                if (!connected) await Task.Delay(5000);
            }
        }
        

        private void HandleDisconnection()
        {
            if (!isReconnecting)
            {
                OnLog?.Invoke("Phát hiện mất kết nối!");
                OnStatusUpdate?.Invoke(AgentStatus.Reconnecting);
                StartReconnect();
            }
        }
        private void StartReconnect()
        {
            if (isReconnecting) return; // Đã chạy rồi thì thôi
            isReconnecting = true;

            // Chạy trên luồng nền để không treo giao diện
            Task.Run(async () => await ReconnectLoop());
        }
        private async Task ReconnectLoop()
        {
            OnStatusUpdate?.Invoke(AgentStatus.Reconnecting); // Báo GUI là đang quay quay...

            while (isReconnecting)
            {
                try
                {
                    // Nếu chưa có IP (do lỗi lần đầu), cố lấy lại từ API
                    if (string.IsNullOrEmpty(_cachedIp))
                    {
                        var serverInfo = await GetAPI.GetServerInfo();

                        if (serverInfo.ip != null && !string.IsNullOrEmpty(serverInfo.ip))
                        {
                            _cachedIp = serverInfo.ip;
                            _cachedPort = serverInfo.port;
                        }
                    }

                    if (!string.IsNullOrEmpty(_cachedIp))
                    {
                        OnLog?.Invoke($"Đang thử kết nối lại tới {_cachedIp}:{_cachedPort}...");

                        // Thử kết nối
                        bool success = await tcp.Connect(_cachedIp, _cachedPort);

                        if (success)
                        {
                            OnLog?.Invoke("--> Kết nối lại THÀNH CÔNG!");
                            isReconnecting = false; // Tắt cờ Reconnect để thoát vòng lặp

                            await PostConnectActions(); // Làm các việc cần làm (Gửi Register)
                            return; // Thoát hàm
                        }
                    }
                }
                catch (Exception ex)
                {
                    // Lỗi thì cứ lờ đi và thử lại
                    Console.WriteLine("Reconnect error: " + ex.Message);
                }

                OnLog?.Invoke("Thử lại sau 5 giây...");
                await Task.Delay(5000); // Chờ 5s trước khi thử lại
            }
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

                        string uniqueFilename = $"{DateTime.Now:yyyyMMdd_HHmmss}_{taskTypeStr}.dat";

                        string localPath = await downloader.DownloadDataFileAsync(task.DataUrl, uniqueFilename);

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
        private async Task PostConnectActions()
        {
            OnConnectionStatusChanged?.Invoke(true);
            OnStatusUpdate?.Invoke(AgentStatus.Idle); // Đổi màu xanh

            await sendmess("REGISTER"); // Gửi tin báo danh

            // Bắt đầu gửi Heartbeat (nếu chưa chạy)
            _ = Task.Run(HeartbeatLoop);
        }
    }
    
}