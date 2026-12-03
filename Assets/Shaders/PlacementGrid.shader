// 配置中の補助のマス目。面ごとに 1 枚の板を描き、線はワールド座標から計算する。
// ・線の交点も 1 回しか塗らないので、重なり部分が濃くならない
// ・道（_PieceMin〜_PieceMax）から離れるほど薄くなり、_FadeEnd で消える（端に枠は出ない）
// ・面の法線の向きの軸には線を引かない（その面に沿った 2 軸だけ）
// ・線が画面の 1 ピクセルより細くなったら太さの代わりに濃さを下げ、遠くでちらつかないようにする
Shader "Babel/PlacementGrid"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 0.35)
        _GridSize ("Grid Size", Float) = 0.5
        _LineWidth ("Line Width", Float) = 0.01
        _Origin ("Origin", Vector) = (0, 0, 0, 0)
        _PieceMin ("Piece Min", Vector) = (0, 0, 0, 0)
        _PieceMax ("Piece Max", Vector) = (0, 0, 0, 0)
        _FadeStart ("Fade Start", Float) = 0.5
        _FadeEnd ("Fade End", Float) = 2.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Grid"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _GridSize;
                float _LineWidth;
                float4 _Origin;
                float4 _PieceMin;
                float4 _PieceMax;
                float _FadeStart;
                float _FadeEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p = i.positionWS;
                // 面に沿った軸は 1、法線の軸は 0
                float3 inPlane = step(abs(normalize(i.normalWS)), 0.5);

                // 各軸で一番近い線までの距離（ワールドの m）
                float3 d = abs(frac((p - _Origin.xyz) / _GridSize - 0.5) - 0.5) * _GridSize;
                float3 aa = max(fwidth(p), 1e-5);
                float hw = _LineWidth * 0.5;
                float3 lines = 1 - smoothstep(hw - aa, hw + aa, d);
                lines *= saturate(_LineWidth / aa) * inPlane;
                // 交点は max でまとめる（足さない）
                float mask = max(lines.x, max(lines.y, lines.z));

                // 道からの距離で薄くする
                float3 outside = max(0, max(_PieceMin.xyz - p, p - _PieceMax.xyz)) * inPlane;
                float fade = 1 - smoothstep(_FadeStart, _FadeEnd, length(outside));

                return half4(_Color.rgb, _Color.a * mask * fade);
            }
            ENDHLSL
        }
    }
}
