using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProfileTest
{
    /// <summary>
    /// URP 파이프라인 설정 토글 (SRP Batcher, 그림자 거리/캐스케이드, 깊이 텍스처).
    /// 플레이 중 URP 에셋 값을 바꾸면 에셋 파일에 저장되므로 종료 시 원래 값으로 되돌린다.
    /// </summary>
    public class RenderingTuner : MonoBehaviour
    {
        UniversalRenderPipelineAsset urp;
        bool savedSrpBatcher;
        float savedShadowDistance;
        int savedCascades;
        bool saved;

        Volume bloomVolume;

        void Awake()
        {
            CreateBloomVolume();
            urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                savedSrpBatcher = urp.useSRPBatcher;
                savedShadowDistance = urp.shadowDistance;
                savedCascades = urp.shadowCascadeCount;
                saved = true;
            }
        }

        public void Apply(Camera cam)
        {
            bool batching = Opt.BatchedRendering;
            bool lights = Opt.LightsAndCanvases;
            if (urp != null)
            {
                urp.useSRPBatcher = batching;
                urp.shadowDistance = lights ? 45f : 150f;
                urp.shadowCascadeCount = lights ? 2 : 4;
            }
            GraphicsSettings.useScriptableRenderPipelineBatching = batching;

            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.requiresDepthTexture = !lights;   // 최적화 전: 필요 없는 깊이/불투명 텍스처 복사
                    data.requiresColorTexture = !lights;
                    data.renderPostProcessing = true;      // Bloom (광자포/가로등 HDR 발광)
                }
                cam.farClipPlane = lights ? 160f : 1000f;
            }
        }

        /// <summary>
        /// 전역 Bloom 볼륨: 임계값 1.0 이상(HDR)인 픽셀만 번지게 해서 광자포 빔/가로등 발광을 강조.
        /// </summary>
        void CreateBloomVolume()
        {
            var go = new GameObject("PostFX Volume (Bloom)");
            go.transform.SetParent(transform, false);
            bloomVolume = go.AddComponent<Volume>();
            bloomVolume.isGlobal = true;
            bloomVolume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "PT_Bloom_Runtime";
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(1.4f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(new Color(0.85f, 0.95f, 1f));
            bloomVolume.sharedProfile = profile;
        }

        void OnDestroy()
        {
            if (bloomVolume != null && bloomVolume.sharedProfile != null) Destroy(bloomVolume.sharedProfile);
            if (!saved || urp == null) return;
            urp.useSRPBatcher = savedSrpBatcher;
            urp.shadowDistance = savedShadowDistance;
            urp.shadowCascadeCount = savedCascades;
            GraphicsSettings.useScriptableRenderPipelineBatching = savedSrpBatcher;
        }
    }
}
