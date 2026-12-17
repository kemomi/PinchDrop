// Additive Quest-friendly energy particles. The point pass draws a soft radial halo with a bright
// white-hot core; the trail pass draws the short line streaks maintained by GlowPointRenderer.
// Both passes avoid depth writes and expensive blur/refraction work.

Shader "PinchDrop/GlowParticle"
{
    Properties
    {
        _PointSize ("Point Size", Range(2.0, 64.0)) = 14.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "GlowPoints"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                float psize : PSIZE;
            };

            float _PointSize;

            v2f vert(appdata input)
            {
                v2f output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = float2(0.5f, 0.5f);
                output.color = input.color;

                float viewDistance = max(1.0, -UnityObjectToViewPos(input.vertex).z);
                output.psize = _PointSize / viewDistance;
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float radialDistance = length(input.uv - 0.5f);
                float core = smoothstep(0.18f, 0.0f, radialDistance);
                float halo = smoothstep(0.5f, 0.0f, radialDistance);

                fixed4 color = input.color;
                color.rgb += core * (1.0f - color.rgb) * color.a;
                return fixed4(color.rgb, halo * color.a);
            }
            ENDCG
        }

        Pass
        {
            Name "GlowTrails"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
            };

            v2f vert(appdata input)
            {
                v2f output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.color = input.color;
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                return input.color;
            }
            ENDCG
        }
    }
}
