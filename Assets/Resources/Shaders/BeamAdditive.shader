// 광자포(EX 스킬) 빔/글로우 전용 가산(Additive) 셰이더.
// _MainTex : 모양 마스크 (빔은 폭 방향 그라디언트, 파티클은 원형 소프트 도트)
// _NoiseTex: 길이 방향으로 흐르는 에너지 노이즈 (_Scroll 속도로 이동)
// HDR 색상을 출력하므로 URP Bloom 과 함께 쓰면 빛 번짐이 생긴다.
// Resources 폴더에 있어 빌드에도 포함된다. (URP 에서도 LightMode 태그 없는 패스는 SRPDefaultUnlit 으로 렌더링됨)
Shader "ProfileTest/BeamAdditive"
{
    Properties
    {
        _MainTex ("Mask", 2D) = "white" {}
        _NoiseTex ("Noise", 2D) = "white" {}
        [HDR] _Color ("Color", Color) = (1,1,1,1)
        _Scroll ("Noise Scroll (xy)", Vector) = (0,0,0,0)
        _NoiseStrength ("Noise Strength", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _NoiseTex;
            float4 _MainTex_ST;
            float4 _NoiseTex_ST;
            float4 _Color;
            float4 _Scroll;
            float _NoiseStrength;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 uvNoise : TEXCOORD1;
                float4 color : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.uvNoise = TRANSFORM_TEX(v.uv, _NoiseTex) + _Scroll.xy * _Time.y;
                o.color = v.color;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float mask = tex2D(_MainTex, i.uv).r;
                float noise = tex2D(_NoiseTex, i.uvNoise).r;
                float k = mask * lerp(1.0, noise * 2.0, _NoiseStrength);
                float4 c = _Color * i.color;
                return float4(c.rgb * (k * c.a), k * c.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
