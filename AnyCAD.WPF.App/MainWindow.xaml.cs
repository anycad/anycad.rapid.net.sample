using AnyCAD.Foundation;
using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace AnyCAD.WPF
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {

        public MainWindow()
        {
            InitializeComponent();
            var vm = new MainViewModel(this.mRenderCtrl);
            this.DataContext = vm;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
           
        }

        private void Window_StateChanged(object sender, EventArgs e)
        {
            if (this.WindowState == WindowState.Maximized || this.WindowState == WindowState.Normal)
                mRenderCtrl.ForceUpdate();
        }

        private void SampleGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sender is not ListBox listBox) return;
            if (listBox.SelectedItem is not SampleInfo sample) return;
            try
            {
                Demo.TestCase.CreateTest(sample.SampleType, this.mRenderCtrl);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Run sample {sample.Name} failed: {ex.Message}");
            }
        }

        private void RenderCtrl_ViewerReady()
        {
            var vm = this.DataContext as MainViewModel;
            if (vm == null)
                throw new Exception("DataContext is null!");

            CoordinateWidgetSetting setting = new CoordinateWidgetSetting(this.mRenderCtrl.Viewer);
            setting.SetCoordinateWidget(EnumViewCoordinateType.AxisAndSphere);
            vm.ViewReady();
        }


        private void VisitHelpWebsite(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "http://www.anycad.cn",
                UseShellExecute = true,
            });
        }

        /// <summary>
        /// 浮动工具条命令：命令名放在按钮的 Tag 上，经 RenderControl（IRenderView）执行。
        /// 模式类命令（ToggleButton）在工具条内互斥选中：点亮的那个表示当前交互模式。
        /// </summary>
        private void ToolbarCommand_Click(object sender, RoutedEventArgs e)
        {
            var commandName = (sender as FrameworkElement)?.Tag as string;
            if (string.IsNullOrEmpty(commandName))
                return;

            mRenderCtrl.ExecuteCommand(commandName, new AnyCAD.Foundation.ParameterDict());

            if (sender is System.Windows.Controls.Primitives.ToggleButton clicked)
            {
                // 互斥：同一 StackPanel 里其余模式按钮取消选中
                if (clicked.Parent is StackPanel panel)
                {
                    foreach (var child in panel.Children)
                    {
                        if (child is System.Windows.Controls.Primitives.ToggleButton tb && !ReferenceEquals(tb, clicked))
                            tb.IsChecked = false;
                    }
                }
                clicked.IsChecked = true;
            }
        }

    }
}
