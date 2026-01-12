Shader "Unlit/DecalInstance"
{
	Properties
	{
		[Toggle(_NORMALMAP)] _USENORMALMAP("Use Normal Map", Float) = 0
		[HDR] _Color("Color", Color) = (0.5,0.5,0.5,1)
		[MainTexture] _MainTex("Albedo Array", 2DArray) = "white" {}
		[IntRange]_texIndex("Texture Index", Range(0,1)) = 0
		_ProgressNoise("Progress Noise", 2D) = "white" {}
		_NormalMap("Normal Map", 2D) = "bump" {}
		_Progress("Simulation Factor",Range(0,1)) = 1
		[IntRange] _StencilRef ("Stencil Reference Value", Range(0,255)) = 6
	}

		SubShader
		{
			Tags{"RenderType" = "Transparent"  "Queue" = "Transparent" "RenderPipeline" = "UniversalRenderPipeline" "IgnoreProjector" = "True"}
			LOD 100
			
			Stencil
			{
				Ref [_StencilRef]  // 使用属性面板里设置的值
        		Comp Equal         // 比较条件：只有当缓冲区的标号“等于”Ref值时才渲染
        		Pass Keep          // 如果通过测试，保持原来的值（只读取不修改）
			}

			Pass
			{
				Name "StandardLit"
				Tags{"LightMode" = "UniversalForward"}


				Blend SrcAlpha OneMinusSrcAlpha
				ZWrite Off
				Cull Back

				HLSLPROGRAM
				#pragma prefer_hlslcc gles
				#pragma exclude_renderers d3d11_9x
				#pragma target 3.5


				// Material Keywords
				// unused shader_feature variants are stripped from build automatically
				#pragma shader_feature _NORMALMAP
				#pragma shader_feature _RECEIVE_SHADOWS_OFF

				// -------------------------------------
				// Universal Render Pipeline keywords
				#pragma multi_compile _ _MAIN_LIGHT_SHADOWS
				#pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
				#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
				#pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
				#pragma multi_compile _ _SHADOWS_SOFT
				#pragma multi_compile _ _MIXED_LIGHTING_SUBTRACTIVE

				// -------------------------------------
				// Unity defined keywords
				#pragma multi_compile _ DIRLIGHTMAP_COMBINED
				#pragma multi_compile _ LIGHTMAP_ON
				#pragma multi_compile_fog

				//--------------------------------------
				// GPU Instancing
				#pragma multi_compile_instancing

				#pragma vertex LitPassVertex
				#pragma fragment LitPassFragment

				
				#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
				#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
				#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"


				struct Attributes
				{
					float4 positionOS   : POSITION;
					float3 normalOS     : NORMAL;
					float4 tangentOS    : TANGENT;
					float2 uv           : TEXCOORD0;
					UNITY_VERTEX_INPUT_INSTANCE_ID
				};

				struct Varyings
				{
					float4 uv                       : TEXCOORD0;
					float4 positionWSAndFogFactor   : TEXCOORD2; // xyz: positionWS, w: vertex fog factor
					half3  normalWS                 : TEXCOORD3;
					float3 worldDirection			: TEXCOORD4;

#if _NORMALMAP
					half3 tangentWS                 : TEXCOORD5;
					half3 bitangentWS               : TEXCOORD6;
#endif
					float4 positionCS               : SV_POSITION;
					UNITY_VERTEX_INPUT_INSTANCE_ID
					UNITY_VERTEX_OUTPUT_STEREO //Insert

				};

				Varyings LitPassVertex(Attributes input)
				{
					Varyings output;

					UNITY_SETUP_INSTANCE_ID(input);
					#if defined(UNITY_COMPILER_HLSL)
					#define UNITY_INITIALIZE_OUTPUT(type,name) name = (type)0;
					#else
					#define UNITY_INITIALIZE_OUTPUT(type,name)
					#endif
					UNITY_INITIALIZE_OUTPUT(Varyings, output); //Insert
					UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output); //Insert
					UNITY_TRANSFER_INSTANCE_ID(input,  output);

					VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
					float fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
					output.uv = vertexInput.positionNDC;
					output.positionWSAndFogFactor = float4(vertexInput.positionWS, fogFactor);
					output.normalWS = TransformObjectToWorldDir(float3(0, 1, 0));
#ifdef _NORMALMAP
					output.tangentWS = TransformObjectToWorldDir(float3(1, 0, 0));
					output.bitangentWS = TransformObjectToWorldDir(float3(0, 0, 1));
#endif
					output.positionCS = vertexInput.positionCS;
					output.worldDirection = vertexInput.positionWS.xyz - _WorldSpaceCameraPos;
					return output;
				}

				TEXTURE2D_X(_CameraDepthTexture);
				SAMPLER(sampler_CameraDepthTexture);
				TEXTURE2D(_ProgressNoise);
				SAMPLER(sampler_ProgressNoise);
				TEXTURE2D_ARRAY(_MainTex);
				SAMPLER(sampler_MainTex);
				TEXTURE2D(_NormalMap);
				SAMPLER(sampler_NormalMap);


				UNITY_INSTANCING_BUFFER_START(Props)
					UNITY_DEFINE_INSTANCED_PROP(half, _Progress)
					UNITY_DEFINE_INSTANCED_PROP(half4, _Color)
					UNITY_DEFINE_INSTANCED_PROP(int, _texIndex)
				UNITY_INSTANCING_BUFFER_END(Props)



				float SampleSceneDepth(float4 uv)
				{
					//divide by W to properly interpolate by depth ... 
					return SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_CameraDepthTexture, UnityStereoTransformScreenSpaceTex(uv.xy / uv.w)).r;
				}

				//UNITY_DECLARE_SCREENSPACE_TEXTURE(_CameraDepthTexture); //Insert

				half4 LitPassFragment(Varyings input) : SV_Target
				{

					UNITY_SETUP_INSTANCE_ID(input);

					UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input); //Insert

					float3 positionWS = input.positionWSAndFogFactor.xyz;

					// ------深度重建世界坐标------
            		// 矫正透视除法
					float perspectiveDivide = 1.0f / input.uv.w;
					float3 direction = input.worldDirection * perspectiveDivide;

					// 采样当前像素后真实物体的深度
					float depth = SampleSceneDepth(input.uv);

					// 深度值转换为眼睛到物体的距离
					float sceneZ = LinearEyeDepth(depth, _ZBufferParams);

					// 计算真实世界坐标
            		// 公式：相机位置 + 射线方向 * 深度距离 = 物体位置
					float3 wpos = direction * sceneZ + _WorldSpaceCameraPos;

					// ------投影计算------
            		// 重建的世界坐标转回贴花包围盒
					float3 opos = TransformWorldToObject(wpos);
					// 平面投影：取xz作为uv + 0.5
					float2 decalUV = opos.xy + 0.5;
					input.uv = float4(decalUV, 0, 0);
					SurfaceData surfaceData;

					float texIndex = UNITY_ACCESS_INSTANCED_PROP(Props, _texIndex);
					half4 albedoAlpha = SAMPLE_TEXTURE2D_ARRAY(_MainTex, sampler_MainTex, decalUV, texIndex);
					surfaceData.alpha = albedoAlpha.a * UNITY_ACCESS_INSTANCED_PROP(Props, _Color).a;
					surfaceData.albedo = albedoAlpha.rgb * UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;
					surfaceData.normalTS = SampleNormal(input.uv, TEXTURE2D_ARGS(_NormalMap, sampler_NormalMap), 1);
					surfaceData.occlusion = 1;
					surfaceData.specular = 0.2;
					surfaceData.metallic = 0;
					surfaceData.smoothness = 0.5;

					// ------法线处理------
					#if _NORMALMAP
 						half3 normalWS = TransformTangentToWorld(surfaceData.normalTS,
						half3x3(input.tangentWS, input.bitangentWS, input.normalWS));
					#else
						half3 normalWS = input.normalWS;
					#endif
						normalWS = normalize(normalWS);

					// ------光照计算------
					half3 bakedGI = SampleSH(normalWS);
					BRDFData brdfData;
					InitializeBRDFData(surfaceData.albedo, surfaceData.metallic, surfaceData.specular, surfaceData.smoothness, surfaceData.alpha, brdfData);

					// 主光源
					#ifdef _MAIN_LIGHT_SHADOWS
						Light mainLight = GetMainLight(TransformWorldToShadowCoord(wpos));
					#else
						Light mainLight = GetMainLight();
					#endif
						half3 viewDirectionWS = SafeNormalize(GetCameraPositionWS() - wpos);
						half3 color = GlobalIllumination(brdfData, bakedGI, surfaceData.occlusion, normalWS, viewDirectionWS);
						color += LightingPhysicallyBased(brdfData, mainLight, normalWS, viewDirectionWS);

					// 额外光源
					#ifdef _ADDITIONAL_LIGHTS
						int additionalLightsCount = GetAdditionalLightsCount();
						for (int i = 0; i < additionalLightsCount; ++i)
						{
							Light light = GetAdditionalLight(i, wpos);
							color += LightingPhysicallyBased(brdfData, light, normalWS, viewDirectionWS);
						}
					#endif

					// 雾效
					float fogFactor = input.positionWSAndFogFactor.w;
					color = MixFog(color, fogFactor);

					// ------裁剪与溶解------
					float3 absOpos = abs(opos);
					half progress = UNITY_ACCESS_INSTANCED_PROP(Props, _Progress);
					// 溶解计算：基于噪声图和进度值来剔除像素
					progress = saturate((progress * 1.2 - SAMPLE_TEXTURE2D(_ProgressNoise, sampler_ProgressNoise, input.uv).r) / 0.2);

					// 裁剪包围盒之外的投影 (Box Projection Clipping)
					// opos 范围是 -0.5 到 0.5。如果 abs(opos) > 0.5，说明这个像素对应的物体跑出了贴花包围盒的范围
					// step 函数会返回 0，从而把 alpha 设为 0（不显示）
					surfaceData.alpha *=step(max(absOpos.x, max(absOpos.y, absOpos.z)), 0.5)* progress;
					return half4(color, surfaceData.alpha);
			}
			ENDHLSL
		}


	}
}
