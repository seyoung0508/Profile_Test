using System.IO;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace ProfileTest.EditorTools
{
    /// <summary>
    /// 프로젝트 전체를 "최적화 전(Before)" / "최적화 후(After)" 상태로 전환.
    ///  - 코드: Assets/csc.rsp 의 -define:PT_UNOPTIMIZED (Unoptimized 폴더 코드 포함 여부)
    ///  - 에셋: 텍스처/오디오/모델 임포트 설정 (PTImportPostprocessor)
    ///  - 프로젝트 설정: 물리 레이어 매트릭스, Auto Sync Transforms, Fixed Timestep, Incremental GC
    /// Project Auditor 를 Before/After 로 각각 실행해서 비교하는 용도.
    /// </summary>
    public static class OptimizationMenu
    {
        const string CscPath = "Assets/csc.rsp";
        const string Define = "-define:PT_UNOPTIMIZED";

        [MenuItem("ProfileTest/2. Switch to BEFORE (unoptimized)", priority = 2)]
        public static void SwitchToBefore() => Apply(false);

        [MenuItem("ProfileTest/3. Apply ALL Optimizations (AFTER)", priority = 3)]
        public static void SwitchToAfter() => Apply(true);

        [MenuItem("ProfileTest/Show Current State", priority = 21)]
        static void ShowState()
        {
            bool code = File.Exists(CscPath) && File.ReadAllText(CscPath).Contains(Define);
            EditorUtility.DisplayDialog("ProfileTest",
                "Assets   : " + (PTImportPostprocessor.Optimized ? "AFTER (optimized)" : "BEFORE (unoptimized)") + "\n" +
                "Code     : " + (code ? "BEFORE code compiled (F1~F10 toggles available)" : "AFTER only (unoptimized code removed)") + "\n" +
                "Physics  : autoSyncTransforms=" + Physics.autoSyncTransforms + ", fixedDeltaTime=" + Time.fixedDeltaTime, "OK");
        }

        static void Apply(bool optimized)
        {
            File.WriteAllText(PTImportPostprocessor.StateFile, optimized ? "optimized" : "unoptimized");

            // 프로젝트 설정
            Physics.autoSyncTransforms = !optimized;
            Time.fixedDeltaTime = optimized ? 0.02f : 0.01f;
            Layers.ApplyCollisionMatrix(optimized);
            PlayerSettings.gcIncremental = optimized;
            PlayerSettings.stripEngineCode = optimized;

            // 에셋 재임포트
            AssetDatabase.ImportAsset(PTImportPostprocessor.StateFile);
            ProjectSetup.ReimportManagedAssets();

            // 코드 (define)
            File.WriteAllText(CscPath, optimized ? "" : Define + "\n");
            AssetDatabase.ImportAsset(CscPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh();
            CompilationPipeline.RequestScriptCompilation();
            AssetDatabase.SaveAssets();

            Debug.Log("[ProfileTest] Switched project to " + (optimized ? "AFTER (optimized)" : "BEFORE (unoptimized)") +
                      ". Scripts will recompile.");
        }
    }
}
