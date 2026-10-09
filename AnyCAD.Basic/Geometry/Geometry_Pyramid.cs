using AnyCAD.Foundation;

namespace AnyCAD.Demo.Geometry
{
    class Geometry_Pyramid : TestCase
    {

        Background mBackgound;
        public override void Run(IRenderView render)
        {
            var material = MeshNormalMaterial.Create("contact.normal");

            for (uint ii = 0; ii < 10; ++ii)
            {
                TopoShape shape = ShapeBuilder.MakePyramid(new GAx2(new GPnt(ii * 11, 0, 0.1), GP.DZ()), ii + 3, 5, 5 + ii);
                var node = BrepSceneNode.Create(shape, material, null);
                render.ShowSceneNode(node);
            }

            mBackgound = render.Viewer.GetBackground();
            render.Viewer.SetBackgroundColor(new Vector4(1, 1, 1, 1));

            var settings = render.Viewer.GetRenderSettings();
            settings.SetContactShadow(true);
            settings.SetContactShadowBlur(3.5f);
            var lightMgr = render.SceneManager.GetLightManager();
            lightMgr.SetAmbientLightColor(new Vector3(0));
            render.Camera.SetProjectionType(EnumProjectionType.Perspective);
            render.ShowCoordinateGrid(false);
        }

        public override void Exit(IRenderView render)
        {
            var settings = render.Viewer.GetRenderSettings();
            settings.SetContactShadow(false);
            render.Viewer.SetBackground(mBackgound);
        }
    }
}
