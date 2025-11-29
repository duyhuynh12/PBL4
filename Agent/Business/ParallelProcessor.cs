using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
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

        // Định nghĩa các ký tự xuống dòng để parse cho chuẩn
        private readonly char[] newlineChars = new[] { '\r', '\n' };

        public ParallelProcessor()
        {
            Task.Factory.StartNew(ProcessQueue, TaskCreationOptions.LongRunning);
        }

        public void EnqueueTask(MathTask task)
        {
            if (task != null)
            {
                taskQueue.Add(task);
                OnLog?.Invoke($"Task '{task.Type}' queued.");
            }
        }

        private void ProcessQueue()
        {
            foreach (var task in taskQueue.GetConsumingEnumerable())
            {
                try
                {
                    OnLog?.Invoke($"Processing task (File: {task.LocalFilePath})...");
                    ExecuteTask(task);
                    OnLog?.Invoke($"Finished task. Result length: {task.Result?.ToString().Length ?? 0}");
                }
                catch (Exception ex)
                {
                    OnLog?.Invoke($"Error processing task: {ex.Message}");
                    task.Result = $"ERROR: {ex.Message}";
                }
                finally
                {
                    OnProcessingCompleted?.Invoke(task);
                }
            }
        }

        private void ExecuteTask(MathTask task)
        {
            string fileContent = File.ReadAllText(task.LocalFilePath).Trim();

            switch (task.Type)
            {
                case TaskType.SUM_RANGE:
                    var numbers = fileContent.Split(new[] { ',', ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                                             .Select(long.Parse).ToList();
                    task.Result = numbers.Sum();
                    break;

               

                // *** LOGIC QUAN TRỌNG: CỘNG NHIỀU MA TRẬN ***
                case TaskType.SUM_ALL_MATRICES:
                    // 1. Tách file thành danh sách các ma trận (dựa trên 2 dòng trống)
                    var matrices = ParseMultipleMatrices(fileContent);

                    if (matrices.Count == 0) throw new Exception("No matrices found in file.");

                    // 2. Lấy ma trận đầu tiên làm gốc
                    double[,] sumMatrix = matrices[0];

                    // 3. Cộng dồn các ma trận còn lại
                    for (int i = 1; i < matrices.Count; i++)
                    {
                        sumMatrix = AddMatrices(sumMatrix, matrices[i]);
                    }

                    // 4. Chuyển kết quả thành chuỗi để gửi về
                    task.Result = MatrixToString(sumMatrix);
                    break;

                case TaskType.MATRIX_ADD: // (Giữ lại để tương thích ngược nếu cần)
                    var pair = ParseMultipleMatrices(fileContent);
                    if (pair.Count < 2) throw new Exception("Need at least 2 matrices");
                    task.Result = MatrixToString(AddMatrices(pair[0], pair[1]));
                    break;

                default:
                    throw new NotSupportedException($"Task type '{task.Type}' is not supported.");
            }
        }

        // --- CÁC HÀM PHỤ TRỢ ---

        private List<double[,]> ParseMultipleMatrices(string content)
        {
            var list = new List<double[,]>();
            // Tách các khối ma trận bằng 2 dòng trống
            var parts = content.Split(new[] { "\r\n\r\n", "\n\n" }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var p in parts)
            {
                if (!string.IsNullOrWhiteSpace(p))
                    list.Add(ParseMatrix(p.Trim()));
            }
            return list;
        }

        private double[,] ParseMatrix(string matrixString)
        {
            // Tách từng dòng
            var rows = matrixString.Split(newlineChars, StringSplitOptions.RemoveEmptyEntries);
            int rowCount = rows.Length;
            if (rowCount == 0) return new double[0, 0];

            // Tách cột của dòng đầu tiên để biết kích thước
            var firstRowCols = rows[0].Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int colCount = firstRowCols.Length;

            var matrix = new double[rowCount, colCount];

            for (int i = 0; i < rowCount; i++)
            {
                var cols = rows[i].Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                // Nếu dòng này ít cột hơn dòng đầu, hoặc lỗi format -> Báo lỗi hoặc bỏ qua
                for (int j = 0; j < Math.Min(colCount, cols.Length); j++)
                {
                    double.TryParse(cols[j], out matrix[i, j]);
                }
            }
            return matrix;
        }

        private string MatrixToString(double[,] matrix)
        {
            var sb = new StringBuilder();
            int rows = matrix.GetLength(0);
            int cols = matrix.GetLength(1);

            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < cols; j++)
                {
                    sb.Append(matrix[i, j]);
                    if (j < cols - 1) sb.Append(" "); // Ngăn cách cột bằng Space
                }
                if (i < rows - 1) sb.Append(Environment.NewLine); // Ngăn cách dòng bằng NewLine
            }
            return sb.ToString();
        }

        private double[,] AddMatrices(double[,] a, double[,] b)
        {
            int rows = a.GetLength(0);
            int cols = a.GetLength(1);

            // Kiểm tra kích thước (đơn giản hóa: giả sử luôn đúng)
            if (rows != b.GetLength(0) || cols != b.GetLength(1))
                throw new Exception($"Matrix size mismatch: {rows}x{cols} vs {b.GetLength(0)}x{b.GetLength(1)}");

            var res = new double[rows, cols];
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < cols; j++)
                {
                    res[i, j] = a[i, j] + b[i, j];
                }
            }
            return res;
        }
    }
}