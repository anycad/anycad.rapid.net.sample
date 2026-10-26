using AnyCAD.Foundation;

namespace AnyCAD.Demo.Graphics
{
    /// <summary>Bullet：单凸包双体查询动画。</summary>
    class Simulation_BulletCollisionPair : TestCase
    {
        public Simulation_BulletCollisionPair()
        {
            Title = "Bullet 双体碰撞动画";
            Description = "显式选择碰撞后端与几何策略，实时查询并显示碰撞状态";
            Tags.Add("仿真"); Tags.Add("碰撞"); Tags.Add("Bullet");
            Level = 2;
        }
        private readonly CollisionBackendDemo demo = new CollisionBackendDemo("Bullet", CollisionDemoMode.Pair);
        public override void Run(IRenderView render) => demo.Run(render);
        public override void Animation(IRenderView render, float time) => demo.Animation(render, time);
        public override void Exit(IRenderView render) => demo.Exit(render);
    }
}
