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
        private bool isRunning = true;

        public event Action<string, int> OnDisconnected;
        public event Action<string, int, string> OnMessageReceived;

        public TcpConnect(string ip, int port, TcpClient tcpClient)
        {
            IP = ip;
            Port = port;
            client = tcpClient;

            listenThread = new Thread(ListenForMessages);
            listenThread.IsBackground = true;
            listenThread.Start();
        }

        private void ListenForMessages()
        {
            try
            {
                var stream = client.GetStream();
                byte[] buffer = new byte[1024];

                while (isRunning)
                {
                    int bytesRead = stream.Read(buffer, 0, buffer.Length);
                    if (bytesRead == 0) // remote đóng socket
                        break;

                    string msg = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    OnMessageReceived?.Invoke(IP, Port, msg);
                }
            }
            catch
            {
                // network drop hoặc đóng socket
            }
            finally
            {
                OnDisconnected?.Invoke(IP, Port);
            }
        }

        public void SendMessage(string message)
        {
            if (client == null || !client.Connected)
                return;

            try
            {
                var stream = client.GetStream();
                if (stream.CanWrite)
                {
                    byte[] buffer = Encoding.UTF8.GetBytes(message);
                    stream.Write(buffer, 0, buffer.Length);
                }
            }
            catch (Exception)
            {
                Disconnect();
                OnDisconnected?.Invoke(IP, Port);
            }
        }

        public void Disconnect()
        {
            try
            {
                isRunning = false;
                client?.Close();
            }
            catch { }
        }
    }
}
