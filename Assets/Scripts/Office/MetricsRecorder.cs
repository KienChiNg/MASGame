using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Ghi chỉ số khách quan mỗi ngày game ra CSV (Mục 9.2), phân tích bằng analysis/analyze_results.py.
    /// Một file cho mỗi lần chạy: Experiments/results_&lt;cấu hình&gt;_&lt;nhãn&gt;.csv
    /// </summary>
    public class MetricsRecorder : MonoBehaviour
    {
        public OfficeEnvironment env;
        public bool writeCsv;
        public string filePath;

        const string Header =
            "run,config,config_name,day,employees,spawned,completed_on_time,completed_late,overdue,on_time_pct," +
            "avg_wait_h,workload_std,help_requests,help_joins,help_completions,conflicts,avg_stress,bugs,reviews," +
            "events,avg_recovery_h,satisfaction,dept0,dept1,clients,clients_served,clients_left,load,points";

        public void Open(string label)
        {
            writeCsv = true;
            string name = $"results_{(int)env.aiConfig}_{env.aiConfig}{(string.IsNullOrEmpty(label) ? "" : "_" + label)}.csv";
            filePath = Path.Combine(GameSettings.OutputDir, name);
            File.WriteAllText(filePath, Header + "\n");
            Debug.Log($"[Metrics] Ghi số liệu vào {filePath}");
        }

        public void RecordDay(OfficeEnvironment.DayReport rep)
        {
            if (!writeCsv || string.IsNullOrEmpty(filePath)) return;
            var s = env.board.stats;

            // Độ lệch chuẩn khối lượng việc giữa các nhân viên có mặt trong ngày (cân bằng tải).
            int n = 0;
            float sum = 0f, sq = 0f;
            foreach (var e in env.employees)
            {
                if (!e.gameObject.activeSelf) continue;
                float w = env.board.WorkDone(e.id);
                sum += w; sq += w * w; n++;
            }
            float mean = n > 0 ? sum / n : 0f;
            float std = n > 0 ? Mathf.Sqrt(Mathf.Max(0f, sq / n - mean * mean)) : 0f;
            float onTimePct = rep.onTime / (float)Mathf.Max(1, rep.onTime + rep.overdue) * 100f;
            int evCount = env.events != null ? env.events.today.Count : 0;
            float rec = env.events != null ? env.events.AvgRecoveryHours() : 0f;

            var c = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append(GameSettings.runLabel).Append(',')
              .Append((int)env.aiConfig).Append(',').Append(env.aiConfig).Append(',')
              .Append(rep.day).Append(',').Append(env.activeCount).Append(',')
              .Append(rep.spawned).Append(',').Append(rep.onTime).Append(',').Append(rep.late).Append(',').Append(rep.overdue).Append(',')
              .Append(onTimePct.ToString("F2", c)).Append(',')
              .Append(rep.avgWait.ToString("F3", c)).Append(',')
              .Append(std.ToString("F3", c)).Append(',')
              .Append(s.helpRequests).Append(',').Append(s.helpJoins).Append(',').Append(s.helpCompletions).Append(',')
              .Append(s.claimConflicts).Append(',')
              .Append(rep.avgStress.ToString("F2", c)).Append(',')
              .Append(rep.bugs).Append(',').Append(s.reviews).Append(',')
              .Append(evCount).Append(',').Append(rec.ToString("F3", c)).Append(',')
              .Append(rep.satisfaction.ToString("F3", c)).Append(',')
              .Append(rep.dept0).Append(',').Append(rep.dept1).Append(',')
              .Append(rep.clients).Append(',').Append(rep.clientsServed).Append(',').Append(rep.clientsLeft).Append(',')
              .Append((int)rep.load).Append(',').Append(rep.points).Append('\n');
            File.AppendAllText(filePath, sb.ToString());
        }
    }
}
