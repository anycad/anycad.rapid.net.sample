using AnyCAD.Foundation;
using AnyCAD.Simulate;
namespace AnyCAD.Demo.Graphics
{
    class Collision_NativeAssemblyCollision : TestCase
    {
        public Collision_NativeAssemblyCollision()
        {
            Title = "Native 装配干涉检查";
            Description = "导入装配体与圆柱运动并高亮干涉部件";
            Tags.Add("仿真");
            Tags.Add("干涉检查");
            Tags.Add("碰撞");
            Tags.Add("Native");
            Tags.Add("NativeMesh");
            Level = 2;
        }
        GroupSceneNode mObject1;
        BrepSceneNode mObject2;
        MaterialInstance mMaterial;
        MaterialInstance mMaterialWarning;
        CollisionNodeWorld _CollisionWorld;
        public override void Run(IRenderView render)
        {
            render.EnableAnimation(false);
            var fileName = System.IO.Path.GetFullPath(GetResourcePath("JMS.step"));
            if (!System.IO.File.Exists(fileName))
            {
                DialogUtil.ShowMessageBox(Title, "找不到装配模型：" + fileName);
                return;
            }
            using var shape1 = ShapeIO.Open(fileName);
            if (shape1 == null || shape1.IsNullShape())
            {
                DialogUtil.ShowMessageBox(Title, "无法读取 STEP 装配模型：" + fileName +
                    "\n请检查离线 SDK 的 AnyCAD.Exchange.Xde.dll 及其依赖；详情见 anycad.log。");
                return;
            }
            using var solids = shape1.GetChildren(EnumTopoShapeType.Topo_SOLID);
            if (solids.Count == 0)
            {
                DialogUtil.ShowMessageBox(Title, "装配模型中没有可用于干涉检查的实体：" + fileName);
                return;
            }

            mMaterial = MeshPhongMaterial.Create("face");
            mMaterial.SetColor(ColorTable.PaleGodenrod);
            mMaterial.SetFaceSide(EnumFaceSide.DoubleSide);

            mMaterialWarning = MeshPhongMaterial.Create("face");
            mMaterialWarning.SetColor(ColorTable.浅粉红);
            mMaterialWarning.SetFaceSide(EnumFaceSide.DoubleSide);

            _CollisionWorld = new CollisionNodeWorld();
            using var options = CollisionSampleSettings.Options();

            var rot = Matrix4d.makeRotationAxis(Vector3d.UNIT_X, System.Math.PI / 2);
            mObject1 = new GroupSceneNode();
            foreach (var solid in solids)
            {
                var node = BrepSceneNode.Create(solid, mMaterial, null, 0.1, true);
                node.SetTransform(rot);
                mObject1.AddNode(node);
                using var added = _CollisionWorld.AddNode(node, options);
                CollisionSampleSettings.Require(added);
            }

            var shape2 = ShapeBuilder.MakeCylinder(GP.XOY(), 20, 200, 0);
            mObject2 = BrepSceneNode.Create(shape2, null, null, 1, true);
            mObject2.SetTransform(Matrix4d.makeTranslation(-400, -500, 0));

            render.ShowSceneNode(mObject1);
            render.ShowSceneNode(mObject2);

            using var addedObject = _CollisionWorld.AddNode(mObject2, options);
            CollisionSampleSettings.Require(addedObject);
            CollisionSampleSettings.Build(_CollisionWorld);

            render.EnableAnimation(true);
        }

        public override void Exit(IRenderView render)
        {
            render.EnableAnimation(false);
            _CollisionWorld?.Dispose();
            _CollisionWorld = null;
        }

        float mDistance = -200;
        float mStep = -5;
        public override void Animation(IRenderView render, float time)
        {
            if (_CollisionWorld == null) return;
            for (var itr = mObject1.CreateIterator(); itr.More(); itr.Next())
            {
                var current = BrepSceneNode.Cast(itr.Current());
                using var collision = _CollisionWorld.CheckPair(current, mObject2);
                CollisionSampleSettings.Require(collision);
                if (collision.InCollision)
                {
                    current.SetFaceMaterial(mMaterialWarning);
                }
                else
                {
                    current.SetFaceMaterial(mMaterial);
                }
            }

            if (mDistance < -200)
            {
                mStep = 5;
            }
            else if (mDistance > 200)
            {
                mStep = -5;
            }

            mDistance += mStep;
            mObject2.AddTransform(Matrix4d.makeTranslation(mStep, mStep, 0));
            mObject2.RequestUpdate();
            
            render.RequestDraw(EnumUpdateFlags.Scene);
        }
    }
}
