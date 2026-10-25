using AnyCAD.Foundation;
using System.Reflection;

namespace AnyCAD.Demo
{
    /// <summary>
    /// 有限元（CAE）后处理示例加载器。
    /// 与其它 bundle 一致，加载前初始化 Simulate 模块（云图着色、调色板依赖它）。
    /// </summary>
    public class TestCaseLoaderFem
    {
        public static void ForEachCase(AnyCAD.Demo.TestCase.TestCaseHandler handler)
        {
            ModelingEngine.EnableSnapShape();
            AnyCAD.Simulate.SimulateInstance.Instance().Initialize();
            // 网格剖分引擎（Smesh）由 anycad.mesher.fem.plugins.json 注册，
            // 必须在枚举/运行用例前初始化有限元模块，否则 FemMeshFactory.Create 返回 null。
            AnyCAD.Engineering.FiniteElementInstance.Instance().Initialize();
            TestCase.ForEachCase(handler, Assembly.GetExecutingAssembly());
        }
    }
}
