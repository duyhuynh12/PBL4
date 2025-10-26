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
                OnLog?.Invoke($"Task '{task.Type}'has been queued for processing.");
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
                    OnLog?.Invoke($"Finished processing task. Result: {task.Result}");
                    OnProcessingCompleted?.Invoke(task);
                    ExecuteTask(task);
                }
                catch (Exception ex)
                {
                    OnLog?.Invoke($"Error processing task: {ex.Message}");
                    task.Result = $"Error: {ex.Message}";
                    OnProcessingCompleted?.Invoke(task);

                    task.Result = $"ERROR: {ex.Message}";
                }
                finally
                {
                    // Luôn luôn gọi OnProcessingCompleted dù thành công hay thất bại
                    OnProcessingCompleted?.Invoke(task);
                }
            }
        }
        #region Calculation and Matrix Helpers

        private void ExecuteTask(MathTask task)
        {

            string fileContent = File.ReadAllText(task.LocalFilePath).Trim();

            switch (task.Type)
            {
                case TaskType.SUM_RANGE:
                    var rangeParams = fileContent.Split(',').Select(long.Parse).ToList();
                    long sum = 0;
                    for (long i = rangeParams[0]; i <= rangeParams[1]; i++) sum += i;
                    task.Result = sum;
                    break;

                case TaskType.MATRIX_ADD:
                    // 1. Phân tích file để lấy danh sách tất cả ma trận
                    var matricesToAdd = ParseMultipleMatrices(fileContent);

                    // 2. Kiểm tra logic (phép cộng cần đúng 2 ma trận)
                    if (matricesToAdd.Count != 2)
                        throw new ArgumentException("MATRIX_ADD requires exactly 2 matrices separated by a blank line.");

                    // 3. Thực hiện tính toán
                    var resultMatAdd = AddMatrices(matricesToAdd[0], matricesToAdd[1]);
                    task.Result = MatrixToString(resultMatAdd);
                    break;

                case TaskType.MATRIX_TRANSPOSE:
                    // Phép chuyển vị chỉ cần 1 ma trận
                    var matT = ParseMatrix(fileContent);
                    var resultMatT = TransposeMatrix(matT);
                    task.Result = MatrixToString(resultMatT);
                    break;
                case TaskType.SUM_ALL_MATRICES:
                    // 1. Phân tích file để lấy danh sách N ma trận
                    var matricesToSum = ParseMultipleMatrices(fileContent);
                    if (matricesToSum.Count == 0)
                        throw new ArgumentException("No matrices found in file.");

                    // 2. Lấy ma trận đầu tiên làm gốc
                    var totalSumMatrix = matricesToSum[0];

                    // 3. Cộng dồn các ma trận còn lại
                    for (int i = 1; i < matricesToSum.Count; i++)
                    {
                        totalSumMatrix = AddMatrices(totalSumMatrix, matricesToSum[i]);
                    }
                    task.Result = MatrixToString(totalSumMatrix);
                    break;

                default:
                    throw new NotSupportedException($"Task type '{task.Type}' is not supported.");
            }
        }


        // CÁC HÀM PHỤ TRỢ (HELPER METHODS)
        private List<double[,]> ParseMultipleMatrices(string fileContent)
        {
            var matrixList = new List<double[,]>();

            // Tách file thành các chuỗi ma trận,
            // sử dụng 2 lần ngắt dòng (tương đương 1 dòng trống) làm dấu phân cách
            string[] matrixStrings = fileContent.Split(
                new[] { "\r\n\r\n", "\n\n" }, // Hỗ trợ cả Windows và Unix
                StringSplitOptions.RemoveEmptyEntries
            );

            // Lặp qua từng chuỗi ma trận và dùng hàm ParseMatrix cũ
            foreach (var matString in matrixStrings)
            {
                if (!string.IsNullOrWhiteSpace(matString))
                {
                    // Tái sử dụng hàm ParseMatrix đã có
                    matrixList.Add(ParseMatrix(matString.Trim()));
                }
            }

            return matrixList;
        }

        private double[,] ParseMatrix(string matrixString)
        {
            // Tách chuỗi thành các hàng, loại bỏ các hàng trống (nếu có)
            var rows = matrixString.Split(newlineChars, StringSplitOptions.RemoveEmptyEntries);
            int numRows = rows.Length;
            if (numRows == 0) return new double[0, 0];

            // Tách hàng đầu tiên để biết số cột
            var firstRowCols = rows[0].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int numCols = firstRowCols.Length;

            var matrix = new double[numRows, numCols];

            // Điền hàng đầu tiên
            for (int j = 0; j < numCols; j++)
            {
                matrix[0, j] = double.Parse(firstRowCols[j]);
            }

            // Điền các hàng còn lại
            for (int i = 1; i < numRows; i++)
            {
                var cols = rows[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                for (int j = 0; j < numCols; j++)
                {
                    matrix[i, j] = double.Parse(cols[j]);
                }
            }
            return matrix;
        }


        private string MatrixToString(double[,] matrix)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < matrix.GetLength(0); i++)
            {
                for (int j = 0; j < matrix.GetLength(1); j++)
                {
                    sb.Append(matrix[i, j]);
                    if (j < matrix.GetLength(1) - 1) // Nếu không phải phần tử cuối hàng
                    {
                        sb.Append(' '); // Thêm dấu cách
                    }
                }
                if (i < matrix.GetLength(0) - 1) // Nếu không phải hàng cuối
                {
                    sb.Append(Environment.NewLine); // Thêm dấu ngắt dòng
                }
            }
            return sb.ToString();
        }
        private double[,] AddMatrices(double[,] A, double[,] B)
        {
            int rows = A.GetLength(0);
            int cols = A.GetLength(1);
            if (rows != B.GetLength(0) || cols != B.GetLength(1))
                throw new ArgumentException("Matrices must have the same dimensions for addition.");

            var result = new double[rows, cols];
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < cols; j++)
                {
                    result[i, j] = A[i, j] + B[i, j];
                }
            }
            return result;
        }

        private double[,] TransposeMatrix(double[,] matrix)
        {
            int rows = matrix.GetLength(0);
            int cols = matrix.GetLength(1);
            var result = new double[cols, rows];

            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < cols; j++)
                {
                    result[j, i] = matrix[i, j];
                }
            }
            return result;
        }
        #endregion
    }
}