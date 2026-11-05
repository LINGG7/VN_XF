Shader "VNovelizer/Gallery Page Blur"
{
    Properties
    {
        [PerRendererData] _MainTex ("Page Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _BlurRadius ("Blur Radius (texture pixels)", Range(0,24)) = 12
        _BlurMipBias ("Blur mip smoothing", Float) = 0
        [HideInInspector] _FastBlur ("Five sample mip blur", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Face Culling", Float) = 0
        [HideInInspector] _CurlShadowAxis ("Curl shadow axis and hinge", Vector) = (1,0,0,0)
        [HideInInspector] _CurlShadow ("Curl shadow position, width and strength", Vector) = (0,1,0,0)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull [_Cull] Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; };
            struct v2f { float4 vertex:SV_POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; float4 world:TEXCOORD1; };
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BlurRadius;
            float _BlurMipBias;
            float _FastBlur;
            float4 _CurlShadowAxis, _CurlShadow;
            fixed4 _Color, _TextureSampleAdd;
            float4 _ClipRect;
            v2f vert(appdata v) { v2f o; o.world=v.vertex; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color*_Color; return o; }
            fixed4 frag(v2f i):SV_Target
            {
                // A normalized Gaussian kernel softens paper detail and keeps
                // the original light and color. The book silhouette stays crisp.
                float4 c=0;
                if(_BlurRadius<.001)
                {
                    // Sharp endpoints do not need the blur kernel.
                    c=tex2D(_MainTex,saturate(i.uv));
                }
                else if(_FastBlur>.5)
                {
                    float2 d=_MainTex_TexelSize.xy*_BlurRadius*.5;
                    c=tex2Dbias(_MainTex,float4(i.uv,0,_BlurMipBias))*.4;
                    c+=tex2Dbias(_MainTex,float4(saturate(i.uv+d),0,_BlurMipBias))*.15;
                    c+=tex2Dbias(_MainTex,float4(saturate(i.uv-d),0,_BlurMipBias))*.15;
                    c+=tex2Dbias(_MainTex,float4(saturate(i.uv+float2(d.x,-d.y)),0,_BlurMipBias))*.15;
                    c+=tex2Dbias(_MainTex,float4(saturate(i.uv+float2(-d.x,d.y)),0,_BlurMipBias))*.15;
                }
                else
                {
                [unroll] for(int y=-2;y<=2;y++)
                [unroll] for(int x=-2;x<=2;x++)
                {
                    float wx=x==0?6:(abs(x)==1?4:1);
                    float wy=y==0?6:(abs(y)==1?4:1);
                    float2 offset=float2(x,y)*_MainTex_TexelSize.xy*_BlurRadius*.5;
                    c+=tex2Dbias(_MainTex,float4(saturate(i.uv+offset),0,_BlurMipBias))*(wx*wy/256.0);
                }
                }
                c=(c+_TextureSampleAdd)*i.color;
                float across=dot(i.world.xy-_CurlShadowAxis.zw,_CurlShadowAxis.xy);
                float shadow=(across-_CurlShadow.x)/max(1,_CurlShadow.y);
                c.rgb*=1-_CurlShadow.z*exp(-shadow*shadow*2);
                #ifdef UNITY_UI_CLIP_RECT
                c.a*=UnityGet2DClipping(i.world.xy,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a-.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
