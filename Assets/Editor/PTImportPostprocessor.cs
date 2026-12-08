using System.IO;
using UnityEditor;
using UnityEngine;

namespace ProfileTest.EditorTools
{
    /// <summary>
    /// 에셋 임포트 설정을 "최적화 전 / 최적화 후" 상태에 맞춰 강제한다.
    /// 상태는 Assets/Editor/PT_AssetState.txt 에 저장되고 ProfileTest 메뉴로 전환한다.
    ///   Before: 텍스처 무압축 + Read/Write + 밉맵 없음 + 4096, 오디오 PCM/DecompressOnLoad,
    ///           모델 Read/Write + 임베디드 머티리얼/텍스처 임포트 + 애니메이션 압축 없음
    ///   After : 텍스처 압축 + 밉맵 + 1024/512, 오디오 Vorbis Streaming(음악)/ADPCM Mono(효과음),
    ///           모델 Read/Write 끔 + 머티리얼 임포트 안 함 + 메시/애니메이션 압축
    /// </summary>
    public class PTImportPostprocessor : AssetPostprocessor
    {
        public const string StateFile = "Assets/Editor/PT_AssetState.txt";

        public static bool Optimized
        {
            get
            {
                try { return File.Exists(StateFile) && File.ReadAllText(StateFile).Trim() == "optimized"; }
                catch { return false; }
            }
        }

        public override uint GetVersion() => 6;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/Textures/") && !assetPath.StartsWith("Assets/Art/Nature/Textures/")) return;
            var ti = (TextureImporter)assetImporter;
            bool opt = Optimized;
            ti.textureType = TextureImporterType.Default;

            if (assetPath.Contains("Palette"))
            {
                // 블록 몬스터 팔레트: 점 필터, 작은 크기
                ti.filterMode = FilterMode.Point;
                ti.mipmapEnabled = false;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.maxTextureSize = 256;
                ti.isReadable = !opt;
                return;
            }

            ti.filterMode = FilterMode.Bilinear;
            if (opt)
            {
                ti.isReadable = false;
                ti.mipmapEnabled = true;
                ti.streamingMipmaps = true;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.maxTextureSize = assetPath.Contains("2048") ? 1024 : 512;
                ti.anisoLevel = 4;
            }
            else
            {
                ti.isReadable = true;                 // CPU 메모리에 사본 유지 (메모리 2배)
                ti.mipmapEnabled = false;             // 멀리 있는 바닥도 원본 해상도로 샘플링
                ti.streamingMipmaps = false;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.maxTextureSize = 4096;
                ti.anisoLevel = 1;
            }
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Audio/")) return;
            var ai = (AudioImporter)assetImporter;
            bool opt = Optimized;
            bool music = Path.GetFileName(assetPath).StartsWith("MUS_");
            var s = ai.defaultSampleSettings;
            if (opt)
            {
                if (music)
                {
                    s.loadType = AudioClipLoadType.Streaming;
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality = 0.5f;
                }
                else
                {
                    s.loadType = AudioClipLoadType.DecompressOnLoad;
                    s.compressionFormat = AudioCompressionFormat.ADPCM;
                }
                ai.forceToMono = !music;
                ai.loadInBackground = music;
            }
            else
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.PCM;
                ai.forceToMono = false;
                ai.loadInBackground = false;
            }
            ai.defaultSampleSettings = s;
        }

        static bool IsStaticModel(string path) =>
            path.StartsWith("Assets/Art/Props/") || path.StartsWith("Assets/Art/Nature/") ||
            path.Contains("/Resources/Weapons/") || path.Contains("/Resources/Items/") || path.Contains("/Resources/Cinematic/");

        void OnPreprocessModel()
        {
            if (IsStaticModel(assetPath))
            {
                // 정적 소품/무기/아이템 (리깅 없음)
                var sm = (ModelImporter)assetImporter;
                bool o = Optimized;
                sm.animationType = ModelImporterAnimationType.None;
                sm.importAnimation = false;
                sm.importCameras = false;
                sm.importLights = false;
                sm.importBlendShapes = false;
                // 맵 소품은 런타임 StaticBatchingUtility.Combine 대상이라 Read/Write 가 필요 (무기/아이템은 불필요)
                bool mapProp = assetPath.StartsWith("Assets/Art/");
                sm.isReadable = mapProp || !o;
                sm.meshCompression = o ? ModelImporterMeshCompression.Low : ModelImporterMeshCompression.Off;
                // Quaternius 자연물은 머티리얼 이름(PineTree_Bark 등)으로 매핑하므로 항상 임포트
                bool keepMaterials = assetPath.StartsWith("Assets/Art/Nature/") || !o;
                sm.materialImportMode = keepMaterials ? ModelImporterMaterialImportMode.ImportViaMaterialDescription : ModelImporterMaterialImportMode.None;
                return;
            }
            if (!assetPath.Contains("/Resources/Monsters/")) return;
            var mi = (ModelImporter)assetImporter;
            bool opt = Optimized;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.importAnimation = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.isReadable = !opt;
            mi.materialImportMode = opt ? ModelImporterMaterialImportMode.None : ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.meshCompression = opt ? ModelImporterMeshCompression.Medium : ModelImporterMeshCompression.Off;
            mi.animationCompression = opt ? ModelImporterAnimationCompression.Optimal : ModelImporterAnimationCompression.Off;
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.Contains("/Resources/Monsters/")) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            foreach (var c in clips)
            {
                string n = c.name.ToLowerInvariant();
                c.loopTime = n.EndsWith("idle") || n.EndsWith("walk") || n.EndsWith("run");
            }
            mi.clipAnimations = clips;
        }
    }
}
