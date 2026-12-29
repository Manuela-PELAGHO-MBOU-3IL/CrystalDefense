using CrystalDefense.Core;
using Engine;
using Engine.Materials;
using Engine.OpenGL;
using OpenTK.Mathematics;

namespace CrystalDefense.Game.Scenery;

// The eight banners on the gate pillars, organized as a scene graph (lecture 8), like the knight:
//
//   root
//    +-- anchor (position on the pillar + turned toward the middle of the arena)
//         +-- banner (the mesh, it swings around its top edge)
//
// A child is drawn with its own matrix times the matrix of its parent. The anchor places the banner,
// the banner only has to rotate, so the animation does not need to know where the banner hangs.
public sealed class ArenaBanners
{
    private readonly SceneNode _root = new("Banners");
    private readonly List<(SceneNode Banner, float Phase)> _banners = new();

    // bannerMesh: Arena_Banner.obj, origin = middle of the top edge, hanging down.
    public ArenaBanners(Mesh bannerMesh, Material bannerMaterial)
    {
        for (int gate = 0; gate < ArenaLayout.GateCount; gate++)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                // The front of the banner (+X in the model) must look toward the middle of the arena,
                // that is against the direction of the gate: gate angle + 180 degrees.
                SceneNode anchor = new($"BannerAnchor_{gate}_{side}")
                {
                    Offset = ArenaLayout.BannerPosition(gate, side),
                    Rotation = Matrix4.CreateRotationY(ArenaLayout.GateAngle(gate) + MathF.PI)
                };

                SceneNode banner = anchor.AddChild(
                    new SceneNode("Banner", bannerMesh, bannerMaterial)
                );

                _root.AddChild(anchor);

                // every banner starts with another phase, so that they do not move all together
                _banners.Add((banner, gate * 1.7f + side * 0.9f));
            }
        }
    }

    // time: seconds since the start of the game.
    public void Update(float time)
    {
        foreach ((SceneNode banner, float phase) in _banners)
        {
            // pendulum movement around the top edge (Z = along the width of the banner), plus a small sway
            float swing =
                MathF.Sin(time * 1.8f + phase) * 0.10f +
                MathF.Sin(time * 3.1f + phase * 1.7f) * 0.03f;

            float sway = MathF.Sin(time * 1.3f + phase) * 0.04f;

            banner.Rotation =
                Matrix4.CreateRotationZ(swing) *
                Matrix4.CreateRotationX(sway);
        }
    }

    public void Draw(OpenGlRenderer renderer, Camera camera) =>
        _root.Draw(renderer, camera, Matrix4.Identity);
}
