using AnyCAD.Foundation;

namespace AnyCAD.Demo.Meshing
{
    /// <summary>
    /// 面网格剖分示例：把 120×80 的矩形板剖分为四边形面网格。
    ///
    /// 只剖分面（不做体网格剖分），用于壳单元、面载荷等场景。
    /// </summary>
    class Meshing_SurfaceQuad : TestCase
    {
        // 矩形板尺寸（XY 平面）
        const double PlateLength = 120.0;
        const double PlateWidth = 80.0;

        // 目标单元边长
        const double ElementSize = 8.0;

        public Meshing_SurfaceQuad()
        {
            Title = "面网格剖分（四边形）";
            Description = "用 Smesh 引擎把矩形板剖分为四边形面网格，显示单元线框与网格质量";
            Tags.Add("网格");
            Tags.Add("剖分");
            Level = 2;
        }

        public override void Run(IRenderView render)
        {
            // 1. 建立待剖分的几何：XY 平面上的矩形板
            var plane = new GPln(new GPnt(0, 0, 0), new GDir(0, 0, 1));
            var plate = CurveBuilder.MakePlanarFace(plane, 0, PlateLength, 0, PlateWidth);

            // 2. 执行网格剖分
            var mesh = FemMeshing.Build(plate, ElementSize, false, out var message);
            if (mesh == null)
            {
                FemMeshing.ShowMessage(render, message);
                return;
            }

            // 3. 显示网格：浅蓝半透明面 + 深蓝线框
            FemMeshing.Show(render, mesh, 
                new Vector3(0.55f, 0.72f, 0.88f), 
                new Vector3(0.15f, 0.25f, 0.45f), 
                Matrix4d.makeTranslation(0, 0, 0));

            // 4. 网格统计
            var text = FemMeshing.Stats(mesh);
            var label = TextSceneNode.Create(text, new Vector3(0.1f, 0.1f, 0.1f), 4.0f, true, 1.0f, 220.0f, 1.2f);
            label.SetTransform(Matrix4d.makeTranslation(0, PlateWidth + 12, 0));
            label.SetPickable(false);
            render.ShowSceneNode(label);

            render.SetStandardView(EnumStandardView.DefaultView, false);
            render.ZoomAll();
        }
    }
}
