using AnyCAD.Foundation;

namespace AnyCAD.Demo.Meshing
{
    /// <summary>
    /// 体网格剖分示例：把长方体剖分为六面体体网格。
    ///
    /// Hexa3D 假设要求几何是六个普通四边形面围成的六面体，
    /// 因此这里直接对长方体块做剖分（带孔或带台阶的实体暂不支持六面体映射）。
    /// </summary>
    class Meshing_VolumeHexa : TestCase
    {
        // 长方体尺寸
        const double BoxLength = 120.0;
        const double BoxWidth = 80.0;
        const double BoxHeight = 30.0;

        // 目标单元边长
        const double ElementSize = 10.0;

        public Meshing_VolumeHexa()
        {
            Title = "体网格剖分（六面体）";
            Description = "把 120×80×30 的长方体剖分为六面体体网格，显示表面单元与网格质量";
            Tags.Add("网格");
            Tags.Add("剖分");
            Level = 2;
        }

        public override void Run(IRenderView render)
        {
            // 1. 建立待剖分的几何：长方体
            var axis = new GAx2(new GPnt(0, 0, 0), new GDir(0, 0, 1));
            var box = ShapeBuilder.MakeBox(axis, BoxLength, BoxWidth, BoxHeight);

            // 2. 执行体网格剖分
            var mesh = FemMeshing.Build(box, ElementSize, true, out var message);
            if (mesh == null)
            {
                FemMeshing.ShowMessage(render, message);
                return;
            }

            // 3. 显示网格：浅绿半透明表面 + 深绿线框
            FemMeshing.Show(render, mesh,
                new Vector3(0.60f, 0.85f, 0.65f),
                new Vector3(0.10f, 0.40f, 0.20f),
                Matrix4d.makeTranslation(0, 0, 0));

            // 4. 网格统计（文字内容保持简短，避免在等轴测视角下超出画面）
            var text = $"节点 {mesh.GetNodeCount()}\n六面体单元 {mesh.GetVolumeCount()}";
            var label = TextSceneNode.Create(text, new Vector3(0.1f, 0.1f, 0.1f), 3.5f, true, 1.0f, 80.0f, 1.2f);
            label.SetTransform(Matrix4d.makeTranslation(150, 0, BoxHeight + 25));
            label.SetPickable(false);
            render.ShowSceneNode(label);

            render.SetStandardView(EnumStandardView.DefaultView, false);
            render.ZoomAll();
        }
    }
}
