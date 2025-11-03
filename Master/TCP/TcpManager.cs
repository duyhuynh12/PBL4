using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Master
{
    public class TcpManager
    {
        private TcpListener listener;
        private Thread listenThread;
        private readonly Dictionary<string, TcpConnect> clients = new Dictionary<string, TcpConnect>();
        private bool isRunning = false;

        public event Action<string, int> OnClientConnected;
        public event Action<string, int> OnClientDisconnected;
        public event Action<string, int, string> OnMessageReceived;
        public void Start(int port)
        {
            string localIP = PostAPI.GetLocalIPAddress();
            listener = new TcpListener(IPAddress.Parse(localIP), port);
            listener.Start();
            isRunning = true;

            listenThread = new Thread(ListenForClients);
            listenThread.IsBackground = true;
            listenThread.Start();
        }

        private void ListenForClients()
        {
            while (isRunning)
            {
                try
                {
                    TcpClient client = listener.AcceptTcpClient();
                    var endpoint = (IPEndPoint)client.Client.RemoteEndPoint;
                    string ip = endpoint.Address.ToString();
                    int port = endpoint.Port;
                    string key = Key(ip, port);

                    var connection = new TcpConnect(ip, port, client);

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
                catch (SocketException)
                {
                    // xảy ra khi listener.Stop() => thoát vòng while
                    break;
                }
                catch
                {
                    // lỗi bất thường khác
                    break;
                }
            }
        }

        

        // ==== ĐÃ BỎ HẲN PUBLIC AddConnection ====
        // public bool AddConnection(string ip, int port) { ... }  // <- Remove

        // Thay bằng hàm private: nếu chưa có thì tự connect và thêm vào bảng
        private bool TryGetOrCreateConnection(string ip, int port, out TcpConnect conn)
        {
            string key = Key(ip, port);

            lock (clients)
            {
                if (clients.TryGetValue(key, out conn))
                    return true;
            }

            // Chưa có -> tự Connect (kết nối outbound tới (ip, port))
            try
            {
                var client = new TcpClient();
                client.Connect(ip, port); // Blocking connect; chạy ngoài UI thread

                var connection = new TcpConnect(ip, port, client);
                connection.OnDisconnected += (cip, cport) => RemoveConnection(cip, cport);

                lock (clients)
                {
                    clients[key] = connection;
                }

                OnClientConnected?.Invoke(ip, port);
                conn = connection;
                return true;
            }
            catch
            {
                conn = null;
                return false;
            }
        }

        public void SendMessage(string ip, int port, string message)
        {
            // Bây giờ SendMessage **tự đảm bảo** có kết nối
            if (!TryGetOrCreateConnection(ip, port, out TcpConnect conn))
                return; // hoặc ném exception/raise event báo lỗi nếu muốn

            conn.SendMessage(message);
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
                conn.Disconnect();
                OnClientDisconnected?.Invoke(ip, port);
            }
        }

        public void Stop()
        {
            isRunning = false;
            listener?.Stop();

            lock (clients)
            {
                foreach (var conn in clients.Values)
                {
                    conn.Disconnect();
                }
                clients.Clear();
            }
        }

        private static string Key(string ip, int port) => $"{ip}:{port}";
    }
}
