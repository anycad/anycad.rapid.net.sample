using Avalonia;
using System;
using System.Runtime.InteropServices;

namespace AnyCAD.AvaloniaApp
{
    internal class Program
    {
        // Initialization code. Don't use any Avalonia, third-party APIs or any
        // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
        // yet and stuff might break.
        [STAThread]
        public static void Main(string[] args)
        {
            if (!AnyCAD.Demo.SampleSdkStartup.TryInitialize(out var error))
            {
                if (OperatingSystem.IsWindows()) MessageBoxW(IntPtr.Zero, error, "AnyCAD", 0x10);
                else Console.Error.WriteLine(error);
                Environment.ExitCode = 1;
                return;
            }
            BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

            AnyCAD.Foundation.GlobalInstance.Destroy();
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int MessageBoxW(IntPtr hwnd, string text, string caption, uint type);

        // Avalonia configuration, don't remove; also used by visual designer.
        public static AppBuilder BuildAvaloniaApp()
            => AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .LogToTrace();
    }
}