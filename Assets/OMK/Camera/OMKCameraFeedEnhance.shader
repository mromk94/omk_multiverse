// OMK camera-feed enhancement for RawImage. One pass over the feed:
// exposure lift (auto low-light), contrast, saturation, warm tint,
// vignette, film grain and a faint scanline — all uniform driven.
Shader "OMK/CameraFeedEnhance"
{
    Properties
    {
        _MainTex ("Feed", 2D) = "white" {}
        _Exposure ("Exposure lift", Range(0.5, 3.0)) = 1.0
        _Lift ("Shadow lift", Range(0.0, 1.0)) = 0.0
        _Contrast ("Contrast", Range(0.5, 2.0)) = 1.08
        _Saturation ("Saturation", Range(0.0, 2.0)) = 1.18
        _Vignette ("Vignette", Range(0.0, 1.0)) = 0.25
        _Grain ("Film grain", Range(0.0, 0.2)) = 0.035
        _Scan ("Scanlines", Range(0.0, 0.2)) = 0.04
        _Tint ("Warm tint", Color) = (1.03, 1.0, 0.96, 1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            sampler2D _MainTex;
            float _Exposure, _Lift, _Contrast, _Saturation, _Vignette, _Grain, _Scan;
            fixed4 _Tint;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                float lum = dot(c.rgb, float3(0.299, 0.587, 0.114));

                // Shadow lift + exposure — low-light rescue.
                c.rgb = c.rgb / max(1.0 - _Lift * (1.0 - lum), 0.05) * _Exposure;
                // Contrast around mid grey, then saturation + warm tint.
                c.rgb = (c.rgb - 0.5) * _Contrast + 0.5;
                lum = dot(c.rgb, float3(0.299, 0.587, 0.114));
                c.rgb = lerp(lum.xxx, c.rgb, _Saturation) * _Tint.rgb;

                // Vignette — frames the hunt like a scope.
                float2 d = i.uv - 0.5;
                c.rgb *= 1.0 - _Vignette * dot(d, d) * 2.2;

                // Faint scanlines + animated grain — sensor character.
                c.rgb *= 1.0 - _Scan * (0.5 + 0.5 * sin(i.uv.y * _ScreenParams.y * 3.14159));
                c.rgb += (hash(i.uv * _ScreenParams.xy + _Time.y * 61.0) - 0.5) * _Grain;

                c.rgb = saturate(c.rgb);
                return c;
            }
            ENDCG
        }
    }
}
