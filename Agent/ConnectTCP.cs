using System;
using System.Net.Sockets;
using System.Text;

namespace Agent
{
    public class ConnectTCP
    {
        public event Action<string> OnMessageReceived;

        public void Connect(string serverIP, int serverPort)
        {
            try
            {
                using (TcpClient client = new TcpClient(serverIP, serverPort))
                using (NetworkStream stream = client.GetStream())
                {
                    byte[] buffer = new byte[1024];
                    int bytesRead = stream.Read(buffer, 0, buffer.Length);
                    string message = Encoding.UTF8.GetString(buffer, 0, bytesRead);

                    OnMessageReceived?.Invoke(message);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi kết nối tới Master: " + ex.Message);
            }
        }
    }
}
