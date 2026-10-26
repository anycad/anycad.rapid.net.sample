using AnyCAD.Foundation;

namespace AnyCAD.Demo.Graphics
{
    /// <summary>FCL：多对象碰撞查询与结果映射。</summary>
    class Simulation_FclCollisionAll : TestCase
    {
        public Simulation_FclCollisionAll()
        {
            Title = "FCL 多对象碰撞查询";
            Description = "显式选择碰撞后端与几何策略，实时查询并显示碰撞状态";
            Tags.Add("仿真"); Tags.Add("碰撞"); Tags.Add("FCL");
            Level = 2;
        }
        private readonly CollisionBackendDemo demo = new CollisionBackendDemo("FCL", CollisionDemoMode.All);
        public override void Run(IRenderView render) => demo.Run(render);
        public override void Animation(IRenderView render, float time) => demo.Animation(render, time);
        public override void Exit(IRenderView render) => demo.Exit(render);
    }
}
