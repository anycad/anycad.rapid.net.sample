using AnyCAD.Foundation;
using AnyCAD.Simulate;
namespace AnyCAD.Demo.Graphics
{
    class Simulation_Collision2 : TestCase
    {
        public Simulation_Collision2()
        {
            Title = "装配干涉检查";
            Description = "多个独立碰撞体与圆柱运动，通过对象对映射高亮干涉部件";
            Tags.Add("仿真");
            Tags.Add("干涉检查");
            Level = 2;
        }
        GroupSceneNode mObject1;
        BrepSceneNode mObject2;
        MaterialInstance mMaterial;
        MaterialInstance mMaterialWarning;
        CollisionNodeWorld _CollisionWorld;
        public override void Run(IRenderView render)
        {
            mMaterial = MeshPhongMaterial.Create("face");
            mMaterial.SetColor(ColorTable.PaleGodenrod);
            mMaterial.SetFaceSide(EnumFaceSide.DoubleSide);

            mMaterialWarning = MeshPhongMaterial.Create("face");
            mMaterialWarning.SetColor(ColorTable.浅粉红);
            mMaterialWarning.SetFaceSide(EnumFaceSide.DoubleSide);

            _CollisionWorld = new CollisionNodeWorld();


            // 独立创建多个碰撞体，无需外部模型文件。
            mObject1 = new GroupSceneNode();
            for (int i = 0; i < 4; ++i)
            {
                var solid = ShapeBuilder.MakeBox(GP.XOY(), 60, 60, 80);
                var node = BrepSceneNode.Create(solid, mMaterial, null);
                node.SetTransform(Matrix4d.makeTranslation(-500 + i * 100, -600 + i * 100, 50));
                mObject1.AddNode(node);
                CollisionSampleSettings.Require(_CollisionWorld.AddNode(node, CollisionSampleSettings.Options()));
            }

            var shape2 = ShapeBuilder.MakeCylinder(GP.XOY(), 20, 200, 0);
            mObject2 = BrepSceneNode.Create(shape2, null, null, 1, true);
            mObject2.SetTransform(Matrix4d.makeTranslation(-400, -500, 0));

            render.ShowSceneNode(mObject1);
            render.ShowSceneNode(mObject2);

            CollisionSampleSettings.Require(_CollisionWorld.AddNode(mObject2, CollisionSampleSettings.Options()));
            CollisionSampleSettings.Build(_CollisionWorld);

            render.EnableAnimation(true);
        }

        public override void Exit(IRenderView render)
        {
            render.EnableAnimation(false);
            _CollisionWorld?.Dispose();
        }

        float mDistance = -200;
        float mStep = -5;
        public override void Animation(IRenderView render, float time)
        {
            for (var itr = mObject1.CreateIterator(); itr.More(); itr.Next())
            {
                BrepSceneNode.Cast(itr.Current()).SetFaceMaterial(mMaterial);
            }
            mObject2.SetFaceMaterial(mMaterial);

            using var collision = _CollisionWorld.CheckAll();
            CollisionSampleSettings.Require(collision);
            using var pairs = collision.Pairs;
            foreach (var pair in pairs)
            {
                using (pair)
                {
                    BrepSceneNode.Cast(_CollisionWorld.FindNode(pair.FirstId)).SetFaceMaterial(mMaterialWarning);
                    BrepSceneNode.Cast(_CollisionWorld.FindNode(pair.SecondId)).SetFaceMaterial(mMaterialWarning);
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
