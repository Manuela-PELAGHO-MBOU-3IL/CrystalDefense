using OpenTK.Mathematics;

namespace CrystalDefense.Core;

// Dimensions of the arena. The numbers are the same as in Blender/make_arena.py
// (WALL_IN, GATE_R, GATE_HALF, PILLAR_H, BROKEN_H): if one of them changes there, change it here too.
public static class ArenaLayout
{
    // Radius of the playable area = inner face of the stone curb.
    public const float PlayRadius = 15.0f;

    // The four gates are on the axes; their centers are GateRadius away from the middle.
    public const int GateCount = 4;
    public const float GateRadius = 15.5f;
    public const float GateHalfWidth = 2.0f;
    public const float PillarHeight = 3.8f;
    public const float BrokenPillarHeight = 2.8f;

    // Angle of a gate in the Blender convention (counter-clockwise, seen from above).
    public static float GateAngle(int gate) => gate * MathF.PI / 2.0f;

    // In the arena, every second gate has a broken pillar on its +1 side.
    public static bool IsBrokenPillar(int gate, int side) => gate % 2 == 1 && side == 1;

    // Where a banner hangs: on the arena side of a gate pillar, 0.3 below the top of the pillar.
    // gate: 0..3, side: -1 or +1 (the left or the right pillar of the gate).
    // Blender (x, y, z) becomes (x, z, -y) in the game: Blender is Z-up, the game is Y-up.
    public static Vector3 BannerPosition(int gate, int side)
    {
        float angle = GateAngle(gate);

        float radialX = MathF.Cos(angle);
        float radialY = MathF.Sin(angle);
        float tangentX = -MathF.Sin(angle);
        float tangentY = MathF.Cos(angle);

        float pillarX = GateRadius * radialX + side * GateHalfWidth * tangentX;
        float pillarY = GateRadius * radialY + side * GateHalfWidth * tangentY;

        // 0.5 (half of the pillar) + 0.05 (half of the banner thickness) toward the middle of the arena
        float bannerX = pillarX - 0.55f * radialX;
        float bannerY = pillarY - 0.55f * radialY;

        float top = (IsBrokenPillar(gate, side) ? BrokenPillarHeight : PillarHeight) - 0.3f;

        return new Vector3(bannerX, top, -bannerY);
    }
}
