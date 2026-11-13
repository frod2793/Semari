using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;

namespace Semari.Editor
{
    /// <summary>WebGL에서 사용할 수 없는 선택 기능의 셰이더 변형을 제외합니다.</summary>
    public sealed class WebGlUnusedShaderStripper : IPreprocessShaders
    {
        /// <summary>렌더 파이프라인의 기본 스트리핑 후에 실행합니다.</summary>
        public int callbackOrder => int.MaxValue;

        /// <summary>다른 플랫폼과 일반 렌더링 셰이더는 보존합니다.</summary>
        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            StripUnsupportedVariants(EditorUserBuildSettings.activeBuildTarget, shader.name, data);
        }

        /// <summary>WebGPU와 다른 API를 보존하고 WebGL2의 비지원 변형만 제외합니다.</summary>
        private static void StripUnsupportedVariants(BuildTarget target, string shaderName, IList<ShaderCompilerData> data)
        {
            if (target != BuildTarget.WebGL)
                return;

            switch (shaderName)
            {
                case "Hidden/CoreSRP/CoreCopy":
                case "Hidden/VoxelizeShader":
                case "Hidden/Universal Render Pipeline/StencilDitherMaskSeed":
                case "Hidden/Universal/HDRDebugView":
                    for (int i = data.Count - 1; i >= 0; i--)
                    {
                        if (data[i].shaderCompilerPlatform == ShaderCompilerPlatform.GLES3x)
                            data.RemoveAt(i);
                    }
                    break;
            }
        }
    }
}
