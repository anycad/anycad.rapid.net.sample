using AnyCAD.Foundation;
using System;
using System.IO;

namespace AnyCAD.Demo
{
    /// <summary>示例程序共用的 SDK 启动保护，不创建窗口或执行验收。</summary>
    public static class SampleSdkStartup
    {
        public static bool TryInitialize(out string error, string logFilePath = null)
        {
            string resources = System.IO.Path.Combine(AppContext.BaseDirectory, "runtimes", "win-x64", "native");
            string log = logFilePath ?? System.IO.Path.Combine(AppContext.BaseDirectory, "anycad.log");
            try
            {
                log = System.IO.Path.GetFullPath(log);
                GlobalInstance.LogFileName = log;
                if (!GlobalInstance.Initialize())
                    throw new InvalidOperationException("SDK resource or renderer initialization returned false.");
                ExchangeInstance.Initialize();
                error = null;
                return true;
            }
            catch (Exception ex) when (ex is not AccessViolationException)
            {
                error = $"AnyCAD 初始化失败。\n资源目录：{resources}\n日志文件：{log}\n{ex.Message}";
                return false;
            }
        }
    }
}
