using System;
using System.IO;
using SharpGLTF.Schema2;

namespace CrystalDefenseGame.Enemies;

public static class CrystalGolemLoader
{
    public static ModelRoot Load(
        string fileName = "CrystalGolem.glb")
    {
        string path = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "Models",
            fileName
        );

        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"Enemy model not found: {fileName}",
                path
            );
        }

        ModelRoot model = ModelRoot.Load(path);

        Console.WriteLine(
            $"Enemy model loaded: {fileName}"
        );

        return model;
    }
}