using System;
using System.Collections.Generic;
using System.Net;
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

        public TcpConnect(string ip, int port, TcpClient tcpClient)
        {
            IP = ip;
            Port = port;
            client = tcpClient;
        }

        public void SendMessage(string message)
        {
            if (client != null && client.Connected)
            {
                var stream = client.GetStream();
                byte[] buffer = Encoding.UTF8.GetBytes(message);
                stream.Write(buffer, 0, buffer.Length);
            }
        }

        public void Disconnect()
        {
            if (client != null)
            {
                client.Close();
            }
        }
    }
}
