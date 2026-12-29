using OpenTK.Mathematics;

namespace CrystalDefense.Core;

// The viewing volume of the camera: six planes (left, right, bottom, top, near, far).
// Lecture 6 (frustum culling): an object that lies completely outside one of the planes cannot be seen,
// so it does not have to be drawn at all.
public sealed class Frustum
{
    private readonly Vector4[] _planes = new Vector4[6];

    // viewProjection = view matrix * projection matrix (OpenTK multiplies from left to right, row vectors).
    // For a point p = (x, y, z, 1) the clip coordinates are p * viewProjection, so the clip coordinate "x" is the
    // dot product of p with the first COLUMN of the matrix, "y" with the second, "z" with the third, "w" with the
    // fourth. A point is inside when  -w <= x <= w,  -w <= y <= w  and  -w <= z <= w.
    // Every one of these six inequalities is a plane equation  a*x + b*y + c*z + d >= 0.
    public void Update(Matrix4 viewProjection)
    {
        Vector4 column0 = viewProjection.Column0;
        Vector4 column1 = viewProjection.Column1;
        Vector4 column2 = viewProjection.Column2;
        Vector4 column3 = viewProjection.Column3;

        _planes[0] = NormalizePlane(column3 + column0);   // left   :  w + x >= 0
        _planes[1] = NormalizePlane(column3 - column0);   // right  :  w - x >= 0
        _planes[2] = NormalizePlane(column3 + column1);   // bottom :  w + y >= 0
        _planes[3] = NormalizePlane(column3 - column1);   // top    :  w - y >= 0
        _planes[4] = NormalizePlane(column3 + column2);   // near   :  w + z >= 0
        _planes[5] = NormalizePlane(column3 - column2);   // far    :  w - z >= 0
    }

    // false = the whole sphere is outside of at least one plane, so it is invisible.
    public bool IntersectsSphere(Vector3 center, float radius)
    {
        foreach (Vector4 plane in _planes)
        {
            // With a normalized plane this is the signed distance of the center to the plane.
            float distance =
                plane.X * center.X +
                plane.Y * center.Y +
                plane.Z * center.Z +
                plane.W;

            if (distance < -radius)
                return false;
        }

        return true;
    }

    private static Vector4 NormalizePlane(Vector4 plane)
    {
        float length = MathF.Sqrt(
            plane.X * plane.X +
            plane.Y * plane.Y +
            plane.Z * plane.Z
        );

        return length > 0.0f ? plane / length : plane;
    }
}
