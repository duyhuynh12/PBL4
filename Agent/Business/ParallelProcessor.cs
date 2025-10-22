using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Agent
{
    public class ParallelProcessor
    {
        private readonly BlockingCollection<MathTask> taskQueue = new BlockingCollection<MathTask>();

        public event Action<MathTask> OnProcessingCompleted;
        public event Action<string> OnLog;

        public ParallelProcessor()
        {
            Task.Factory.StartNew(ProcessQueue, TaskCreationOptions.LongRunning);
        }

        public void EnqueueTask(MathTask task)
        {
            if (task != null)
            {
                taskQueue.Add(task);
                OnLog?.Invoke($"Task '{task.TaskId}' of type '{task.Type}' has been queued for processing.");
            }
        }

        private void ProcessQueue()
        {
            foreach (var task in taskQueue.GetConsumingEnumerable())
            {
                try
                {
                    OnLog?.Invoke($"Processing task '{task.TaskId}'...");
                    ExecuteTask(task);
                    OnLog?.Invoke($"Finished processing task '{task.TaskId}'. Result: {task.Result}");
                    OnProcessingCompleted?.Invoke(task);
                }
                catch (Exception ex)
                {
                    OnLog?.Invoke($"Error processing task {task.TaskId}: {ex.Message}");
                    task.Result = $"Error: {ex.Message}";
                    OnProcessingCompleted?.Invoke(task);
                }
            }
        }

        
        // PHẦN CẬP NHẬT CHÍNH
        
        private void ExecuteTask(MathTask task)
        {
            // Parameters[0] sẽ chứa toàn bộ chuỗi tham số
            string rawParams = task.Parameters.FirstOrDefault();
            if (rawParams == null) throw new ArgumentException("Parameters cannot be null.");

            switch (task.Type)
            {
                case TaskType.SUM_RANGE:
                    var rangeParams = rawParams.Split(',').Select(long.Parse).ToList();
                    long sum = 0;
                    for (long i = rangeParams[0]; i <= rangeParams[1]; i++) sum += i;
                    task.Result = sum;
                    break;

                case TaskType.AVERAGE:
                    var avgNumbers = rawParams.Split(',').Select(double.Parse).ToList();
                    task.Result = avgNumbers.Average();
                    break;

                case TaskType.VECTOR_DOT_PRODUCT:
                    var vectors = rawParams.Split('|');
                    if (vectors.Length != 2) throw new ArgumentException("Expected two vectors separated by '|'.");

                    var vec1 = ParseVector(vectors[0]);
                    var vec2 = ParseVector(vectors[1]);

                    if (vec1.Count != vec2.Count) throw new ArgumentException("Vectors must have the same dimension.");

                    double dotProduct = vec1.Zip(vec2, (a, b) => a * b).Sum();
                    task.Result = dotProduct;
                    break;

                case TaskType.STATISTICS_STD_DEV:
                    var statNumbers = rawParams.Split(',').Select(double.Parse).ToList();
                    if (statNumbers.Count < 2)
                    {
                        task.Result = 0; // Độ lệch chuẩn của 1 hoặc 0 số là 0
                        break;
                    }
                    double mean = statNumbers.Average();
                    double sumOfSquares = statNumbers.Select(val => (val - mean) * (val - mean)).Sum();
                    // Tính độ lệch chuẩn của tập hợp (population standard deviation)
                    double stdDev = Math.Sqrt(sumOfSquares / statNumbers.Count);
                    task.Result = stdDev;
                    break;

                case TaskType.MATRIX_ADD:
                    var matrices = rawParams.Split('|');
                    if (matrices.Length != 2) throw new ArgumentException("Expected two matrices separated by '|'.");

                    var matrix1 = ParseMatrix(matrices[0]);
                    var matrix2 = ParseMatrix(matrices[1]);

                    if (matrix1.Count != matrix2.Count || matrix1[0].Count != matrix2[0].Count)
                        throw new ArgumentException("Matrices must have the same dimensions for addition.");

                    var resultMatrix = new List<List<double>>();
                    for (int i = 0; i < matrix1.Count; i++)
                    {
                        var newRow = new List<double>();
                        for (int j = 0; j < matrix1[0].Count; j++)
                        {
                            newRow.Add(matrix1[i][j] + matrix2[i][j]);
                        }
                        resultMatrix.Add(newRow);
                    }
                    task.Result = MatrixToString(resultMatrix);
                    break;

                default:
                    throw new NotSupportedException($"Task type '{task.Type}' is not supported.");
            }
        }

        
        // CÁC HÀM PHỤ TRỢ (HELPER METHODS)
       
        private List<double> ParseVector(string vectorStr)
        {
            return vectorStr.Split(',').Select(double.Parse).ToList();
        }

        private List<List<double>> ParseMatrix(string matrixStr)
        {
            return matrixStr.Split(';')
                            .Select(row => row.Split(',').Select(double.Parse).ToList())
                            .ToList();
        }

        private string MatrixToString(List<List<double>> matrix)
        {
            var rows = matrix.Select(row => string.Join(",", row));
            return string.Join(";", rows);
        }
    }
}