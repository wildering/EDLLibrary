using System;
namespace Loader.code.Utility
{
    public static class AppContext
    {
        // 启动时间（在第一次调用时记录）
        public static readonly string AppStartTime = DateTime.Now.ToString("yyyyMMdd_HHmmss");

        // 登录用户名，由项目1启动时设置
        public static string Username { get; set; } = "unknown";
    }
}
