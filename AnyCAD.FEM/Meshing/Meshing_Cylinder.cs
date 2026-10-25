using AnyCAD.Foundation;

namespace AnyCAD.Demo.Meshing
{
    /// <summary>
    /// 圆柱四面体网格剖分示例：用 Netgen 引擎生成四面体体网格。
    ///
    /// Smesh 的 Hexa3D 只能剖分六个四边形面围成的块体，圆柱面无法映射为六面体，
    /// 因此回转体使用 Netgen 的自由四面体网格。
    /// </summary>
    class Meshing_Cylinder : TestCase
    {
        // 圆柱尺寸
        const double Radius = 35.0;
        const double Height = 90.0;

        // 目标单元尺寸
        const double ElementSize = 12.0;

        public Meshing_Cylinder()
        {
            Title = "圆柱体网格剖分（四面体）";
            Description = "用 Netgen 引擎把圆柱剖分为四面体体网格，观察曲面贴合与单元过渡";
            Tags.Add("网格");
            Tags.Add("剖分");
            Tags.Add("圆柱");
            Level = 2;
        }

        public override void Run(IRenderView render)
        {
            // 1. 建立待剖分的几何：圆柱实体
            var axis = new GAx2(new GPnt(0, 0, 0), new GDir(0, 0, 1));
            var cylinder = ShapeBuilder.MakeCylinder(axis, Radius, Height, System.Math.PI * 2);

            // 2. 用 Netgen 生成四面体体网格
            var mesh = FemMeshing.BuildNetgen(cylinder, ElementSize, false, out var message);
            if (mesh == null)
            {
                FemMeshing.ShowMessage(render, message);
                return;
            }

            // 3. 显示网格：浅紫半透明表面 + 深紫线框
            FemMeshing.Show(render, mesh,
                new Vector3(0.72f, 0.66f, 0.88f),
                new Vector3(0.30f, 0.18f, 0.55f),
                Matrix4d.makeTranslation(0, 0, 0));

            // 4. 网格统计
            var text = $"节点 {mesh.GetNodeCount()}\n四面体单元 {mesh.GetVolumeCount()}";
            var label = TextSceneNode.Create(text, new Vector3(0.1f, 0.1f, 0.1f), 3.5f, true, 1.0f, 80.0f, 1.2f);
            label.SetTransform(Matrix4d.makeTranslation(70, 0, Height + 30));
            label.SetPickable(false);
            render.ShowSceneNode(label);

            render.SetStandardView(EnumStandardView.DefaultView, false);
            render.ZoomAll();
        }
    }
}
