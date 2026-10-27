using AnyCAD.Foundation;
using AnyCAD.Simulate;
namespace AnyCAD.Demo.Graphics
{
    class Collision_NativeCollisionPair : TestCase
    {
        public Collision_NativeCollisionPair()
        {
            Title = "Native 双体碰撞动画";
            Description = "两几何体相对运动实时检测碰撞并变色提示";
            Tags.Add("仿真");
            Tags.Add("碰撞");
            Tags.Add("Native");
            Tags.Add("NativeMesh");
            Level = 2;
        }
        BrepSceneNode mObject1;
        BrepSceneNode mObject2;
        MaterialInstance mMaterial;
        MaterialInstance mMaterialWarning;
        MaterialInstance mMaterialWarning2;
        CollisionNodeWorld _CollisionWorld;
        public override void Run(IRenderView render)
        {
            mMaterial = MeshPhongMaterial.Create("face");
            mMaterial.SetColor(ColorTable.查特酒绿);
            mMaterial.SetFaceSide(EnumFaceSide.DoubleSide);

            mMaterialWarning = MeshPhongMaterial.Create("face");
            mMaterialWarning.SetColor(ColorTable.浅粉红);
            mMaterialWarning.SetFaceSide(EnumFaceSide.DoubleSide);

            mMaterialWarning2 = MeshPhongMaterial.Create("face");
            mMaterialWarning2.SetColor(ColorTable.桃色);
            mMaterialWarning2.SetOpacity(0.5f);
            mMaterialWarning2.SetTransparent(true);
            mMaterialWarning2.SetFaceSide(EnumFaceSide.DoubleSide);

            var shape1 = ShapeBuilder.MakeCone(GP.XOY(), 10, 5, 10, System.Math.PI/2);
            mObject1 = BrepSceneNode.Create(shape1, null, null);
            mObject1.SetTransform(Matrix4d.makeTranslation(100, 100, 0));

            var shape2 = ShapeBuilder.MakeCylinder(GP.XOY(), 20, 20, 0);
            mObject2 = BrepSceneNode.Create(shape2, null, null);

            render.ShowSceneNode(mObject1);
            render.ShowSceneNode(mObject2);

            _CollisionWorld = new CollisionNodeWorld();
            using var options = CollisionSampleSettings.Options();
            using var added1 = _CollisionWorld.AddNode(mObject1, options);
            using var added2 = _CollisionWorld.AddNode(mObject2, options);
            CollisionSampleSettings.Require(added1);
            CollisionSampleSettings.Require(added2);
            CollisionSampleSettings.Build(_CollisionWorld);

            render.EnableAnimation(true);
        }

        public override void Exit(IRenderView render)
        {
            render.EnableAnimation(false);
            _CollisionWorld?.Dispose();
        }

        float mDistance = 100;
        float mStep = -1;
        public override void Animation(IRenderView render, float time)
        {
            using var collision = _CollisionWorld.CheckPair(mObject2, mObject1);
            CollisionSampleSettings.Require(collision);
            if (collision.InCollision)
            {
                mObject1.SetFaceMaterial(mMaterialWarning);
                mObject2.SetFaceMaterial(mMaterialWarning2);
            }
            else
            {
                mObject1.SetFaceMaterial(mMaterial);
                mObject2.SetFaceMaterial(null);
            }

            if (mDistance < -100)
                mStep = 1;
            else if(mDistance > 100)
            {
                mStep = -1;
            }

            mDistance += mStep;
            mObject1.AddTransform(Matrix4d.makeTranslation(mStep, mStep, 0));
            mObject1.RequestUpdate();
            render.RequestDraw(EnumUpdateFlags.Scene);
        }
     }
}
