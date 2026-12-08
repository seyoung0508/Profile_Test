using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// ProfilerRecorder 로 주요 카운터를 읽어 화면 우측 상단에 표시 (스크린샷 비교용).
    /// 텍스트는 0.25초마다 StringBuilder 로 한 번만 만든다.
    /// </summary>
    public class PerfStats : MonoBehaviour
    {
        public static PerfStats I { get; private set; }

        ProfilerRecorder mainThread, gcAlloc, gcAllocCount, drawCalls, batches, setPass, tris, totalMem, gcUsed;
        readonly StringBuilder sb = new StringBuilder(512);
        float nextRefresh;
        float fpsAccum;
        int fpsFrames;
        float fps, frameMs;

        public string Text { get; private set; } = "";
        public float Fps => fps;
        public float FrameMs => frameMs;

        void Awake() => I = this;

        void OnEnable()
        {
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 15);
            gcAllocCount = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocation In Frame Count", 15);
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            totalMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            gcUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
        }

        void OnDisable()
        {
            mainThread.Dispose(); gcAlloc.Dispose(); gcAllocCount.Dispose(); drawCalls.Dispose(); batches.Dispose();
            setPass.Dispose(); tris.Dispose(); totalMem.Dispose(); gcUsed.Dispose();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        static double Avg(ProfilerRecorder r)
        {
            int n = r.Capacity;
            if (n == 0 || r.Count == 0) return 0;
            double sum = 0;
            int c = Mathf.Min(r.Count, n);
            for (int i = 0; i < c; i++) sum += r.GetSample(i).Value;
            return sum / c;
        }

        void Update()
        {
            fpsAccum += Time.unscaledDeltaTime;
            fpsFrames++;
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.25f;
            fps = fpsFrames / Mathf.Max(0.0001f, fpsAccum);
            frameMs = 1000f * fpsAccum / Mathf.Max(1, fpsFrames);
            fpsAccum = 0f; fpsFrames = 0;

            sb.Clear();
            sb.Append("FPS ").Append(Mathf.RoundToInt(fps)).Append("  (").Append(frameMs.ToString("0.0")).Append(" ms)\n");
            if (mainThread.Valid) sb.Append("Main Thread ").Append((Avg(mainThread) * 1e-6).ToString("0.0")).Append(" ms\n");
            if (gcAlloc.Valid) sb.Append("GC Alloc/frame ").Append((gcAlloc.LastValue / 1024f).ToString("0.0")).Append(" KB");
            if (gcAllocCount.Valid) sb.Append(" (").Append(gcAllocCount.LastValue).Append(" allocs)");
            sb.Append('\n');
            if (batches.Valid) sb.Append("Batches ").Append(batches.LastValue);
            if (drawCalls.Valid) sb.Append("  Draw Calls ").Append(drawCalls.LastValue);
            if (setPass.Valid) sb.Append("  SetPass ").Append(setPass.LastValue);
            sb.Append('\n');
            if (tris.Valid) sb.Append("Tris ").Append((tris.LastValue / 1000f).ToString("0.0")).Append("K\n");
            if (totalMem.Valid) sb.Append("Used Mem ").Append((totalMem.LastValue / (1024f * 1024f)).ToString("0")).Append(" MB");
            if (gcUsed.Valid) sb.Append("  GC Heap ").Append((gcUsed.LastValue / (1024f * 1024f)).ToString("0.0")).Append(" MB");
            sb.Append('\n');
            var em = EnemyManager.I;
            if (em != null) sb.Append("Enemies ").Append(em.AliveCount).Append(" alive / ").Append(em.ActiveCount).Append(" active\n");
            Text = sb.ToString();
        }
    }
}
