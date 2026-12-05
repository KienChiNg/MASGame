"""
Vẽ đồ thị huấn luyện MA-POCA (Chương 3.2) từ log TensorBoard của mlagents-learn.

Đầu vào : ML/results/<run-id>/OfficeWorker/events.out.tfevents.*
Đầu ra  : Experiments/report/training_curves.png, training_summary.md

Chạy:   .venv\\Scripts\\python analysis/plot_training.py [ML/results]
"""
import glob
import os
import sys

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
from tensorboard.backend.event_processing.event_accumulator import EventAccumulator  # noqa: E402

ROOT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "ML", "results")
OUT = os.path.join(os.path.dirname(__file__), "..", "Experiments", "report")
os.makedirs(OUT, exist_ok=True)

# Các lượt huấn luyện của bản 8 nhân viên + "Gặp khách" (xem Mục 6.5 kịch bản). Đổi run-id ở đây để vẽ vòng khác.
# office_full_v9: cấu hình 3 huấn luyện từ đầu (sụp ở bài 8 nhân viên) – giữ lại để so sánh.
# office_full_v10b: cấu hình 3 tinh chỉnh từ office_nocomm_v9b (model dùng trong bản cuối: checkpoint 1,25M).
RUNS = {"office_nocomm_v9b": ("Cấu hình 2: MA-POCA không giao tiếp (v9b, 3M)", "#e8913a"),
        "office_full_v9": ("Cấu hình 3 huấn luyện từ đầu (v9, sụp)", "#9aa3b5"),
        "office_full_v10b": ("Cấu hình 3 tinh chỉnh từ v9b (v10b, +1,5M)", "#3f7fd8")}
TAGS = [("Environment/Group Cumulative Reward", "Phần thưởng nhóm / episode (1 ngày)"),
        ("Environment/Cumulative Reward", "Phần thưởng cá nhân / episode"),
        ("Policy/Entropy", "Entropy của policy (độ ngẫu nhiên)"),
        ("Environment/Lesson Number/employee_count", "Bài curriculum (số nhân viên)")]


def load(run):
    data = {}
    for f in sorted(glob.glob(os.path.join(ROOT, run, "OfficeWorker", "events.out.tfevents.*"))):
        acc = EventAccumulator(f, size_guidance={"scalars": 0})
        acc.Reload()
        for tag in acc.Tags().get("scalars", []):
            pts = data.setdefault(tag, {})
            for e in acc.Scalars(tag):
                pts[e.step] = e.value          # chạy tiếp (--resume) ghi đè cùng bước
    return {k: sorted(v.items()) for k, v in data.items()}


def smooth(values, k=5):
    out = []
    for i in range(len(values)):
        w = values[max(0, i - k + 1): i + 1]
        out.append(sum(w) / len(w))
    return out


def main():
    runs = {r: load(r) for r in RUNS if os.path.isdir(os.path.join(ROOT, r))}
    if not runs:
        sys.exit(f"Không thấy kết quả huấn luyện trong {ROOT}")
    fig, axes = plt.subplots(2, 2, figsize=(14, 9))
    lines = ["# Quá trình huấn luyện MA-POCA\n", "| Run | Bước cuối | Phần thưởng nhóm đầu → cuối (TB 5 điểm) |", "|---|---|---|"]
    for ax, (tag, title) in zip(axes.flat, TAGS):
        for run, data in runs.items():
            if tag not in data:
                continue
            steps, vals = zip(*data[tag])
            label, color = RUNS[run]
            ax.plot(steps, vals, color=color, alpha=0.25)
            ax.plot(steps, smooth(list(vals)), color=color, label=label)
        ax.set_title(title)
        ax.set_xlabel("Bước huấn luyện")
        ax.grid(alpha=0.3)
        ax.legend(fontsize=9)
    fig.tight_layout()
    fig.savefig(os.path.join(OUT, "training_curves.png"), dpi=120)

    for run, data in runs.items():
        g = data.get(TAGS[0][0], [])
        if not g:
            continue
        vals = [v for _, v in g]
        first, last = sum(vals[:5]) / min(5, len(vals)), sum(vals[-5:]) / min(5, len(vals))
        lines.append(f"| {RUNS[run][0]} | {g[-1][0]:,} | {first:.2f} → {last:.2f} |")
    lines.append("\nLưu ý: số nhân viên và độ khó tăng theo curriculum, nên phần thưởng nhóm giảm khi chuyển bài là bình thường.\n")
    lines.append("![Đồ thị huấn luyện](training_curves.png)\n")
    with open(os.path.join(OUT, "training_summary.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines))
    print("\n".join(lines))


if __name__ == "__main__":
    main()
