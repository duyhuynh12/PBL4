using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Net.Http;
using System.IO;

namespace Agent
{
    public class DataDownloader
    {   
        //Khởi tạo HttpClient 1 lần và tái sử dụng
        private static readonly HttpClient httpClient = new HttpClient();
        public event Action<string> OnLog;

        public async Task<string> DownloadDataFileAsync (string url, string localFilename)
        {
            try
            {
                //1. Xác định thư mục "task_data"
                string dataDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "task_data");
                
                //2. Tạo thư mục nếu nó chưa tồn tại
                Directory.CreateDirectory(dataDirectory);
                
                //3. Tạo đường dẫn file cục bộ đầy đủ
                string localFilePath = Path.Combine(dataDirectory, localFilename);

                OnLog?.Invoke($"Downloading data from {url}");
                
                //4. Gửi yêu cầu GET đến URL
                HttpResponseMessage response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                
                //5. Đảm bảo request thành công
                response.EnsureSuccessStatusCode();
                
                //6. Đọc nội dung (content) dưới dạng stream
                using (var contentStream = await response.Content.ReadAsStreamAsync())
                
                //7. Mở một luồng stream để ghi file ra đĩa 
                using (var fileStream = new FileStream (localFilePath,FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
                {
                    //8. Sao chép luồng từ mạng trực tiếp ra file
                    await contentStream.CopyToAsync(fileStream);
                }

                OnLog?.Invoke($"Data downloaded to {localFilePath}");
                return localFilePath;


            }
            catch (Exception ex)
            {
                OnLog?.Invoke ($"Error downloading data: {ex.Message}");
                return null;
            }
        }
    }
}
