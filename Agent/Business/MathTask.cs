using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Agent
{
    public enum TaskType
    {
        SUM_RANGE,
        AVERAGE,
        VECTOR_DOT_PRODUCT,
        STATISTICS_STD_DEV,
        MATRIX_ADD
    }
    public class MathTask
    {
        public string TaskId { get; set; }
        public TaskType Type { get; set; }
        public List<string> Parameters { get; set; }
        public object Result { get; set; }

        public MathTask()
        {
            Parameters = new List<string>();
        }
    }
}
