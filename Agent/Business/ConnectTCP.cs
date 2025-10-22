using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Agent
{
    public class ConnectTCP
    {
        private TcpClient tcpClient;
        private NetworkStream tcpStream;

        //Hủy task lắng nghe khi ngắt kết nối
        private CancellationTokenSource cts;

        public bool isConnect => tcpClient != null && tcpClient.Connected;

        public event Action<string> OnMessageReceived;
        public event Action OnDisconnected;

        // Kết nối Master
        public async Task<bool> Connect (string ip, int port)
        {
            try
            {
                tcpClient = new TcpClient();
                await tcpClient.ConnectAsync(ip, port);
                tcpStream = tcpClient.GetStream();

                cts = new CancellationTokenSource();

                // Chạy task lắng nghe tin nhắn từ master
                _ = Task.Run(() => ListenForMess(cts.Token));

                Console.WriteLine($"[Agent] Connected to Master {ip}:{port}");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("[Agent] Loi khi ket noi: " + ex.Message);
                return false;
            }
        }

        //Ngat ket noi
        public void Disconnect()
        {
            try
            {
                cts?.Cancel();
                tcpClient?.Close();
                tcpStream?.Close();

                Console.WriteLine("[Agent] disconnected from master");
            }
            catch(Exception ex)
            {
                Console.WriteLine("[Agent] loi khi disconnect: " + ex.Message);
            }
        }

        //Lang nghe tin nhan tu master
        private async Task ListenForMess(CancellationToken token)
                {
                    byte[] buffer = new byte[8192];
            try
            {
                while (!token.IsCancellationRequested)
                {
                    int bytesRead = await tcpStream.ReadAsync(buffer, 0, buffer.Length);
                    if (bytesRead == 0)
                    {
                        Console.WriteLine("[Agent] master da dong ket noi");
                        OnDisconnected?.Invoke();
                        break;
                    }

                    string mess = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    OnMessageReceived?.Invoke(mess); //goi event
                }
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("[Agent] Listening task was canceled.");
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    Console.WriteLine("[Agent] loi khi nhan mess: " + ex.Message);
                }
                }
            }

        //Gui tin nhan toi master

        public async Task Send(string mess)
        {
            if (!isConnect) return;

            try
            {
                byte[] data = Encoding.UTF8.GetBytes(mess);
                await tcpStream.WriteAsync(data, 0, data.Length);
            } catch (Exception ex)
            {
                Console.WriteLine("[Agent] loi khi gui message: " + ex.Message);
                OnDisconnected?.Invoke();
            }
        }
    }
}
