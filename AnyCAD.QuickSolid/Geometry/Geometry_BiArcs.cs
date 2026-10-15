using AnyCAD.Foundation;
using AnyCAD.QuickSolid;
namespace AnyCAD.Demo.Geometry
{
    class Geometry_BiArcsBasic : TestCase
    {
        public Geometry_BiArcsBasic()
        {
            Title = "样条转圆弧";
            Description = "用双圆弧逼近B样条边缘曲线";
            Tags.Add("几何");
            Tags.Add("圆弧拟合");
            Level = 2;
        }
        public override void Run(IRenderView render)
        {
            var face = ShapeIO.Open(GetResourcePath("Split/face.brep"));
            var edges = face.GetChildren(EnumTopoShapeType.Topo_EDGE);
            var plane = new GPln();

            foreach(var edge in edges)
            {
                var node = BrepSceneNode.Create(edge, ColorTable.Green, true);
                render.ShowSceneNode(node);
                node.SetTransform(Matrix4d.makeTranslate(0, 0, 1));

                var simpleCurve = AdvCurveBuilder.SplineToArcs(edge, 0.1);
                foreach (var curve in simpleCurve)
                {
                    render.ShowSceneNode(BrepSceneNode.Create(curve, ColorTable.Red, true));
                }
            }
        }
    }
}
