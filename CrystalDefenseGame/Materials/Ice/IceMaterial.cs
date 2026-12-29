using Engine.Materials;
using Engine.OpenGL;
using OpenTK.Mathematics;

namespace CrystalDefenseGame.Materials.Ice;

public sealed class IceMaterial : Material
{
    private static readonly ShaderSource Source =
        ShaderSource.FromEmbeddedResources(
            typeof(IceMaterial),
            "ice.vert.glsl",
            "ice.frag.glsl"
        );

    public Vector3 IceColor { get; set; }
    public Vector3 Center { get; set; }

    public float Time { get; set; }
    public float Growth { get; set; } = 1.0f;
    public float Opacity { get; set; } = 1.0f;
    public float Mode { get; set; }

    public IceMaterial(Vector3 color)
    {
        IceColor = color;
    }

    protected override ShaderSource ShaderSource => Source;

    protected override void ApplyUniforms(ShaderProgram shader)
    {
        shader.SetVector3("uIceColor", IceColor);
        shader.SetVector3("uCenter", Center);
        shader.SetFloat("uTime", Time);
        shader.SetFloat("uGrowth", Growth);
        shader.SetFloat("uOpacity", Opacity);
        shader.SetFloat("uMode", Mode);
    }
}
