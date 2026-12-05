using System.Diagnostics;
using Unity.MLAgents;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Tự bước Academy của ML-Agents trong FixedUpdate để đo chính xác chi phí suy luận policy (Mục 9.3):
    /// thời gian mỗi bước Academy chia cho số quyết định trong bước đó = ms / agent / quyết định.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class MLStepper : MonoBehaviour
    {
        public static double totalStepMs;
        public static long totalSteps;
        public static long decisionsAtStart;

        readonly Stopwatch _sw = new Stopwatch();

        void Awake()
        {
            Academy.Instance.AutomaticSteppingEnabled = false;
        }

        void FixedUpdate()
        {
            _sw.Restart();
            Academy.Instance.EnvironmentStep();
            _sw.Stop();
            totalStepMs += _sw.Elapsed.TotalMilliseconds;
            totalSteps++;
        }

        public static void ResetStats()
        {
            totalStepMs = 0;
            totalSteps = 0;
            decisionsAtStart = EmployeeAgent.totalDecisions;
        }

        public static double MsPerDecision
        {
            get
            {
                long d = EmployeeAgent.totalDecisions - decisionsAtStart;
                return d > 0 ? totalStepMs / d : 0;
            }
        }

        void OnDestroy()
        {
            if (Academy.IsInitialized) Academy.Instance.AutomaticSteppingEnabled = true;
        }
    }
}
