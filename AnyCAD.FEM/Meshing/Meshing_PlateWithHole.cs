using AnyCAD.Foundation;

namespace AnyCAD.Demo.Meshing
{
    /// <summary>
    /// 带孔板网格剖分示例：在 120×80×20 的长方体上开一个 Ø30 通孔，
    /// 再用 Netgen 生成四面体体网格。
    ///
    /// Smesh 的体网格剖分要求每个面只有一条外环（不支持孔洞），
    /// 带孔零件必须使用 Netgen 的自由网格；孔壁周围的网格会自动加密贴合曲面。
    /// </summary>
    class Meshing_PlateWithHole : TestCase
    {
        // 板尺寸
        const double PlateLength = 120.0;
        const double PlateWidth = 80.0;
        const double PlateThickness = 20.0;

        // 通孔半径
        const double HoleRadius = 15.0;

        // 目标单元尺寸
        const double ElementSize = 14.0;

        public Meshing_PlateWithHole()
        {
            Title = "带孔板网格剖分（四面体）";
            Description = "长方体开 Ø30 通孔后用 Netgen 剖分四面体体网格，观察孔壁处的网格过渡";
            Tags.Add("网格");
            Tags.Add("剖分");
            Tags.Add("孔洞");
            Level = 3;
        }

        public override void Run(IRenderView render)
        {
            // 1. 建立带孔实体：长方体减去圆柱
            var axis = new GAx2(new GPnt(0, 0, 0), new GDir(0, 0, 1));
            var box = ShapeBuilder.MakeBox(axis, PlateLength, PlateWidth, PlateThickness);

            var holeAxis = new GAx2(new GPnt(PlateLength * 0.5, PlateWidth * 0.5, -5),
                new GDir(0, 0, 1));
            var hole = ShapeBuilder.MakeCylinder(holeAxis, HoleRadius, PlateThickness + 10, System.Math.PI * 2);

            var part = BooleanTool.Cut(box, hole);

            // 2. 用 Netgen 生成四面体体网格
            var mesh = FemMeshing.BuildNetgen(part, ElementSize, false, out var message);
            if (mesh == null)
            {
                FemMeshing.ShowMessage(render, message);
                return;
            }

            // 3. 显示网格：浅橙半透明表面 + 深棕线框
            FemMeshing.Show(render, mesh,
                new Vector3(0.88f, 0.75f, 0.55f),
                new Vector3(0.45f, 0.30f, 0.10f),
                Matrix4d.makeTranslation(0, 0, 0));

            // 4. 网格统计
            var text = $"节点 {mesh.GetNodeCount()}\n四面体单元 {mesh.GetVolumeCount()}";
            var label = TextSceneNode.Create(text, new Vector3(0.1f, 0.1f, 0.1f), 3.5f, true, 1.0f, 80.0f, 1.2f);
            label.SetTransform(Matrix4d.makeTranslation(140, 0, PlateThickness + 30));
            label.SetPickable(false);
            render.ShowSceneNode(label);

            render.SetStandardView(EnumStandardView.DefaultView, false);
            render.ZoomAll();
        }
    }
}
