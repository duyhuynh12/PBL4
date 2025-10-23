using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Master
{
    public class PostAPI
    {
        public static string GetLocalIPAddress()
        {
            string localIP = "127.0.0.1";
            var host = Dns.GetHostEntry(Dns.GetHostName());
            foreach (var ip in host.AddressList)
            {
                if (ip.AddressFamily == AddressFamily.InterNetwork)
                {
                    if (!ip.ToString().StartsWith("169.254"))
                    {
                        localIP = ip.ToString();
                        break;
                    }
                }
            }
            return localIP;
        }

        public static async Task PostServerInfo(string ip)
        {
            using (HttpClient client = new HttpClient())
            {
                string jsonData = $"{{\"ip\": \"{ip}\", \"port\": {Config.TcpPort}}}";

                var content = new StringContent(jsonData, Encoding.UTF8, "application/json");
                try
                {
                    HttpResponseMessage response = await client.PostAsync(Config.ApiUpdateServer, content);
                    string result = await response.Content.ReadAsStringAsync();
                    Console.WriteLine("Đã POST lên API: " + result);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Lỗi khi POST lên API: " + ex.Message);
                }
            }
        }

        public static async Task PostData(int agentId, string taskJson)
        {
            using (HttpClient client = new HttpClient())
            {
                var content = new StringContent(taskJson, Encoding.UTF8, "application/json");

                try
                {
                    HttpResponseMessage response = await client.PostAsync(Config.ApiUpload, content);
                    string result = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"Đã POST data cho agent {agentId}: " + result);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Lỗi khi POST dữ liệu: " + ex.Message);
                }
            }
        }

        public static async Task<string> PostFileAndGetUrl(string filePath)
        {
            string content = File.ReadAllText(filePath);

            using (var client = new HttpClient())
            {
                try
                {
                    // Gọi API /upload (không có itemId)
                    string apiUrl = $"{Config.ApiUpload}";

                    var httpContent = new StringContent(content, Encoding.UTF8, "text/plain");
                    var response = await client.PostAsync(apiUrl, httpContent);

                    if (!response.IsSuccessStatusCode)
                    {
                        string err = await response.Content.ReadAsStringAsync();
                        throw new Exception($"Upload failed ({response.StatusCode}): {err}");
                    }

                    // Đọc JSON trả về
                    string json = await response.Content.ReadAsStringAsync();
                    dynamic data = Newtonsoft.Json.JsonConvert.DeserializeObject(json);

                    string url = (string)data.url;
                    Console.WriteLine($"✅ Upload thành công: {url}");
                    return url;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("❌ Lỗi khi upload file: " + ex.Message);
                    return null;
                }
            }
        }
    }
}
