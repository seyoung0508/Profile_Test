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

        void Awake()
        {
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
                    data.renderPostProcessing = false;
                }
                cam.farClipPlane = lights ? 160f : 1000f;
            }
        }

        void OnDestroy()
        {
            if (!saved || urp == null) return;
            urp.useSRPBatcher = savedSrpBatcher;
            urp.shadowDistance = savedShadowDistance;
            urp.shadowCascadeCount = savedCascades;
            GraphicsSettings.useScriptableRenderPipelineBatching = savedSrpBatcher;
        }
    }
}
