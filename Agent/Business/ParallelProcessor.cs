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
                }
                catch (Exception ex)
                {
                    OnLog?.Invoke($"Error processing task: {ex.Message}");
                    task.Result = $"Error: {ex.Message}";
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
                    string[] matrixStrings = fileContent.Split(new[] { "\r\n\r\n", "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
                    var matA = ParseMatrix(matrixStrings[0]);
                    var matB = ParseMatrix(matrixStrings[1]);
                    var resultMatAdd = AddMatrices(matA, matB);
                    task.Result = MatrixToString(resultMatAdd);
                    break;

                case TaskType.MATRIX_TRANSPOSE:
                    var matT = ParseMatrix(fileContent);
                    var resultMatT = TransposeMatrix(matT);
                    task.Result = MatrixToString(resultMatT);
                    break;

                default:
                    throw new NotSupportedException($"Task type '{task.Type}' is not supported.");
            }
        }


        // CÁC HÀM PHỤ TRỢ (HELPER METHODS)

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