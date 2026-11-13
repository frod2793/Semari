using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Semari.Editor
{
    /// <summary>모든 WebGL 빌드에서 배포용 LTO와 개발용 빠른 빌드를 고정합니다.</summary>
    public sealed class WebGlBuildOptimization : BuildPlayerProcessor
    {
        /// <summary>플랫폼 빌드 설정을 읽기 전에 최적화 정책을 적용합니다.</summary>
        public override int callbackOrder => int.MinValue;

        /// <summary>다른 플랫폼과 BuildOptions를 보존하고 WebGL 최적화만 지정합니다.</summary>
        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
        {
            BuildPlayerOptions options = buildPlayerContext.BuildPlayerOptions;
            if (options.target != BuildTarget.WebGL)
                return;

            // WebGL 모듈이 없는 다른 플랫폼 Editor에서도 이 콜백을 컴파일할 수 있어야 합니다.
            Type settings = Type.GetType("UnityEditor.WebGL.UserBuildSettings, UnityEditor.WebGL.Extensions", true);
            var optimization = settings.GetProperty("codeOptimization");
            string mode = (options.options & BuildOptions.Development) != 0 ? "BuildTimes" : "DiskSizeLTO";
            optimization.SetValue(null, Enum.Parse(optimization.PropertyType, mode));
            Debug.Log($"[WebGlBuildOptimization] 빌드 최적화 적용: {mode}");
        }
    }
}
