using System.Collections.Generic;
using UnityEngine;

namespace BetterLookingOverlays;

// Answers "is this cell part of the shape?" for the outline builder. Cells off the map count as inside,
// so no edge is drawn along the map boundary, as vanilla does.
public abstract class CellShape
{
    public abstract bool Inside(int x, int z);
}

// Builds the outline as one mitred trapezoid per open cell side. Each corner's shape depends only on the
// 2x2 neighbourhood, so there is no loop tracing, section seams match, and neighbouring trapezoids share
// their mitre diagonals exactly, so translucent strips never overlap and double up.
// Per-side U layout (line patterns and, after them, rounded corners rely on it): on every open side U runs 0 at
// corner A to 1 at corner B, whatever the cell. So a pattern depends only on the cell and matches across section
// seams, and U is exactly 0 and 1 at the cell corners, so patterns centre on the corners and stay closed there.
// The strip sits inside the shape: from the cell edge (V = 0) inward by `depth` (V = 1).
public static class OutlineGeometry
{
    // North, east, south, west outward normals; the edge tangent is the normal rotated clockwise.
    private static readonly int[] NormalX = { 0, 1, 0, -1 };
    private static readonly int[] NormalZ = { 1, 0, -1, 0 };

    public static void AddCellEdges(CellShape shape, int x, int z, float depth, float y, Vector3 origin,
        List<Vector3> verts, List<Vector3> uvs, List<int> tris)
    {
        for (int side = 0; side < 4; side++)
        {
            int nx = NormalX[side];
            int nz = NormalZ[side];
            if (shape.Inside(x + nx, z + nz))
            {
                continue;
            }

            int ex = nz;
            int ez = -nx;

            // Cell-corner endpoints of this side: A at the -e end, B at the +e end.
            float midX = x + 0.5f + nx * 0.5f;
            float midZ = z + 0.5f + nz * 0.5f;
            Vector3 a = new Vector3(midX - ex * 0.5f, y, midZ - ez * 0.5f) - origin;
            Vector3 b = new Vector3(midX + ex * 0.5f, y, midZ + ez * 0.5f) - origin;

            Vector3 aInner = a - depth * CornerOffset(shape, x, z, nx, nz, -ex, -ez);
            Vector3 bInner = b - depth * CornerOffset(shape, x, z, nx, nz, ex, ez);

            int start = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(bInner);
            verts.Add(aInner);
            uvs.Add(new Vector3(0f, 0f, 0f));
            uvs.Add(new Vector3(1f, 0f, 0f));
            uvs.Add(new Vector3(1f, 1f, 0f));
            uvs.Add(new Vector3(0f, 1f, 0f));
            tris.Add(start);
            tris.Add(start + 1);
            tris.Add(start + 2);
            tris.Add(start);
            tris.Add(start + 2);
            tris.Add(start + 3);
        }
    }

    // n + t*d, where d points past the end of the edge and t is +1 at a convex corner,
    // 0 where the edge runs straight on and -1 at a concave corner.
    private static Vector3 CornerOffset(CellShape shape, int x, int z, int nx, int nz, int dx, int dz)
    {
        int t;
        if (!shape.Inside(x + dx, z + dz))
        {
            t = 1;
        }
        else if (!shape.Inside(x + nx + dx, z + nz + dz))
        {
            t = 0;
        }
        else
        {
            t = -1;
        }
        return new Vector3(nx + t * dx, 0f, nz + t * dz);
    }
}
