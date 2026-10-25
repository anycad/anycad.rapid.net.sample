using AnyCAD.Foundation;
using System.Collections.Generic;

namespace AnyCAD.Demo.Meshing
{
    /// <summary>
    /// 网格尺寸对比示例：同一个立方体分别用 20 / 10 / 5 的目标单元边长剖分，
    /// 并排显示三套网格，直观对比“尺寸越小、单元越密、单元数越多”。
    ///
    /// 网格质量与单元数量直接决定后续求解的精度与耗时，
    /// 实际工程中需要在精度和计算量之间折中选取单元尺寸。
    /// </summary>
    class Meshing_SizeCompare : TestCase
    {
        // 立方体尺寸
        const double BoxLength = 50.0;
        const double BoxWidth = 50.0;
        const double BoxHeight = 25.0;

        // 三档目标单元边长
        static readonly double[] ElementSizes = { 20.0, 10.0, 5.0 };

        // 相邻模型在 X 方向的间距
        const double Spacing = 80.0;

        public Meshing_SizeCompare()
        {
            Title = "网格尺寸对比";
            Description = "同一立方体按 20/10/5 三种单元边长剖分，对比网格密度与单元数量";
            Tags.Add("网格");
            Tags.Add("剖分");
            Level = 2;
        }

        public override void Run(IRenderView render)
        {
            var axis = new GAx2(new GPnt(0, 0, 0), new GDir(0, 0, 1));
            var box = ShapeBuilder.MakeBox(axis, BoxLength, BoxWidth, BoxHeight);

            // 三档网格对应的线框颜色（由疏到密：绿 → 橙 → 红）
            var edgeColors = new List<Vector3>
            {
                new Vector3(0.15f, 0.55f, 0.25f),
                new Vector3(0.85f, 0.55f, 0.10f),
                new Vector3(0.80f, 0.15f, 0.15f),
            };

            var surfaceColor = new Vector3(0.70f, 0.78f, 0.88f);

            for (int i = 0; i < ElementSizes.Length; ++i)
            {
                var size = ElementSizes[i];
                var offsetX = (i - 1) * Spacing;

                var mesh = FemMeshing.Build(box, size, true, out var message);
                if (mesh == null)
                {
                    FemMeshing.ShowMessage(render, message);
                    return;
                }

                // 1. 并排显示网格
                FemMeshing.Show(render, mesh, surfaceColor, edgeColors[i],
                    Matrix4d.makeTranslation(offsetX, 0, 0));

                // 2. 标注本档网格的单元尺寸与单元数量
                var text = $"边长 {size}\n单元 {mesh.GetVolumeCount()}";
                var label = TextSceneNode.Create(text, edgeColors[i], 3.0f, true, 1.0f, 120.0f, 1.2f);
                label.SetTransform(Matrix4d.makeTranslation(offsetX - 18, BoxWidth + 10, 0));
                label.SetPickable(false);
                render.ShowSceneNode(label);
            }

            render.SetStandardView(EnumStandardView.DefaultView, false);
            render.ZoomAll();
        }
    }
}
