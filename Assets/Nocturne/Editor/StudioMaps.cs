using UnityEditor;
using UnityEngine;
public sealed class StudioMaps:AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if(!assetPath.StartsWith("Assets/Nocturne/Textures/")) return;
        var t=(TextureImporter)assetImporter;
        t.maxTextureSize=assetPath.Contains("misty_pines")?4096:2048;
        t.mipmapEnabled=true;
        t.anisoLevel=8;
        if(assetPath.EndsWith("nor_gl.jpg")) t.textureType=TextureImporterType.NormalMap;
        if(assetPath.EndsWith("-arm.jpg") || assetPath.EndsWith("alpha.jpg")) t.sRGBTexture=false;
        if(assetPath.EndsWith("-arm.jpg") || assetPath.Contains("leaves")) t.isReadable=true;
    }
    void OnPreprocessModel()
    {
        if(!assetPath.StartsWith("Assets/Nocturne/Textures/")) return;
        var t=(ModelImporter)assetImporter;
        t.materialImportMode=ModelImporterMaterialImportMode.None;
        t.importAnimation=false;
        t.importLights=t.importCameras=false;
    }
}
