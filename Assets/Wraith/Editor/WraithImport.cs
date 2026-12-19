using UnityEditor;
using UnityEngine;
public sealed class WraithImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if(!assetPath.StartsWith("Assets/Wraith/"))return;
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
        if(assetPath!="Assets/Wraith/Wraith.fbx")return;
        var t=(ModelImporter)assetImporter;
        t.animationType=ModelImporterAnimationType.Generic;
        t.importAnimation=true;
        t.importCameras=false;
        t.importLights=false;
        t.materialImportMode=ModelImporterMaterialImportMode.None;
        t.animationCompression=ModelImporterAnimationCompression.Off;
        t.importBlendShapes=true;
        t.importNormals=ModelImporterNormals.Import;
        t.importBlendShapeNormals=ModelImporterNormals.Calculate;
    }
}
