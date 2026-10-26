using System;
using Path = System.IO.Path;
using AnyCAD.Foundation;
using AnyCAD.Simulate;

internal static class PointCloudSmoke
{
    private static void Require(bool condition, string diagnostic)
    {
        if (!condition) throw new InvalidOperationException(diagnostic);
    }

    // The scene must retain its input after every input wrapper and BuildResult is disposed.
    private static CollisionScene Prepare(string backend)
    {
        using var data = new CollisionSceneData();
        using var cloud = new CollisionShape { Type = EnumCollisionShapeType.PointCloud, Radius = 0.2 };
        using var center = new Vector3d(0, 0, 0);
        using (var points = cloud.Vertices) points.Add(center);
        using var box = new CollisionShape { Size = new Vector3d(2, 2, 2) };
        using var first = new CollisionBody { OwnerId = new ObjectId(1) };
        using var second = new CollisionBody { OwnerId = new ObjectId(2) };
        using (var shapes = first.Shapes) shapes.Add(cloud);
        using (var shapes = second.Shapes) shapes.Add(box);
        using (var bodies = data.Bodies) { bodies.Add(first); bodies.Add(second); }
        using var built = CollisionScene.Build(backend, data);
        Require(built.Succeeded, built.Diagnostic);
        return built.Scene;
    }

    internal static void CheckUnavailable()
    {
        foreach (string backend in new[] { "Bullet", "FCL" })
        {
            using var data = new CollisionSceneData();
            using var cloud = new CollisionShape { Type = EnumCollisionShapeType.PointCloud, Radius = 0.2 };
            using var center = new Vector3d(0, 0, 0);
            using (var points = cloud.Vertices) points.Add(center);
            using var body = new CollisionBody { OwnerId = new ObjectId(1) };
            using (var shapes = body.Shapes) shapes.Add(cloud);
            using (var bodies = data.Bodies) bodies.Add(body);
            using var built = CollisionScene.Build(backend, data);
            Require(!built.Succeeded && built.Status == EnumCollisionStatus.BackendUnavailable,
                "Missing point-cloud backend did not return BackendUnavailable: " + backend);
        }
    }

    internal static void Run(string directory)
    {
        foreach (string backend in new[] { "NativeMesh", "Bullet", "FCL" })
        {
            if (backend != "NativeMesh")
            {
                string plugin = Path.Combine(directory, backend == "Bullet" ? "AnyCAD.Simulate.Physics.dll" : "AnyCAD.Simulate.FCL.dll");
                Require(CollisionBackends.LoadPlugin(plugin), "Cannot load " + plugin);
            }
            using var scene = Prepare(backend);
            using var firstId = new ObjectId(1);
            using var secondId = new ObjectId(2);
            using var hit = scene.CheckPair(firstId, secondId);
            Require(hit.Succeeded && hit.InCollision, backend + ": expected contained sampling sphere: " + hit.Diagnostic);
            using var updates = new CollisionBodyTransformList();
            using var update = new CollisionBodyTransform { OwnerId = firstId, WorldTransform = Matrix4d.makeTranslation(4, 0, 0) };
            updates.Add(update);
            using var changed = scene.UpdateTransforms(updates);
            Require(changed.Succeeded, changed.Diagnostic);
            using var separated = scene.CheckAll();
            Require(separated.Succeeded && !separated.InCollision, backend + ": cloud movement failed");

            using var pointGeometry = GeometryBuilder.CreatePoint(new Vector3(0, 0, 0));
            using var pointNode = PrimitiveSceneNode.Create(pointGeometry, null);
            using var meshGeometry = GeometryBuilder.CreateBox(2, 2, 2);
            using var meshNode = PrimitiveSceneNode.Create(meshGeometry, null);
            using var world = new CollisionNodeWorld();
            using var pointOptions = new CollisionNodeOptions { GeometryPolicy = EnumCollisionGeometryPolicy.PointCloud, PointRadius = 0.2 };
            using var meshOptions = new CollisionNodeOptions { MotionType = EnumCollisionMotionType.Static, GeometryPolicy = EnumCollisionGeometryPolicy.TriangleMesh };
            using var capture = CollisionNodeWorld.CaptureNode(pointNode, pointOptions);
            Require(capture.Succeeded, capture.Diagnostic);
            using var addedPoint = world.AddNode(pointNode, pointOptions);
            using var addedMesh = world.AddNode(meshNode, meshOptions);
            using var built = world.Build(backend);
            Require(addedPoint.Succeeded && addedMesh.Succeeded && built.Succeeded, built.Diagnostic);
            using var insideMesh = world.CheckPair(pointNode, meshNode);
            Require(insideMesh.Succeeded && !insideMesh.InCollision, "Mesh must remain surface-only.");
            pointNode.SetTransform(Matrix4d.makeTranslation(0.9, 0, 0));
            using var touched = world.CheckPair(pointNode, meshNode);
            Require(touched.Succeeded && touched.InCollision, backend + ": unrendered point-node motion failed: " + touched.Diagnostic);
            using (var pairs = touched.Pairs)
            using (var pair = pairs[0])
            using (var mapped = world.FindNode(pair.FirstId))
                Require(mapped != null, "Body pair did not map to a node.");
            world.Clear();
            using var invalid = world.CheckAll();
            Require(!invalid.Succeeded && invalid.Status == EnumCollisionStatus.RequiresRebuild, "Clear did not invalidate queries.");
            Console.WriteLine(backend + ": point-cloud values, ownership, node capture and logical motion passed.");
        }
    }
}
