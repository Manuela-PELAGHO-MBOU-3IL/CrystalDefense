using System;
using System.Collections.Generic;
using System.Numerics;

using Engine.Materials.AmbientDiffuseSpecular;
using Engine.Materials.UnlitTexture;

using CrystalDefenseGame.Materials;

using SharpGLTF.Schema2;

using Material = Engine.Materials.Material;
using Texture = Engine.OpenGL.Texture;

namespace CrystalDefenseGame.Enemies;

public static class CrystalGolemMaterialLoader
{
    public static Dictionary<int, Material> LoadMaterials(
        ModelRoot model,
        Func<Texture, Texture> keepTexture)
    {
        var materials =
            new Dictionary<int, Material>();

        // Detect the Shadow Runner model.

        bool isShadowRunner = false;

        foreach (var gltfMaterial in model.LogicalMaterials)
        {
            string materialName =
                gltfMaterial.Name ?? "";

            if (materialName.StartsWith(
                "Runner_",
                StringComparison.OrdinalIgnoreCase))
            {
                isShadowRunner = true;

                break;
            }
        }

        Console.WriteLine(
            "========== GOLEM MATERIALS =========="
        );

        Console.WriteLine(
            isShadowRunner
                ? "Model: Shadow Runner"
                : "Model: Crystal Golem"
        );

        foreach (var gltfMaterial in model.LogicalMaterials)
        {
            string name =
                gltfMaterial.Name ?? "";

            string lowerName =
                name.ToLowerInvariant();

            var channel =
                gltfMaterial.FindChannel("BaseColor");

            Vector4 baseColor =
                channel?.Color ?? Vector4.One;

            bool hasTexture =
                channel.HasValue &&
                channel.Value.Texture != null;

            bool isGlowing = false;

            float shininess = 32.0f;

            Texture texture;

            // =============================================
            // SHADOW RUNNER MATERIALS
            // =============================================

            if (isShadowRunner)
            {
                // =========================================
                // BRIGHT EYES AND ENERGY CORE
                // =========================================

                if (
                    lowerName.Contains("eye") ||
                    lowerName.Contains("glow") ||
                    lowerName.Contains("core")
                )
                {
                    baseColor = new Vector4(
                        0.50f,
                        0.96f,
                        1.00f,
                        1.00f
                    );

                    isGlowing = true;
                }

                // =========================================
                // BRIGHT CYAN CRYSTALS
                // =========================================

                else if (
                    lowerName.Contains("crystal") ||
                    lowerName.Contains("cyan") ||
                    lowerName.Contains("amethyst") ||
                    lowerName.Contains("energy") ||
                    lowerName.Contains("crack") ||
                    lowerName.Contains("fissure") ||
                    lowerName.Contains("gem")
                )
                {
                    baseColor = new Vector4(
                        0.00f,
                        0.87f,
                        1.00f,
                        1.00f
                    );

                    isGlowing = true;
                }

                // =========================================
                // BRIGHT BLUE ARMOR
                // =========================================

                else if (
                    lowerName.Contains("armor") ||
                    lowerName.Contains("edge") ||
                    lowerName.Contains("blue")
                )
                {
                    baseColor = new Vector4(
                        0.14f,
                        0.39f,
                        0.71f,
                        1.00f
                    );

                    shininess = 48.0f;
                }

                // =========================================
                // DARK BLUE OBSIDIAN BODY
                // =========================================

                else
                {
                    baseColor = new Vector4(
                        0.19f,
                        0.23f,
                        0.31f,
                        1.00f
                    );

                    shininess = 24.0f;
                }

                // Create the new Shadow Runner colors.

                texture = keepTexture(
                    TextureFactory.FromColor(
                        ToByte(baseColor.X),
                        ToByte(baseColor.Y),
                        ToByte(baseColor.Z),
                        ToByte(baseColor.W)
                    )
                );
            }

            // =============================================
            // ORIGINAL CRYSTAL GOLEM MATERIALS
            // =============================================

            else
            {
                // Preserve original stone colors.

                if (!hasTexture)
                {
                    baseColor = name switch
                    {
                        // Main stone body.

                        "Balanced_Basalt" =>
                            new Vector4(
                                0.22f,
                                0.19f,
                                0.26f,
                                1.0f
                            ),

                        // Stone edges.

                        "Balanced_Stone_Edges" =>
                            new Vector4(
                                0.32f,
                                0.28f,
                                0.36f,
                                1.0f
                            ),

                        // Dark armor parts.

                        "Balanced_Dark_Stone" =>
                            new Vector4(
                                0.12f,
                                0.10f,
                                0.16f,
                                1.0f
                            ),

                        // Joints between body parts.

                        "REF_Joints" =>
                            new Vector4(
                                0.10f,
                                0.08f,
                                0.13f,
                                1.0f
                            ),

                        // Obsidian claws.

                        "Beast_Obsidian_Claws" =>
                            new Vector4(
                                0.15f,
                                0.12f,
                                0.20f,
                                1.0f
                            ),

                        // Preserve original GLB colors.

                        _ => baseColor
                    };
                }

                // =========================================
                // LOAD EMBEDDED GLB TEXTURE
                // =========================================

                if (hasTexture)
                {
                    var image =
                        channel.Value.Texture!.PrimaryImage;

                    byte[] imageBytes =
                        image.Content.Content.ToArray();

                    texture = keepTexture(
                        TextureFactory.FromImageBytes(
                            imageBytes
                        )
                    );

                    Console.WriteLine(
                        $"  -> Embedded GLB texture loaded: " +
                        $"{name}"
                    );
                }

                // =========================================
                // CREATE TEXTURE FROM BASE COLOR
                // =========================================

                else
                {
                    texture = keepTexture(
                        TextureFactory.FromColor(
                            ToByte(baseColor.X),
                            ToByte(baseColor.Y),
                            ToByte(baseColor.Z),
                            ToByte(baseColor.W)
                        )
                    );

                    Console.WriteLine(
                        $"  -> Material color applied: " +
                        $"{name}"
                    );
                }
            }

            // =============================================
            // CREATE ENGINE MATERIAL
            // =============================================

            Material material;

            if (isGlowing)
            {
                // Crystals and eyes remain bright,
                // independently of arena lighting.

                material =
                    new UnlitTextureMaterial(
                        texture
                    );
            }
            else
            {
                // Stone and armor preserve normal
                // lighting, shadows and reflections.

                material =
                    new AmbientDiffuseSpecularMaterial(
                        texture
                    )
                    {
                        Shininess = shininess
                    };
            }

            materials[gltfMaterial.LogicalIndex] =
                material;

            // =============================================
            // MATERIAL DIAGNOSTICS
            // =============================================

            Console.WriteLine(
                $"Material: {name}"
            );

            Console.WriteLine(
                $"  -> BaseColor: {baseColor}"
            );

            Console.WriteLine(
                $"  -> Shadow Runner: {isShadowRunner}"
            );

            Console.WriteLine(
                $"  -> Glowing: {isGlowing}"
            );
        }

        Console.WriteLine(
            $"Total GLB materials loaded: {materials.Count}"
        );

        Console.WriteLine(
            "====================================="
        );

        return materials;
    }

    // =============================================
    // CONVERT FLOAT COLOR TO BYTE
    // =============================================

    private static byte ToByte(float value)
    {
        return (byte)Math.Clamp(
            (int)MathF.Round(value * 255.0f),
            0,
            255
        );
    }
}