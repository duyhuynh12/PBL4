using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Master
{
    public class ConnectTCP
    {
        private TcpListener listener;
        private Thread tcpThread;

        public event Action<string, int> OnClientConnected;

        public void Start()
        {
            string localIP = PostAPI.GetLocalIPAddress();
            listener = new TcpListener(IPAddress.Parse(localIP), Config.TcpPort);
            listener.Start();

            tcpThread = new Thread(ListenForClients);
            tcpThread.IsBackground = true;
            tcpThread.Start();
        }

        private void ListenForClients()
        {
            while (true)
            {
                try
                {
                    TcpClient client = listener.AcceptTcpClient();
                    var endpoint = client.Client.RemoteEndPoint as IPEndPoint;
                    string clientIP = endpoint.Address.ToString();
                    int clientPort = endpoint.Port;

                    OnClientConnected?.Invoke(clientIP, clientPort);

                    NetworkStream stream = client.GetStream();
                    byte[] buffer = Encoding.UTF8.GetBytes("Xin chào từ server!");
                    stream.Write(buffer, 0, buffer.Length);

                    client.Close();
                }
                catch { break; }
            }
        }

        public void Stop()
        {
            listener?.Stop();
            tcpThread?.Abort();
        }
    }
}
