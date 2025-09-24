using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Master.Tasks
{
    public static class FileSplitter
    {
        // Chia file thành các phần bằng nhau theo số agent
        public static List<string[]> Split(FileTask task, int numberOfParts)
        {
            var result = new List<string[]>();
            if (numberOfParts <= 0) throw new ArgumentException("Số agent phải > 0");

            int total = task.LineCount;
            int chunkSize = (int)Math.Ceiling((double)total / numberOfParts);

            for (int i = 0; i < numberOfParts; i++)
            {
                int start = i * chunkSize;
                int end = Math.Min(start + chunkSize, total);

                if (start < end)
                {
                    var chunk = new List<string>();
                    for (int j = start; j < end; j++)
                        chunk.Add(task.Lines[j]);
                    result.Add(chunk.ToArray());
                }
                else
                {
                    result.Add(Array.Empty<string>());
                }
            }
            return result;
        }
    }
}
