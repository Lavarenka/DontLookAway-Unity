using UnityEditor;
using UnityEngine;
public sealed class ApparitionImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if(!assetPath.StartsWith("Assets/Apparition/"))return;
        var t=(TextureImporter)assetImporter;
        t.maxTextureSize=2048;
        t.anisoLevel=4;
        if(assetPath.EndsWith("Normal.png"))t.textureType=TextureImporterType.NormalMap;
        if(assetPath.EndsWith("Hair.png") || assetPath.EndsWith("Lashes.png")){
            t.alphaIsTransparency=true;
            t.mipMapsPreserveCoverage=true;
            t.alphaTestReferenceValue=.33f;
        }
    }
    void OnPreprocessModel()
    {
        if(assetPath!="Assets/Apparition/Apparition.fbx")return;
        var t=(ModelImporter)assetImporter;
        t.animationType=ModelImporterAnimationType.Generic;
        t.importAnimation=true;
        t.importCameras=false;
        t.importLights=false;
        t.materialImportMode=ModelImporterMaterialImportMode.None;
        t.animationCompression=ModelImporterAnimationCompression.Off;
        t.importNormals=ModelImporterNormals.Import;
    }
}
