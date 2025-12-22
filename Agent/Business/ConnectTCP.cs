using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Agent
{
    public class ConnectTCP
    {
        
        private Socket clientSocket;

        // Cờ kiểm soát vòng lặp lắng nghe
        private bool isListening = false;

        public bool isConnect => clientSocket != null && clientSocket.Connected;

        public event Action<string> OnMessageReceived;
        public event Action OnDisconnected;

        // Kết nối Master dùng Socket
        public async Task<bool> Connect(string ip, int port)
        {
            try
            {
                // Khởi tạo Socket TCP/IP
                // AddressFamily.InterNetwork = IPv4
                // SocketType.Stream = TCP (nếu UDP thì dùng Dgram)
                // ProtocolType.Tcp = Giao thức TCP
                clientSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

                // Kết nối bất đồng bộ
                await clientSocket.ConnectAsync(IPAddress.Parse(ip), port);

                isListening = true;
                // Chạy task lắng nghe tin nhắn
                _ = Task.Run(ListenForMess);

                Console.WriteLine($"[Agent] Connected to Master {ip}:{port} via Socket");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("[Agent] Loi khi ket noi (Socket): " + ex.Message);
                return false;
            }
        }

        // Ngắt kết nối
        public void Disconnect()
        {
            try
            {
                isListening = false;
                if (clientSocket != null)
                {
                    // Đóng Socket đúng quy trình
                    clientSocket.Shutdown(SocketShutdown.Both);
                    clientSocket.Close();
                }
                Console.WriteLine("[Agent] disconnected from master");
            }
            catch (Exception ex)
            {
                Console.WriteLine("[Agent] loi khi disconnect: " + ex.Message);
            }
        }

        // Lắng nghe tin nhắn từ master 
        private async Task ListenForMess()
        {
            // Buffer đệm để nhận dữ liệu
            byte[] buffer = new byte[8192];

            // Segment bộ nhớ để dùng với ReceiveAsync
            var bufferSegment = new ArraySegment<byte>(buffer);

            try
            {
                while (isListening && clientSocket.Connected)
                {
                    // Nhận dữ liệu bất đồng bộ trực tiếp từ Socket
                    int bytesRead = await clientSocket.ReceiveAsync(bufferSegment, SocketFlags.None);

                    if (bytesRead == 0)
                    {
                        Console.WriteLine("[Agent] master da dong ket noi (Socket closed)");
                        HandleDisconnect();
                        break;
                    }

                    string mess = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    OnMessageReceived?.Invoke(mess);
                }
            }
            catch (SocketException)
            {
                // Lỗi socket thường gặp khi ngắt kết nối đột ngột
                HandleDisconnect();
            }
            catch (Exception ex)
            {
                if (isListening) // Chỉ báo lỗi nếu mình không chủ động ngắt
                {
                    Console.WriteLine("[Agent] loi khi nhan mess: " + ex.Message);
                    HandleDisconnect();
                }
            }
        }

        // Gửi tin nhắn tới master 
        public async Task Send(string mess)
        {
            if (!isConnect) return;

            try
            {
                byte[] data = Encoding.UTF8.GetBytes(mess);
                var dataSegment = new ArraySegment<byte>(data);

                // Gửi dữ liệu trực tiếp qua Socket
                await clientSocket.SendAsync(dataSegment, SocketFlags.None);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[Agent] loi khi gui message: " + ex.Message);
                HandleDisconnect();
            }
        }

        private void HandleDisconnect()
        {
            if (isListening)
            {
                isListening = false;
               try
                {
                    if (clientSocket != null)
                    {
                        clientSocket.Shutdown(SocketShutdown.Both);
                        clientSocket.Close();
                        clientSocket.Dispose();
                        clientSocket = null;
                    }
                }catch
                {
                    Console.WriteLine("[ConnectTCP] Socket closed/disposed.");
                    OnDisconnected?.Invoke();
                }
            }
        }
    }
}