using UnityEditor;
using UnityEngine;

namespace MechFront
{
    internal sealed class InterfaceImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if(!assetPath.StartsWith("Assets/Resources/Archive49/Sound/bgm_"))return;
            var source=(AudioImporter)assetImporter;
            var settings=source.defaultSampleSettings;
            settings.loadType=AudioClipLoadType.Streaming;
            settings.compressionFormat=AudioCompressionFormat.Vorbis;
            settings.quality=.73f;
            source.defaultSampleSettings=settings;
        }

        // Raise the number after a change below, then the editor imports the pictures again.
        public override uint GetVersion()=>3;

        private void OnPreprocessTexture()
        {
            const string root="Assets/Resources/";
            var source=(TextureImporter)assetImporter;
            if(assetPath.StartsWith("Assets/Icon/"))
            {
                source.npotScale=TextureImporterNPOTScale.None;
                source.mipmapEnabled=false;
                source.textureCompression=TextureImporterCompression.Uncompressed;
                return;
            }
            if(!assetPath.StartsWith(root))return;
            string path=assetPath[root.Length..];
            bool original=path.StartsWith("Combat760/UI/") || path.StartsWith("Archive49/Hud/") || path.StartsWith("Raid/Kills") || path=="Raid/Victory.png";
            if(original || path.StartsWith("Interface/"))
            {
                // Pictures of the menus and the head-up display keep their size and their edges.
                source.npotScale=TextureImporterNPOTScale.None;
                source.mipmapEnabled=false;
                source.wrapMode=TextureWrapMode.Clamp;
                source.filterMode=FilterMode.Bilinear;
                // One of the 130 level pictures is on show at a time.
                source.textureCompression=original && !path.StartsWith("Combat760/UI/Rank/")?TextureImporterCompression.Uncompressed:TextureImporterCompression.CompressedHQ;
                source.maxTextureSize=2048;
                return;
            }
            // Skins, cockpits, scenery and light maps are seen from close by. BC7 keeps their gradients smooth.
            if(path.StartsWith("Combat760/Arms/") || path.StartsWith("Combat760/Cabin/") || path.StartsWith("Combat760/RW_") || path.StartsWith("Models/") || path.StartsWith("Stages/"))
                source.textureCompression=TextureImporterCompression.CompressedHQ;
        }
    }
}
