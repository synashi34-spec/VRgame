Shader "Custom/LocalFocusFog"
{
    Properties
    {
        _Color ("Main Color", Color) = (1,1,1,1)
        _MainTex ("Texture", 2D) = "white" {}
        _FogColor ("Fog Color", Color) = (0.6, 0.65, 0.7, 1)
        _BaseFogAmount ("Base Fog Amount (0-1)", Range(0, 1)) = 1.0

        [Header(Player Feet Fog Settings)]
        _PlayerClearRadius ("Player Feet Radius", Float) = 1.2
        _PlayerEdgeSoftness ("Player Feet Softness", Float) = 1.0

        [Header(Speaker Fog Settings)]
        _ClearRadius ("Speaker Clear Radius", Float) = 2.5
        _EdgeSoftness ("Speaker Edge Softness", Float) = 2.5

        [Header(Item Beacon Fog Settings)]
        _ItemBeaconRadius ("Item Beacon Radius", Float) = 0.5
        _ItemBeaconSoftness ("Item Beacon Softness", Float) = 0.8
        _ItemBeaconVisibility ("Item Beacon Visibility (0-1)", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 100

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
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _FogColor;
            float _BaseFogAmount;

            float _PlayerClearRadius;
            float _PlayerEdgeSoftness;

            float _ClearRadius;
            float _EdgeSoftness;

            float _ItemBeaconRadius;
            float _ItemBeaconSoftness;
            float _ItemBeaconVisibility;

            float4 _PlayerPos;
            float4 _SpeakerPos;
            // 3つの依頼物の座標（wが1なら有効）
            float4 _ItemPos0;
            float4 _ItemPos1;
            float4 _ItemPos2;

            float DistanceToSegment(float3 p, float3 a, float3 b)
            {
                float3 ab = b - a;
                float lenSq = dot(ab, ab);
                if (lenSq < 0.0001) return distance(p, a);
                float t = saturate(dot(p - a, ab) / lenSq);
                float3 projection = a + t * ab;
                return distance(p, projection);
            }

            // 依頼物の周囲（水平距離XZ）だけうっすら霧を晴らす計算
            float CalcItemBeacon(float3 worldPos, float4 itemPos)
            {
                if (itemPos.w < 0.5) return 0.0;
                // 水平距離で測ることで、依頼物の真上〜足元の床まで丸く浮かび上がる
                float dXZ = distance(worldPos.xz, itemPos.xz);
                float fade = 1.0 - smoothstep(_ItemBeaconRadius, _ItemBeaconRadius + _ItemBeaconSoftness, dXZ);
                return fade * _ItemBeaconVisibility;
            }

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 lightDir = normalize(float3(0.5, 1.0, 0.3));
                float ndotl = max(0.3, dot(normalize(i.worldNormal), lightDir));

                fixed4 col = tex2D(_MainTex, i.uv) * _Color;
                col.rgb *= ndotl;

                // 0. プレイヤーの足元
                float dPlayerXZ = distance(i.worldPos.xz, _PlayerPos.xz);
                float playerReveal = 1.0 - smoothstep(_PlayerClearRadius, _PlayerClearRadius + _PlayerEdgeSoftness, dPlayerXZ);

                // 1. 最も近い話者との間
                float speakerReveal = 0.0;
                if (_SpeakerPos.w > 0.001)
                {
                    float dSpeaker = DistanceToSegment(i.worldPos, _PlayerPos.xyz, _SpeakerPos.xyz);
                    float spatialFade = 1.0 - smoothstep(_ClearRadius, _ClearRadius + _EdgeSoftness, dSpeaker);
                    speakerReveal = spatialFade * _SpeakerPos.w;
                }

                // 2. 依頼物3つのビーコン（真上・足元だけうっすら晴れる）
                float beacon0 = CalcItemBeacon(i.worldPos, _ItemPos0);
                float beacon1 = CalcItemBeacon(i.worldPos, _ItemPos1);
                float beacon2 = CalcItemBeacon(i.worldPos, _ItemPos2);
                float itemReveal = max(beacon0, max(beacon1, beacon2));

                float totalReveal = max(playerReveal, max(speakerReveal, itemReveal));
                float fogFactor = (1.0 - totalReveal) * _BaseFogAmount;

                col.rgb = lerp(col.rgb, _FogColor.rgb, fogFactor);
                return col;
            }
            ENDCG
        }
    }
}