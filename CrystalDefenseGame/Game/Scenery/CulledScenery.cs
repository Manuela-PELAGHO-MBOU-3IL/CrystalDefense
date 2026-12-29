using CrystalDefense.Core;
using Engine;
using Engine.Geometry;
using Engine.Materials;
using Engine.OpenGL;
using OpenTK.Mathematics;

namespace CrystalDefense.Game.Scenery;

// Static scenery made of several parts (the forest is cut into 8 sectors of 45 degrees).
// Every part has a bounding sphere. Before drawing, the sphere is tested against the six planes of the
// camera frustum (lecture 6): a sector that cannot be seen is not sent to the graphics card at all.
public sealed class CulledScenery
{
    private readonly record struct Part(Mesh Mesh, Material Material, Vector3 Center, float Radius);

    private readonly List<Part> _parts = new();
    private readonly Frustum _frustum = new();

    // false = draw everything (to compare the frame rate with and without culling).
    public bool CullingEnabled { get; set; } = true;

    public int PartCount => _parts.Count;

    // How many parts were drawn in the last frame.
    public int VisibleCount { get; private set; }

    public void Add(Mesh mesh, Material material, Vector3 center, float radius) =>
        _parts.Add(new Part(mesh, material, center, radius));

    // Smallest sphere around the vertices that is easy to calculate: the center of the bounding box and the
    // distance to the farthest vertex.
    public static (Vector3 Center, float Radius) BoundingSphere(MeshData data)
    {
        Vector3 min = new Vector3(float.MaxValue);
        Vector3 max = new Vector3(float.MinValue);

        foreach (Vertex vertex in data.Vertices)
        {
            min = Vector3.ComponentMin(min, vertex.Position);
            max = Vector3.ComponentMax(max, vertex.Position);
        }

        Vector3 center = (min + max) * 0.5f;
        float radiusSquared = 0.0f;

        foreach (Vertex vertex in data.Vertices)
        {
            radiusSquared = MathF.Max(
                radiusSquared,
                Vector3.DistanceSquared(center, vertex.Position)
            );
        }

        return (center, MathF.Sqrt(radiusSquared));
    }

    public void Draw(OpenGlRenderer renderer, Camera camera, float aspectRatio)
    {
        _frustum.Update(camera.ViewMatrix * camera.GetProjectionMatrix(aspectRatio));

        VisibleCount = 0;

        foreach (Part part in _parts)
        {
            if (CullingEnabled && !_frustum.IntersectsSphere(part.Center, part.Radius))
                continue;

            VisibleCount++;
            renderer.Draw(part.Mesh, part.Material, Matrix4.Identity, camera);
        }
    }
}
