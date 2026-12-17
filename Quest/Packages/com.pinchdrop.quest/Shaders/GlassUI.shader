// Quest 3 / OpenXR-friendly translucent glass UI. This shader approximates a frosted liquid-glass
// panel with rounded corners, an inner edge highlight and a top sheen. It deliberately avoids a
// real-time background refraction or camera blur pass; those are expensive on standalone headsets.

Shader "PinchDrop/GlassUI"
{
    Properties
    {
        _MainTex ("Panel Texture", 2D) = "white" {}
        _Color ("Glass Tint", Color) = (0.10, 0.14, 0.20, 0.55)
        _EdgeColor ("Edge Highlight", Color) = (1.0, 1.0, 1.0, 0.32)
        _SheenColor ("Top Sheen", Color) = (0.85, 0.92, 1.0, 0.18)
        _CornerRadius ("Corner Radius", Range(0.0, 0.5)) = 0.12
        _BorderWidth ("Inner Border Width", Range(0.0, 0.2)) = 0.035
        _SheenStrength ("Top Sheen Strength", Range(0.0, 1.0)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        LOD 100

        ZWrite Off
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _Color;
            float4 _EdgeColor;
            float4 _SheenColor;
            float _CornerRadius;
            float _BorderWidth;
            float _SheenStrength;

            v2f vert(appdata input)
            {
                v2f output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float2 centered = abs(input.uv - 0.5);
                float2 halfSize = float2(0.5, 0.5);
                float2 roundedCorner = centered - halfSize + _CornerRadius;

                float distanceToEdge = length(max(roundedCorner, 0.0)) - _CornerRadius;
                float antialias = fwidth(distanceToEdge);
                float roundedMask = 1.0 - smoothstep(-antialias, antialias, distanceToEdge);

                float innerBorder = 1.0 - smoothstep(0.0, _BorderWidth, abs(distanceToEdge));
                float topSheen = smoothstep(0.15, 1.0, input.uv.y);

                fixed4 textureColor = tex2D(_MainTex, input.uv);
                fixed4 glassColor = _Color;
                glassColor.rgb = lerp(glassColor.rgb, textureColor.rgb, textureColor.a);

                glassColor.rgb += _EdgeColor.rgb * innerBorder * _EdgeColor.a;
                glassColor.rgb += _SheenColor.rgb * topSheen * _SheenColor.a * _SheenStrength;
                glassColor.a *= roundedMask;

                return glassColor;
            }
            ENDCG
        }
    }
}
