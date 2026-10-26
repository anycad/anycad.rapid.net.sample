using AnyCAD.Foundation;

namespace AnyCAD.Demo.Graphics
{
    /// <summary>FCL：百万点采样球点云与可动凸包的直接碰撞查询。</summary>
    class Simulation_FclPointCloudCollision : TestCase
    {
        public Simulation_FclPointCloudCollision()
        {
            Title = "FCL 百万点点云碰撞";
            Description = "两个分离的采样块与往返探测盒，展示采样球保留中央间隙的语义";
            Tags.Add("仿真"); Tags.Add("碰撞"); Tags.Add("点云"); Tags.Add("FCL");
            Level = 2;
        }
        private readonly PointCloudCollisionDemo demo = new PointCloudCollisionDemo("FCL");
        public override void Run(IRenderView render) => demo.Run(render);
        public override void Animation(IRenderView render, float time) => demo.Animation(render, time);
        public override void Exit(IRenderView render) => demo.Exit(render);
    }
}
