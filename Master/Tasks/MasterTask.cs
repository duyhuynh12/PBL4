using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Master.Tasks
{
    public class MasterTask
    {
        public string TaskId { get; private set; }
        public string TaskType { get; set; }
        public string FilePath { get; set; } 
        public string DataUrl { get; set; }  // URL sau khi upload
        public AgentInfo AssignedAgent { get; set; } // Agent đang làm task này

        public MasterTask(string taskType, string chunkContent)
        {
            TaskId = Guid.NewGuid().ToString("N").Substring(0, 10);
            TaskType = taskType;

            // Lưu chunk vào file tạm
            FilePath = Path.Combine(Path.GetTempPath(), $"{TaskId}_{TaskType}.txt");
            File.WriteAllText(FilePath, chunkContent);
        }
    }
}
