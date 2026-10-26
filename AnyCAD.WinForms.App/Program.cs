namespace AnyCAD.Demo
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            AnyCAD.Foundation.GlobalInstance.LogFileName = "anycad.log";
            AnyCAD.Foundation.GlobalInstance.Initialize();
            AnyCAD.Foundation.ExchangeInstance.Initialize();
#if COLLISION_SMOKE
            if (args.Length == 2 && args[0] == "--collision-smoke")
            {
                Environment.ExitCode = CollisionWinFormsSmoke.Run(args[1]);
                AnyCAD.Foundation.GlobalInstance.Destroy();
                return;
            }
#endif
            Application.Run(new MainForm());
            AnyCAD.Foundation.GlobalInstance.Destroy();
        }
    }
}
