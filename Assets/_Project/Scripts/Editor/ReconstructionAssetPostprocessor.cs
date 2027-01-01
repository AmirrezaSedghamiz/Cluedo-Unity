using System.IO;
using UnityEditor;
using UnityEngine;

namespace TomorrowsCrime.EditorTools
{
    /// <summary>
    /// Automatically configures optimal PBR texture import settings (NormalMap, Linear Mask/AO,
    /// Clamp wrap for decals/dials/eyes, anisotropic filtering) and FBX model import settings
    /// (MikkTSpace tangents, imported normals) for all reconstructed Blender 4.5.10 LTS assets under Resources/.
    /// Also runs an idempotent one-time check after script reload to reimport any assets imported before this script compiled.
    /// </summary>
    [InitializeOnLoad]
    public class ReconstructionAssetPostprocessor : AssetPostprocessor
    {
        private const string TexturesRoot = "Assets/_Project/Resources/Textures/PBR";
        private const string ArtTexturesRoot = "Assets/_Project/Art/Textures";
        private const string UIResourcesRoot = "Assets/_Project/Resources/UI";
        private const string ModelsRoot = "Assets/_Project/Resources/Models";
        private const string VoicesRoot = "Assets/_Project/Resources/Audio/Voices";
        private const string VoicesFaRoot = "Assets/_Project/Resources/Audio/Voices_FA";

        static ReconstructionAssetPostprocessor()
        {
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool("TC_ReconstructedAssetsChecked", false)) return;
                SessionState.SetBool("TC_ReconstructedAssetsChecked", true);
                EnsureReconstructedAssetsConfigured();
            };
        }

        private void OnPreprocessTexture()
        {
            if (assetPath.Contains("Assets/_Project/Resources/UI/"))
            {
                var uiImporter = assetImporter as TextureImporter;
                if (uiImporter != null) ApplyUITextureSettings(uiImporter);
                return;
            }
            if (!assetPath.Contains("Assets/_Project/Resources/Textures/PBR/") && !assetPath.Contains("Assets/_Project/Art/Textures/")) return;
            var importer = assetImporter as TextureImporter;
            if (importer == null) return;
            ApplyTextureSettings(importer, assetPath);
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.Contains("Assets/_Project/Resources/Models/")) return;
            var importer = assetImporter as ModelImporter;
            if (importer == null) return;
            ApplyModelSettings(importer);
        }

        private void OnPreprocessAudio()
        {
            if (!assetPath.Contains("Assets/_Project/Resources/Audio/Voices/") &&
                !assetPath.Contains("Assets/_Project/Resources/Audio/Voices_FA/")) return;
            var importer = assetImporter as AudioImporter;
            if (importer == null) return;
            ApplyVoiceAudioSettings(importer);
        }

        private static bool ApplyTextureSettings(TextureImporter importer, string path)
        {
            string fileName = Path.GetFileNameWithoutExtension(path);
            bool changed = false;

            if (importer.anisoLevel != 8) { importer.anisoLevel = 8; changed = true; }
            if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
            if (importer.filterMode != FilterMode.Trilinear) { importer.filterMode = FilterMode.Trilinear; changed = true; }

            if (fileName.StartsWith("Tex_Blood_") || fileName.StartsWith("Tex_Poison_"))
            {
                var tType = fileName.EndsWith("_Normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                changed |= SetTexture(importer, tType, !fileName.EndsWith("_Normal"), 512, TextureWrapMode.Clamp, TextureImporterCompression.CompressedHQ);
            }
            else if (fileName.EndsWith("_Normal") || fileName.Contains("_Normal_"))
            {
                changed |= SetTexture(importer, TextureImporterType.NormalMap, false, 2048, TextureWrapMode.Repeat, TextureImporterCompression.CompressedHQ);
            }
            else if (fileName.Contains("_AO_") || fileName.Contains("_Mask_") || fileName.EndsWith("_Mask") || fileName.EndsWith("_AO"))
            {
                changed |= SetTexture(importer, TextureImporterType.Default, false, 2048, TextureWrapMode.Repeat, TextureImporterCompression.CompressedHQ);
            }
            else if (fileName.StartsWith("Tex_ElevBtn_") || fileName.StartsWith("Tex_ElevDial_") || fileName.StartsWith("Tex_ElevPanel_"))
            {
                changed |= SetTexture(importer, TextureImporterType.Default, true, 1024, TextureWrapMode.Clamp, TextureImporterCompression.CompressedHQ);
            }
            else if (fileName.StartsWith("Tex_Eye_"))
            {
                changed |= SetTexture(importer, TextureImporterType.Default, true, 512, TextureWrapMode.Clamp, TextureImporterCompression.CompressedHQ);
            }
            else if (fileName.StartsWith("Tex_Face_"))
            {
                changed |= SetTexture(importer, TextureImporterType.Default, true, 2048, TextureWrapMode.Clamp, TextureImporterCompression.CompressedHQ);
            }

            return changed;
        }

        private static bool ApplyUITextureSettings(TextureImporter importer)
        {
            bool changed = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (importer.maxTextureSize != 1024) { importer.maxTextureSize = 1024; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.CompressedHQ) { importer.textureCompression = TextureImporterCompression.CompressedHQ; changed = true; }
            return changed;
        }

        private static bool SetTexture(TextureImporter importer, TextureImporterType type, bool srgb, int maxSize, TextureWrapMode wrap, TextureImporterCompression compression)
        {
            bool changed = false;
            if (importer.textureType != type) { importer.textureType = type; changed = true; }
            if (importer.sRGBTexture != srgb) { importer.sRGBTexture = srgb; changed = true; }
            if (importer.maxTextureSize != maxSize) { importer.maxTextureSize = maxSize; changed = true; }
            if (importer.wrapMode != wrap) { importer.wrapMode = wrap; changed = true; }
            if (importer.textureCompression != compression) { importer.textureCompression = compression; changed = true; }
            return changed;
        }

        private static bool ApplyModelSettings(ModelImporter importer)
        {
            bool changed = false;
            if (importer.importNormals != ModelImporterNormals.Import) { importer.importNormals = ModelImporterNormals.Import; changed = true; }
            if (importer.importTangents != ModelImporterTangents.CalculateMikk) { importer.importTangents = ModelImporterTangents.CalculateMikk; changed = true; }
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None) { importer.materialImportMode = ModelImporterMaterialImportMode.None; changed = true; }
            if (importer.importCameras) { importer.importCameras = false; changed = true; }
            if (importer.importLights) { importer.importLights = false; changed = true; }
            if (!importer.importBlendShapes) { importer.importBlendShapes = true; changed = true; }
            if (importer.isReadable) { importer.isReadable = false; changed = true; }
            if (importer.meshCompression != ModelImporterMeshCompression.Off) { importer.meshCompression = ModelImporterMeshCompression.Off; changed = true; }
            return changed;
        }

        private static bool ApplyVoiceAudioSettings(AudioImporter importer)
        {
            bool changed = false;
            if (!importer.forceToMono) { importer.forceToMono = true; changed = true; }
            if (importer.loadInBackground) { importer.loadInBackground = false; changed = true; }

            var settings = importer.defaultSampleSettings;
            if (settings.loadType != AudioClipLoadType.CompressedInMemory ||
                settings.compressionFormat != AudioCompressionFormat.Vorbis ||
                settings.preloadAudioData ||
                Mathf.Abs(settings.quality - 0.72f) > 0.02f)
            {
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.preloadAudioData = false;
                settings.quality = 0.72f;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                importer.defaultSampleSettings = settings;
                changed = true;
            }
            return changed;
        }

        [MenuItem("Tomorrow's Crime/Reimport Reconstructed Assets", priority = 6)]
        public static void EnsureReconstructedAssetsConfigured()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

            int reimported = 0;

            foreach (string texDir in new[] { TexturesRoot, ArtTexturesRoot })
            {
                if (!Directory.Exists(texDir)) continue;
                foreach (string file in Directory.GetFiles(texDir, "*.png"))
                {
                    string assetPath = file.Replace("\\", "/");
                    var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (importer != null && ApplyTextureSettings(importer, assetPath))
                    {
                        importer.SaveAndReimport();
                        reimported++;
                    }
                }
            }

            if (Directory.Exists(UIResourcesRoot))
            {
                foreach (string file in Directory.GetFiles(UIResourcesRoot, "*.png", SearchOption.AllDirectories))
                {
                    string assetPath = file.Replace("\\", "/");
                    var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (importer != null && ApplyUITextureSettings(importer))
                    {
                        importer.SaveAndReimport();
                        reimported++;
                    }
                }
            }

            if (Directory.Exists(ModelsRoot))
            {
                foreach (string file in Directory.GetFiles(ModelsRoot, "*.fbx"))
                {
                    string assetPath = file.Replace("\\", "/");
                    var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                    if (importer != null && ApplyModelSettings(importer))
                    {
                        importer.SaveAndReimport();
                        reimported++;
                    }
                }
            }

            foreach (string voiceDir in new[] { VoicesRoot, VoicesFaRoot })
            {
                if (!Directory.Exists(voiceDir)) continue;
                foreach (string file in Directory.GetFiles(voiceDir, "*.mp3"))
                {
                    string assetPath = file.Replace("\\", "/");
                    var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
                    if (importer != null && ApplyVoiceAudioSettings(importer))
                    {
                        importer.SaveAndReimport();
                        reimported++;
                    }
                }
            }

            if (reimported > 0)
            {
                Debug.Log($"[ReconstructionAssetPostprocessor] Reimported {reimported} asset(s) with updated PBR/FBX settings.");
            }
        }
    }
}
