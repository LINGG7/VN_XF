Shader "VNovelizer/Blink Focus"
{
    Properties
    {
        [PerRendererData] _MainTex ("Background", 2D) = "white" {}
        _Opening ("Eyelid Opening", Range(0, 1)) = 0
        _BlurRadius ("Blur Radius", Float) = 0
        _SpriteUV ("Sprite UV Bounds", Vector) = (0, 0, 1, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Attributes
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 screen : TEXCOORD1;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _SpriteUV;
            float _Opening;
            float _BlurRadius;

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.color = input.color;
                output.uv = input.uv;
                output.screen = ComputeScreenPos(output.position);
                return output;
            }

            fixed4 sampleBackground(float2 uv)
            {
                return tex2D(_MainTex, clamp(uv, _SpriteUV.xy, _SpriteUV.zw));
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                if (_Opening <= 0.001) return fixed4(0, 0, 0, 1);

                // The eyelids remain fixed to the screen even when the background is cropped to cover.
                float2 screen = input.screen.xy / input.screen.w;
                float x = screen.x * 2 - 1;
                float arch = 0.69 - 0.21 * x * x;
                float center = 0.5 + 0.042 * (1 - _Opening);
                float margin = arch * _Opening - abs(screen.y - center);
                float aperture = smoothstep(0.005, 0.063, margin);
                aperture *= smoothstep(0, 0.14, _Opening);
                aperture = lerp(aperture, 1, smoothstep(0.82, 1, _Opening));
                if (aperture <= 0.001) return fixed4(0, 0, 0, 1);

                fixed4 background = sampleBackground(input.uv);
                if (_BlurRadius > 0.1)
                {
                    float2 sampleStep = _MainTex_TexelSize.xy * (_BlurRadius * 0.34);
                    background = 0;
                    [unroll] for (int y = -2; y <= 2; y++)
                    [unroll] for (int xOffset = -2; xOffset <= 2; xOffset++)
                    {
                        float wx = xOffset == 0 ? 6 : abs(xOffset) == 1 ? 4 : 1;
                        float wy = y == 0 ? 6 : abs(y) == 1 ? 4 : 1;
                        // Rotate the filter so aligned edges do not repeat as separate silhouettes.
                        float2 offset = float2(0.924 * xOffset - 0.383 * y, 0.383 * xOffset + 0.924 * y);
                        background += sampleBackground(input.uv + offset * sampleStep) * (wx * wy / 256);
                    }
                }
                return fixed4(background.rgb * input.color.rgb * aperture, 1);
            }
            ENDCG
        }
    }
}
