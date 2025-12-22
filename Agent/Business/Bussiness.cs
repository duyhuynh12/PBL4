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

        // Biến cờ quan trọng để kiểm soát vòng lặp kết nối lại
        private bool isReconnecting = false;

        public event Action<string> OnLog;
        public event Action<MathTask> OnTaskReceived;
        public event Action<string, object> OnTaskResult;
        public event Action<bool> OnConnectionStatusChanged;
        public event Action<AgentStatus> OnStatusUpdate;

        public Bussiness()
        {
            // Khởi tạo các thành phần xử lý
            processor = new ParallelProcessor();
            processor.OnProcessingCompleted += HandleProcessingCompleted;
            processor.OnLog += (log) => OnLog?.Invoke(log);

            downloader = new DataDownloader();
            downloader.OnLog += (log) => OnLog?.Invoke(log);
        }

        private void HandleProcessingCompleted(MathTask task)
        {
            string resultMessage;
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
            OnStatusUpdate?.Invoke(AgentStatus.Idle);
        }

        // --- CORE LOGIC: KẾT NỐI (Đã sửa lại hoàn toàn) ---
        public async Task<bool> ConnectMASTER()
        {
            // 1. Dọn dẹp socket cũ nếu có (Tránh lỗi Socket leak)
            if (tcp != null)
            {
                tcp.OnMessageReceived -= HandleMess;
                tcp.OnDisconnected -= HandleDisconnection;
                tcp.Disconnect();
                tcp = null;
            }

            // 2. Lấy thông tin Server
            var Info = await GetAPI.GetServerInfo();
            if (string.IsNullOrEmpty(Info.ip) || Info.port == 0)
            {
                OnLog?.Invoke("Error: Could not retrieve Master IP from API.");

                // Nếu đang không trong quá trình reconnect thì tự động kích hoạt
                if (!isReconnecting) _ = Reconnect();
                return false;
            }

            // 3. Khởi tạo Socket mới
            tcp = new ConnectTCP();
            tcp.OnMessageReceived += HandleMess;
            tcp.OnDisconnected += HandleDisconnection;

            // 4. Thử kết nối
            OnLog?.Invoke($"Connecting to {Info.ip}:{Info.port}...");
            bool connected = await tcp.Connect(Info.ip, Info.port);

            if (connected)
            {
                OnLog?.Invoke($"Connected to master {Info.ip}:{Info.port}");

                // Quy trình đăng nhập mạng
                OnStatusUpdate?.Invoke(AgentStatus.Registering);
                await sendmess("REGISTER");
                OnLog?.Invoke("Sent: REGISTER");

                OnStatusUpdate?.Invoke(AgentStatus.Idle);

                // Khởi động Heartbeat
                _ = Task.Run(HeartbeatLoop);
            }
            else
            {
                OnLog?.Invoke("Connect to Master failed!");
                OnStatusUpdate?.Invoke(AgentStatus.Disconnected);

                // Nếu thất bại và chưa chạy reconnect thì kích hoạt
                if (!isReconnecting) _ = Reconnect();
            }
            return connected;
        }

        // --- LOGIC RECONNECT: Vòng lặp duy nhất (Đã fix đệ quy) ---
        private async Task Reconnect()
        {
            // Nếu đã có một luồng đang chạy reconnect rồi thì thôi, không chạy thêm
            if (isReconnecting) return;
            isReconnecting = true;

            OnLog?.Invoke("Starting reconnection loop...");
            OnStatusUpdate?.Invoke(AgentStatus.Reconnecting);

            // Vòng lặp: Chạy mãi cho đến khi kết nối được thì thôi
            while (true)
            {
                // Gọi hàm kết nối (Hàm này giờ chỉ trả về True/False chứ không gọi lại Reconnect nữa)
                bool success = await ConnectMASTER();

                if (success)
                {
                    OnLog?.Invoke("Reconnection Successful!");
                    isReconnecting = false; // Tắt cờ để thoát vòng lặp
                    return; // Thoát khỏi hàm
                }

                OnLog?.Invoke("Reconnect failed. Retrying in 5 seconds...");
                await Task.Delay(5000); // Chờ 5s trước khi thử lại
            }
        }

        private async Task HeartbeatLoop()
        {
            try
            {
                // Sửa điều kiện lặp: Chạy chừng nào chưa bật cờ Reconnect
                // Thay vì chỉ dựa vào tcp.isConnect (vì nó có thể false trước khi event kịp bắn)
                while (!isReconnecting)
                {
                    await Task.Delay(10000);

                    // Kiểm tra kỹ lại trước khi gửi
                    if (tcp != null && tcp.isConnect)
                    {
                        await sendmess("HEARTBEAT");
                    }
                    else
                    {
                        // Nếu đến lượt gửi Heartbeat mà thấy mất kết nối -> Kích hoạt cứu hộ ngay
                        if (!isReconnecting)
                        {
                            OnLog?.Invoke("Heartbeat lỗi: Mất kết nối.");
                            HandleDisconnection();
                            break; // Thoát vòng lặp hiện tại để Reconnect tạo vòng mới
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                OnLog?.Invoke($"Heartbeat stopped: {ex.Message}");
                if (!isReconnecting) HandleDisconnection();
            }
        }

        private void HandleDisconnection()
        {
            // Chỉ xử lý nếu không phải do mình chủ động ngắt (isReconnecting giúp tránh conflict)
            if (!isReconnecting)
            {
                OnLog?.Invoke("Connection to Master lost.");
                OnConnectionStatusChanged?.Invoke(false);
                OnStatusUpdate?.Invoke(AgentStatus.Disconnected);

                // Kích hoạt luồng kết nối lại
                _ = Reconnect();
            }
        }

        public void Disconnect()
        {
            // Hàm này dùng khi người dùng chủ động bấm tắt
            isReconnecting = false; // Ngăn không cho reconnect chạy
            tcp?.Disconnect();
            OnLog?.Invoke("Agent stopped manually.");
            OnStatusUpdate?.Invoke(AgentStatus.Disconnected);
        }

        public async Task sendmess(string message)
        {
            // Kiểm tra kết nối
            if (tcp != null && tcp.isConnect)
            {
                await tcp.Send(message);
            }
            else
            {
                // --- SỬA LOGIC TẠI ĐÂY ---

                // Nếu không gửi được tin VÀ chưa chạy Reconnect
                if (!isReconnecting)
                {
                    OnLog?.Invoke("Lỗi gửi tin: Socket đã mất kết nối. Đang kích hoạt Reconnect...");

                    // ÉP BUỘC GỌI HÀM XỬ LÝ MẤT KẾT NỐI
                    HandleDisconnection();
                }
            }
        }

        private void HandleMess(string message)
        {
            if (message == "HEARTBEAT" || message == "REGISTER") return;

            OnLog?.Invoke("Received: " + message);

            var parts = message.Split(new[] { " | " }, StringSplitOptions.None);

            if (parts.Length == 3 && parts[0].Equals("task", StringComparison.OrdinalIgnoreCase))
            {
                // ... (Phần xử lý Task giữ nguyên như cũ) ...
                try
                {
                    string taskTypeStr = parts[1];
                    string dataUrl = parts[2];
                    OnLog?.Invoke($"Received new job. Type: {taskTypeStr}");

                    var task = new MathTask { DataUrl = dataUrl };
                    if (Enum.TryParse<TaskType>(taskTypeStr, true, out var taskType)) task.Type = taskType;
                    else task.Type = TaskType.UNKNOWN;

                    _ = Task.Run(async () =>
                    {
                        OnStatusUpdate?.Invoke(AgentStatus.Downloading);
                        string uniqueFilename = $"{DateTime.Now:yyyyMMdd_HHmmss}_{taskTypeStr}.dat";
                        string localPath = await downloader.DownloadDataFileAsync(task.DataUrl, uniqueFilename);

                        if (!string.IsNullOrEmpty(localPath))
                        {
                            task.LocalFilePath = localPath;
                            OnTaskReceived?.Invoke(task);
                            OnStatusUpdate?.Invoke(AgentStatus.Processing);
                            processor.EnqueueTask(task);
                        }
                        else
                        {
                            OnLog?.Invoke($"Failed to download data. Task aborted.");
                            _ = sendmess("RESULT|Error: Failed to download data");
                            OnStatusUpdate?.Invoke(AgentStatus.Idle);
                        }
                    });
                }
                catch (Exception ex)
                {
                    OnLog?.Invoke($"Error parsing task: {ex.Message}");
                    _ = sendmess($"RESULT|Error: {ex.Message}");
                    OnStatusUpdate?.Invoke(AgentStatus.Idle);
                }
            }
            else
            {
                OnLog?.Invoke($"Received a non-task message: {message}");
            }
        }
    }
}