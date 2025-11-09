using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Master.Tasks
{
    public static class FileSplitter
    {
        public static (List<string> chunks, int totalCount) SplitNumbers(string filePath, int parts)
        {
            string content = File.ReadAllText(filePath).Trim();
            var numbers = content.Split(new[] { ',', ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                                 .Select(double.Parse)
                                 .ToList();

         
            int totalCount = numbers.Count;

            int chunkSize = (int)Math.Ceiling((double)numbers.Count / parts);
            var result = new List<string>();

            for (int i = 0; i < parts; i++)
            {
                var chunk = numbers.Skip(i * chunkSize).Take(chunkSize);
                if (chunk.Any())
                    result.Add(string.Join(",", chunk));
            }

            // Trả về cả 2 giá trị
            return (result, totalCount);
        }

        // Chia file chứa nhiều ma trận (cách nhau bằng dòng trống)
        public static List<string> SplitMatrices(string filePath, int parts)
        {
            string content = File.ReadAllText(filePath).Trim();

            // Tách theo 2 dòng trống
            var matrices = content.Split(new[] { "\r\n\r\n", "\n\n" }, StringSplitOptions.RemoveEmptyEntries)
                                  .Select(m => m.Trim())
                                  .ToList();

            int chunkSize = (int)Math.Ceiling((double)matrices.Count / parts);
            var result = new List<string>();

            for (int i = 0; i < parts; i++)
            {
                var chunk = matrices.Skip(i * chunkSize).Take(chunkSize);
                if (chunk.Any())
                    result.Add(string.Join("\n\n", chunk));
            }

            return result;
        }
    }
}
