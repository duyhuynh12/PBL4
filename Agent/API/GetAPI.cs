using System;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Agent
{
    public class GetAPI
    {
        private static readonly HttpClient client = new HttpClient(); // tránh tạo mới http client nhiều lần gây socket exhaustion 
        public static async Task<(string ip, int port)> GetServerInfo()
        {

                try
                {
                    // Gọi GET request đến URL  được định nghĩa trong config.ApiUrl 
                    HttpResponseMessage response = await client.GetAsync(Config.ApiUrl);
                    response.EnsureSuccessStatusCode(); // kiểm tra StatusCode nếu mã trả về từ 200-299 thì tiếp tục 

                    //Lấy dữ liệu trả về response body dạng chuỗi JSON 
                    string result = await response.Content.ReadAsStringAsync();

                    // API trả về JSON dạng {"ip": "192.168.1.5", "port": 6000}
                    JObject json = JObject.Parse(result); // chuyển chuỗi JSON thành đối tượng JObject 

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
