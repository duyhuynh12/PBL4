using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Master
{
    public static class Config
    {
        // ✅ Link gốc (chung)
        public static string BaseUrl = "https://5e388853498f.ngrok-free.app";

        // ✅ Các endpoint nối thêm
        public static string ApiUpdateServer => $"{BaseUrl}/update_server";
        public static string ApiUpdateData => $"{BaseUrl}/update_data";

        // ✅ Port TCP riêng
        public static int TcpPort = 6000;
    }
}