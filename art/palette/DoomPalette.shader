// URP full-screen pass: snaps every pixel on screen to the nearest of 256 palette colors.
// Use with a Full Screen Pass Renderer Feature; set _Palette to doom-palette-256x1.png.
Shader "Custom/DoomPalette"
{
    Properties
    {
        _Palette ("Palette (256x1)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D(_Palette);

            half4 Frag(Varyings i) : SV_Target
            {
                float3 c = SAMPLE_TEXTURE2D(_BlitTexture, sampler_PointClamp, i.texcoord).rgb;
                float best = 1e9;
                float3 result = 0;
                // ponytail: brute-force 256 lookups per pixel; bake a 3D LUT if it ever shows up in the profiler
                for (int k = 0; k < 256; k++)
                {
                    float3 p = LOAD_TEXTURE2D(_Palette, int2(k, 0)).rgb;
                    float3 d = c - p;
                    float dist = dot(d, d);
                    if (dist < best) { best = dist; result = p; }
                }
                return half4(result, 1);
            }
            ENDHLSL
        }
    }
}
