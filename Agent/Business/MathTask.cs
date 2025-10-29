using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Agent
{
    public enum TaskType
    {
        UNKNOWN,
        SUM_RANGE,
        MATRIX_ADD,
        MATRIX_TRANSPOSE,
        SUM_ALL_MATRICES
    }
    public class MathTask
    {
        public TaskType Type { get; set; }
        public string DataUrl { get; set; }
        public string LocalFilePath { get; set; }
        public object Result { get; set; }

        public MathTask()
        {
           
        }
    }
}
