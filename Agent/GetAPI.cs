using System;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Agent
{
    public class GetAPI
    {
        public static async Task<(string ip, int port)> GetServerInfo()
        {
            using (HttpClient client = new HttpClient())
            {
                try
                {
                    HttpResponseMessage response = await client.GetAsync(Config.ApiUrl);
                    string result = await response.Content.ReadAsStringAsync();

                    // API trả về JSON dạng {"ip": "192.168.1.5", "port": 6000}
                    JObject json = JObject.Parse(result);
                    string ip = json["ip"]?.ToString();
                    int port = int.Parse(json["port"]?.ToString() ?? "0");

                    return (ip, port);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Lỗi khi GET từ API: " + ex.Message);
                    return (null, 0);
                }
            }
        }
    }
}
