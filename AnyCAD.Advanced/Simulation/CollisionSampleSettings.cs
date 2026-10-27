using System;
using AnyCAD.Simulate;

namespace AnyCAD.Demo.Graphics
{
    /// <summary>原有碰撞示例使用 NativeMesh 和三角网格。</summary>
    internal static class CollisionSampleSettings
    {
        internal static CollisionNodeOptions Options() => new CollisionNodeOptions
        {
            MotionType = EnumCollisionMotionType.Movable,
            GeometryPolicy = EnumCollisionGeometryPolicy.TriangleMesh
        };

        internal static void Build(CollisionNodeWorld world)
        {
            using var result = world.Build("NativeMesh");
            Require(result);
        }

        internal static void Require(CollisionOperationResult result)
        {
            if (!result.Succeeded)
                throw new InvalidOperationException($"碰撞操作失败 ({result.Status}): {result.Diagnostic}");
        }
    }
}
