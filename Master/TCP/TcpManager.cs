using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Master
{
    public class TcpManager
    {
        // Thay TcpListener bằng Socket
        private Socket serverSocket;

        private readonly Dictionary<string, TcpConnect> clients = new Dictionary<string, TcpConnect>();
        private bool isRunning = false;

        public event Action<string, int> OnClientConnected;
        public event Action<string, int> OnClientDisconnected;
        public event Action<string, int, string> OnMessageReceived;

        public void Start(int port)
        {
            string localIP = PostAPI.GetLocalIPAddress();
            IPEndPoint localEndPoint = new IPEndPoint(IPAddress.Parse(localIP), port);

            // Khởi tạo Server Socket
            serverSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

            try
            {
                // Bind và Listen (Thay thế cho TcpListener.Start)
                serverSocket.Bind(localEndPoint);
                serverSocket.Listen(100); // Backlog: số lượng kết nối chờ tối đa

                isRunning = true;

                // Chạy task chấp nhận kết nối
                _ = Task.Run(AcceptClientsLoop);

                Console.WriteLine($"Server started on {localIP}:{port}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error starting server: {ex.Message}");
            }
        }

        private async Task AcceptClientsLoop()
        {
            while (isRunning)
            {
                try
                {
                    // Chấp nhận kết nối (Thay thế cho AcceptTcpClient)
                    Socket clientSocket = await serverSocket.AcceptAsync();

                    // Lấy thông tin IP/Port
                    var endpoint = (IPEndPoint)clientSocket.RemoteEndPoint;
                    string ip = endpoint.Address.ToString();
                    int port = endpoint.Port;
                    string key = Key(ip, port);

                    // Tạo đối tượng TcpConnect quản lý socket này
                    var connection = new TcpConnect(ip, port, clientSocket);

                    // Đăng ký sự kiện
                    connection.OnMessageReceived += (cip, cport, msg) =>
                    {
                        OnMessageReceived?.Invoke(cip, cport, msg);
                    };

                    connection.OnDisconnected += (cip, cport) => RemoveConnection(cip, cport);

                    lock (clients)
                    {
                        clients[key] = connection;
                    }

                    OnClientConnected?.Invoke(ip, port);
                }
                catch (ObjectDisposedException)
                {
                    // Socket bị đóng (khi gọi Stop) -> Thoát vòng lặp
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Accept error: {ex.Message}");
                }
            }
        }

        // Logic gửi tin nhắn giữ nguyên, chỉ thay đổi bên trong TcpConnect
        public void SendMessage(string ip, int port, string message)
        {
            string key = Key(ip, port);
            if (clients.TryGetValue(key, out TcpConnect conn))
            {
                conn.SendMessage(message);
            }
        }

        public void RemoveConnection(string ip, int port)
        {
            string key = Key(ip, port);
            TcpConnect conn = null;

            lock (clients)
            {
                if (clients.TryGetValue(key, out conn))
                {
                    clients.Remove(key);
                }
            }

            if (conn != null)
            {
                conn.Disconnect(); // Đóng socket
                OnClientDisconnected?.Invoke(ip, port);
            }
        }

        public void Stop()
        {
            isRunning = false;

            // Đóng socket server để ngắt vòng lặp Accept
            if (serverSocket != null)
            {
                try { serverSocket.Close(); } catch { }
            }

            lock (clients)
            {
                foreach (var conn in clients.Values)
                {
                    conn.Disconnect(); // Ngắt kết nối tất cả client
                }
                clients.Clear();
            }
        }

        private static string Key(string ip, int port) => $"{ip}:{port}";
    }
}