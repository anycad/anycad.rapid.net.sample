using AnyCAD.Foundation;
using AnyCAD.QuickSolid;
namespace AnyCAD.Demo.Geometry
{
    class Geometry_BiArcs : TestCase
    {
        public override void Run(IRenderView render)
        {
            QuickSolidEngineManager.Instance().Initialize();

            var face = ShapeIO.Open(GetResourcePath("Split/face.brep"));
            var edges = face.GetChildren(EnumTopoShapeType.Topo_EDGE);
            var plane = new GPln();
            foreach(var edge in edges)
            {
                var node = BrepSceneNode.Create(edge, ColorTable.Green, true);
                render.ShowSceneNode(node);
                node.SetTransform(Matrix4d.makeTranslate(0, 0, 1));

                render.ShowSceneNode(BrepSceneNode.Create(edge, ColorTable.Red, true));
            }
        }
    }
}
