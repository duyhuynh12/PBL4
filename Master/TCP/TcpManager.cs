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
                    string key = $"{ip}:{port}";

                    var connection = new TcpConnect(ip, port, client);
                    connection.OnDisconnected += (cip, cport) =>
                    {
                        RemoveConnection(cip, cport);
                    };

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

        public bool AddConnection(string ip, int port)
        {
            try
            {
                TcpClient client = new TcpClient();
                client.Connect(ip, port);

                var connection = new TcpConnect(ip, port, client);
                connection.OnDisconnected += (cip, cport) =>
                {
                    RemoveConnection(cip, cport);
                };

                string key = $"{ip}:{port}";
                lock (clients)
                {
                    clients[key] = connection;
                }

                OnClientConnected?.Invoke(ip, port);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void SendMessage(string ip, int port, string message)
        {
            string key = $"{ip}:{port}";
            if (clients.TryGetValue(key, out TcpConnect conn))
            {
                conn.SendMessage(message);
            }
        }

        public void RemoveConnection(string ip, int port)
        {
            string key = $"{ip}:{port}";
            if (clients.TryGetValue(key, out TcpConnect conn))
            {
                conn.Disconnect();
                lock (clients)
                {
                    clients.Remove(key);
                }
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
    }
}
