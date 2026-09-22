using AnyCAD.Foundation;
using AnyCAD.QuickSolid;
namespace AnyCAD.Demo.Geometry
{
    class Geometry_SplineToArcs : TestCase
    {
        public override void Run(IRenderView render)
        {
            var face = ShapeIO.Open(GetResourcePath("Split/face.brep"));
            var edges = face.GetChildren(EnumTopoShapeType.Topo_EDGE);
            foreach(var edge in edges)
            {
                ParametricCurve pc = new ParametricCurve();
                if (!pc.Initialize(edge))
                    continue;

                if(pc.GetCurveType() == EnumCurveType.CurveType_BSplineCurve)
                {
                    var simpleCurve = AdvCurveBuilder.SplineToArcs(edge, 0.01);
                    foreach(var curve in simpleCurve)
                    {
                        render.ShowSceneNode(BrepSceneNode.Create(curve, ColorTable.Red, true));
                    }

                    var node = BrepSceneNode.Create(edge, ColorTable.Green, true);
                    render.ShowSceneNode(node);
                    node.SetTransform(Matrix4d.makeTranslate(0,0,1));
                }
            }
        }
    }
}
