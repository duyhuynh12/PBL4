using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Master.Tasks
{
    public class FileTask
    {
        public string FilePath { get; private set; }
        public string FileName { get; private set; }
        public string[] Lines { get; private set; }

        public FileTask(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("File không tồn tại", path);

            FilePath = path;
            FileName = Path.GetFileName(path);
            Lines = File.ReadAllLines(path);
        }

        public int LineCount => Lines.Length;
    }
}