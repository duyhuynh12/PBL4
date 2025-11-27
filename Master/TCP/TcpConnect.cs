using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Master
{
    public class TcpConnect
    {
        public string IP { get; }
        public int Port { get; }

        // Thay TcpClient bằng Socket
        private Socket socket;
        private bool isRunning = true;

        public event Action<string, int> OnDisconnected;
        public event Action<string, int, string> OnMessageReceived;

        // Constructor nhận vào Socket đã kết nối (từ TcpManager)
        public TcpConnect(string ip, int port, Socket clientSocket)
        {
            IP = ip;
            Port = port;
            socket = clientSocket;

            // Chạy luồng lắng nghe
            _ = Task.Run(ListenForMessages);
        }

        private async Task ListenForMessages()
        {
            byte[] buffer = new byte[1024];
            var bufferSegment = new ArraySegment<byte>(buffer);

            try
            {
                while (isRunning && socket.Connected)
                {
                    // Dùng ReceiveAsync của Socket
                    int bytesRead = await socket.ReceiveAsync(bufferSegment, SocketFlags.None);

                    if (bytesRead == 0) // Kết nối bị đóng từ phía kia
                    {
                        break;
                    }

                    string msg = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    OnMessageReceived?.Invoke(IP, Port, msg);
                }
            }
            catch (Exception)
            {
                // Lỗi mạng hoặc đóng socket
            }
            finally
            {
                HandleDisconnect();
            }
        }

        public async void SendMessage(string message)
        {
            if (socket == null || !socket.Connected) return;

            try
            {
                byte[] data = Encoding.UTF8.GetBytes(message);
                var dataSegment = new ArraySegment<byte>(data);

                // Dùng SendAsync của Socket
                await socket.SendAsync(dataSegment, SocketFlags.None);
            }
            catch (Exception)
            {
                HandleDisconnect();
            }
        }

        public void Disconnect()
        {
            HandleDisconnect();
        }

        private void HandleDisconnect()
        {
            if (!isRunning) return; // Đã xử lý rồi thì thôi

            isRunning = false;
            if (socket != null)
            {
                try
                {
                    socket.Shutdown(SocketShutdown.Both);
                    socket.Close();
                }
                catch { }
            }
            OnDisconnected?.Invoke(IP, Port);
        }
    }
}