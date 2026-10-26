using AnyCAD.Foundation;

namespace AnyCAD.Demo.Graphics
{
    /// <summary>Bullet：单凸包与 VHACD 多凸包的凹形间隙对照。</summary>
    class Simulation_BulletCollisionDecomposition : TestCase
    {
        public Simulation_BulletCollisionDecomposition()
        {
            Title = "Bullet 单凸包与多凸包对照";
            Description = "显式选择碰撞后端与几何策略，实时查询并显示碰撞状态";
            Tags.Add("仿真"); Tags.Add("碰撞"); Tags.Add("Bullet");
            Level = 2;
        }
        private readonly CollisionBackendDemo demo = new CollisionBackendDemo("Bullet", CollisionDemoMode.Decomposition);
        public override void Run(IRenderView render) => demo.Run(render);
        public override void Animation(IRenderView render, float time) => demo.Animation(render, time);
        public override void Exit(IRenderView render) => demo.Exit(render);
    }
}
