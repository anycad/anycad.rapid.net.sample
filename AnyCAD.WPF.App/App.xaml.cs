
using System.Windows;

namespace AnyCAD.WPF
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        private void Application_Startup(object sender, StartupEventArgs e)
        {
            AnyCAD.Foundation.GlobalInstance.EnableD3DWPF = true;
            if (!AnyCAD.Demo.SampleSdkStartup.TryInitialize(out var error))
            {
                MessageBox.Show(error, "AnyCAD", MessageBoxButton.OK, MessageBoxImage.Error);
                StartupUri = null;
                Shutdown(1);
                return;
            }
            // 启用Shape捕捉功能。
            AnyCAD.Foundation.ModelingEngine.EnableSnapShape();
        }

        private void Application_Exit(object sender, ExitEventArgs e)
        {
            AnyCAD.Foundation.GlobalInstance.Destroy();
        }
    }
}
