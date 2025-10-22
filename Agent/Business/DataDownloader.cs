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
        private static readonly HttpClient httpClient = new HttpClient();
        public event Action<string> OnLog;

        public async Task<string> DownloadDataFileAsync (string url, string localFilename)
        {
            try
            {
                string dataDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "task_data");
                Directory.CreateDirectory(dataDirectory);

                string localFilePath = Path.Combine(dataDirectory, localFilename);

                OnLog?.Invoke($"Downloading data from {url}");
                HttpResponseMessage response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();

                using (var contentStream = await response.Content.ReadAsStreamAsync())
                using (var fileStream = new FileStream (localFilePath,FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
                {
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
