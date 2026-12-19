using UnityEditor;
using UnityEngine;


public class ApartmentImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Haven/")) return;
        var t = (TextureImporter)assetImporter;
        if (assetPath.EndsWith("-nor_gl.jpg")) t.textureType = TextureImporterType.NormalMap;
        if (assetPath.EndsWith("-arm.jpg")) { t.sRGBTexture = false; t.isReadable = true; t.textureCompression=TextureImporterCompression.Uncompressed; }
        t.maxTextureSize = 2048;
        t.mipmapEnabled = true;
        t.anisoLevel = 8;
    }
    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith("Assets/Haven/")) return;
        var m = (ModelImporter)assetImporter;
        m.materialImportMode = ModelImporterMaterialImportMode.None;
        m.importAnimation = false;
        m.importCameras = m.importLights = false;
    }
}
