using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;

namespace Semari.Tests.EditMode
{
    public sealed class WebGlUnusedShaderStripperTests
    {
        [TestCase("Hidden/CoreSRP/CoreCopy")]
        [TestCase("Hidden/VoxelizeShader")]
        [TestCase("Hidden/Universal Render Pipeline/StencilDitherMaskSeed")]
        [TestCase("Hidden/Universal/HDRDebugView")]
        public void WebGlRemovesOnlyGlesVariantsAndPreservesWebGpu(string shaderName)
        {
            var variants = new List<ShaderCompilerData>
            {
                Variant(ShaderCompilerPlatform.GLES3x),
                Variant(ShaderCompilerPlatform.WebGPU),
                Variant(ShaderCompilerPlatform.Metal),
                Variant(ShaderCompilerPlatform.GLES3x)
            };
            Strip(BuildTarget.WebGL, shaderName, variants);
            CollectionAssert.AreEqual(new[] { ShaderCompilerPlatform.WebGPU, ShaderCompilerPlatform.Metal },
                variants.Select(v => v.shaderCompilerPlatform));
        }

        [TestCase(BuildTarget.StandaloneOSX, "Hidden/CoreSRP/CoreCopy")]
        [TestCase(BuildTarget.WebGL, "Universal Render Pipeline/Lit")]
        [TestCase(BuildTarget.WebGL, "Hidden/CoreSRP/CoreCopyExtra")]
        public void OtherTargetsAndShaderNamesPreserveVariants(BuildTarget target, string shaderName)
        {
            var variants = new List<ShaderCompilerData> { Variant(ShaderCompilerPlatform.GLES3x) };
            Strip(target, shaderName, variants);
            Assert.AreEqual(1, variants.Count);
        }

        private static ShaderCompilerData Variant(ShaderCompilerPlatform platform)
        {
            object variant = new ShaderCompilerData();
            typeof(ShaderCompilerData).GetField("m_ShaderCompilerPlatform", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(variant, platform);
            return (ShaderCompilerData)variant;
        }

        private static void Strip(BuildTarget target, string shaderName, IList<ShaderCompilerData> variants)
        {
            Type type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Semari.Editor.WebGlUnusedShaderStripper"))
                .First(t => t != null);
            MethodInfo method = type.GetMethod("StripUnsupportedVariants", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method, "WebGPU를 보존하는 변형별 스트리핑 진입점이 필요합니다");
            method.Invoke(null, new object[] { target, shaderName, variants });
        }
    }
}
