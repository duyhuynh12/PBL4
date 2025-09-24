using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Master
{
    public class TcpConnect
    {
        public string IP { get; }
        public int Port { get; }
        private TcpClient client;
        private Thread listenThread;

        public event Action<string, int> OnDisconnected;

        public TcpConnect(string ip, int port, TcpClient tcpClient)
        {
            IP = ip;
            Port = port;
            client = tcpClient;

            // Bắt đầu luồng lắng nghe
            listenThread = new Thread(ListenForDisconnect);
            listenThread.IsBackground = true;
            listenThread.Start();
        }

        private void ListenForDisconnect()
        {
            try
            {
                var stream = client.GetStream();
                byte[] buffer = new byte[1024];

                while (true)
                {
                    int bytesRead = stream.Read(buffer, 0, buffer.Length);
                    if (bytesRead == 0) // client đóng socket
                    {
                        break;
                    }

                    // (Nếu bạn muốn nhận message thì xử lý ở đây)
                    string msg = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    Console.WriteLine($"[{IP}:{Port}] {msg}");
                }
            }
            catch
            {
                // Bị lỗi đọc (network drop)
            }
            finally
            {
                OnDisconnected?.Invoke(IP, Port);
            }
        }

        public void SendMessage(string message)
        {
            if (client != null && client.Connected)
            {
                try
                {
                    var stream = client.GetStream();
                    byte[] buffer = Encoding.UTF8.GetBytes(message);
                    stream.Write(buffer, 0, buffer.Length);
                }
                catch
                {
                    Disconnect();
                    OnDisconnected?.Invoke(IP, Port);
                }
            }
        }

        public void Disconnect()
        {
            try
            {
                client?.Close();
            }
            catch { }
        }
    }
}
