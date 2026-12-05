"""
Phân tích kết quả thử nghiệm tự động (Mục 9.2) và hiệu năng (Mục 9.3) của "Văn Phòng Tác Nhân".

Đầu vào : Experiments/results_*.csv (một dòng = một ngày game), Experiments/performance.csv
Đầu ra  : Experiments/report/summary.md, summary.csv và các biểu đồ PNG

Chạy:   .venv\\Scripts\\python analysis/analyze_results.py [thư_mục_Experiments]
"""
import glob
import os
import sys

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
import pandas as pd  # noqa: E402
from scipy import stats  # noqa: E402

# Có thể truyền nhiều thư mục (ví dụ 2 seed chạy song song): mọi results_*.csv được gộp lại.
ROOTS = sys.argv[1:] or [os.path.join(os.path.dirname(__file__), "..", "Experiments")]
ROOT = ROOTS[0]
OUT = os.path.join(os.path.dirname(__file__), "..", "Experiments", "report")
os.makedirs(OUT, exist_ok=True)

NAMES = {1: "1. FSM + A*", 2: "2. MA-POCA (không giao tiếp)", 3: "3. MA-POCA + blackboard"}
COLORS = {1: "#8a8f9c", 2: "#e8913a", 3: "#3f7fd8"}

# Chỉ số của Mục 9.2: (cột, tên hiển thị, cao hơn là tốt?)
METRICS = [
    ("on_time_pct", "% ticket đúng hạn", True),
    ("avg_wait_h", "Thời gian chờ TB (giờ)", False),
    ("workload_std", "Độ lệch chuẩn khối lượng việc", False),
    ("help_joins", "Số lần hỗ trợ / ngày", True),
    ("conflicts", "Số lần tranh giành ticket / ngày", False),
    ("avg_stress", "Stress trung bình", False),
    ("avg_recovery_h", "Thời gian hồi phục sau sự kiện (giờ)", False),
    ("satisfaction", "Mức hài lòng của khách", True),
    ("bugs", "Lỗi khách phát hiện / ngày", False),
    ("client_served_pct", "% khách được tiếp (Gặp khách)", True),
]


def load_results():
    files = sorted(f for r in ROOTS for f in glob.glob(os.path.join(r, "results_*.csv")))
    if not files:
        sys.exit(f"Không tìm thấy results_*.csv trong {ROOTS}")
    frames = []
    for f in files:
        df = pd.read_csv(f)
        if df.empty:
            continue
        df["file"] = os.path.basename(f)
        frames.append(df)
    data = pd.concat(frames, ignore_index=True)
    # Ngày có sự kiện mới có thời gian hồi phục.
    data.loc[data["events"] == 0, "avg_recovery_h"] = float("nan")
    # Loại việc "Gặp khách" (từ phiên bản 8 nhân viên): ngày không có khách thì bỏ trống.
    if "clients" in data.columns:
        data["client_served_pct"] = data["clients_served"] / data["clients"].where(data["clients"] > 0) * 100
    else:
        data["client_served_pct"] = float("nan")
    return data


def summarize(data):
    rows = []
    for cfg, g in data.groupby("config"):
        row = {"config": cfg, "name": NAMES.get(cfg, str(cfg)), "days": len(g)}
        for col, _, _ in METRICS:
            row[col + "_mean"] = g[col].mean()
            row[col + "_std"] = g[col].std()
        rows.append(row)
    return pd.DataFrame(rows).sort_values("config")


def significance(data, a, b):
    """Mann-Whitney U (hai phía) giữa cấu hình a và b; kèm trung bình và bên nào tốt hơn."""
    out = []
    for col, label, higher in METRICS:
        x = data.loc[data.config == a, col].dropna()
        y = data.loc[data.config == b, col].dropna()
        if len(x) < 3 or len(y) < 3:
            out.append((label, float("nan"), float("nan"), float("nan"), "–"))
            continue
        try:
            p = stats.mannwhitneyu(x, y, alternative="two-sided").pvalue
        except ValueError:
            p = float("nan")
        better = b if (y.mean() > x.mean()) == higher else a
        out.append((label, x.mean(), y.mean(), p, f"cấu hình {better} tốt hơn"))
    return out


def charts(data, summary):
    cfgs = list(summary["config"])
    labels = [NAMES.get(c, str(c)) for c in cfgs]
    colors = [COLORS.get(c, "#999") for c in cfgs]

    fig, axes = plt.subplots(4, 3, figsize=(15, 15))
    for ax, (col, label, _) in zip(axes.flat, METRICS):
        means = summary[col + "_mean"].values
        stds = summary[col + "_std"].fillna(0).values
        ax.bar(range(len(cfgs)), means, yerr=stds, color=colors, capsize=4)
        ax.set_xticks(range(len(cfgs)))
        ax.set_xticklabels([str(c) for c in cfgs])
        ax.set_title(label, fontsize=11)
        ax.grid(axis="y", alpha=0.3)
    for ax in list(axes.flat)[len(METRICS):]:
        ax.axis("off")
    fig.suptitle("So sánh 3 cấu hình AI (trung bình ± độ lệch chuẩn theo ngày)", fontsize=14)
    handles = [plt.Rectangle((0, 0), 1, 1, color=c) for c in colors]
    fig.legend(handles, labels, loc="lower center", ncol=3)
    fig.tight_layout(rect=(0, 0.04, 1, 0.97))
    fig.savefig(os.path.join(OUT, "metrics_comparison.png"), dpi=120)
    plt.close(fig)

    # % đúng hạn theo ngày (trung bình trượt 10 ngày)
    fig, ax = plt.subplots(figsize=(11, 5))
    for cfg, g in data.groupby("config"):
        g = g.sort_values("day")
        ax.plot(g["day"], g["on_time_pct"].rolling(10, min_periods=1).mean(), label=NAMES.get(cfg), color=COLORS.get(cfg))
    ax.set_xlabel("Ngày game")
    ax.set_ylabel("% ticket đúng hạn (trung bình trượt 10 ngày)")
    ax.grid(alpha=0.3)
    ax.legend()
    fig.tight_layout()
    fig.savefig(os.path.join(OUT, "on_time_over_days.png"), dpi=120)
    plt.close(fig)


def performance():
    paths = [os.path.join(r, "performance.csv") for r in ROOTS if os.path.exists(os.path.join(r, "performance.csv"))]
    if not paths:
        return ""
    path = paths[0]
    perf = pd.read_csv(path)
    fig, ax = plt.subplots(1, 2, figsize=(12, 4.5))
    for cfg, g in perf.groupby("config"):
        ax[0].plot(g["agents"], g["avg_fps"], marker="o", label=NAMES.get(cfg), color=COLORS.get(cfg))
        ax[1].plot(g["agents"], g["ms_per_decision"], marker="o", label=NAMES.get(cfg), color=COLORS.get(cfg))
    ax[0].set_title("FPS theo số agent")
    ax[1].set_title("ms / agent / quyết định")
    for a in ax:
        a.set_xlabel("Số agent")
        a.grid(alpha=0.3)
        a.legend()
    fig.tight_layout()
    fig.savefig(os.path.join(OUT, "performance.png"), dpi=120)
    plt.close(fig)
    lines = ["\n## Hiệu năng (Mục 9.3)\n", "| Cấu hình | Agent | FPS | ms/khung hình | Số quyết định | ms/quyết định | Policy |", "|---|---|---|---|---|---|---|"]
    for _, r in perf.iterrows():
        lines.append(f"| {NAMES.get(r.config, r.config)} | {r.agents} | {r.avg_fps:.1f} | {r.avg_frame_ms:.2f} | {r.decisions} | {r.ms_per_decision:.4f} | {r.model} |")
    lines.append("\n![Hiệu năng](performance.png)\n")
    return "\n".join(lines)


def main():
    data = load_results()
    summary = summarize(data)
    summary.to_csv(os.path.join(OUT, "summary.csv"), index=False)
    charts(data, summary)

    md = ["# Kết quả thử nghiệm – Văn Phòng Tác Nhân\n",
          f"Dữ liệu: {data['file'].nunique()} file, {len(data)} ngày game.\n",
          "## Chỉ số khách quan (Mục 9.2) – trung bình ± độ lệch chuẩn mỗi ngày\n"]
    header = "| Chỉ số | " + " | ".join(NAMES.get(c, str(c)) for c in summary.config) + " |"
    md += [header, "|---|" + "---|" * len(summary)]
    for col, label, higher in METRICS:
        vals = summary[col + "_mean"].values
        best = vals.max() if higher else vals.min()
        cells = []
        for _, r in summary.iterrows():
            m, s = r[col + "_mean"], r[col + "_std"]
            txt = f"{m:.2f} ± {s:.2f}" if pd.notna(m) else "–"
            cells.append(f"**{txt}**" if pd.notna(m) and m == best else txt)
        md.append(f"| {label} {'↑' if higher else '↓'} | " + " | ".join(cells) + " |")
    md.append("\n(↑ cao hơn là tốt, ↓ thấp hơn là tốt; in đậm = tốt nhất)\n")

    # Độ nhất quán giữa các lượt chạy (seed) khác nhau.
    if data["run"].nunique() > 1:
        md.append("\n### % đúng hạn theo từng lượt chạy (seed)\n")
        piv = data.pivot_table(index="run", columns="config", values="on_time_pct", aggfunc="mean")
        md.append("| Lượt chạy | " + " | ".join(NAMES.get(c, str(c)) for c in piv.columns) + " |")
        md.append("|---|" + "---|" * len(piv.columns))
        for run, row in piv.iterrows():
            md.append(f"| {run} | " + " | ".join(f"{v:.2f}" for v in row.values) + " |")
    md.append("![So sánh](metrics_comparison.png)\n\n![Đúng hạn theo ngày](on_time_over_days.png)\n")

    for a, b, why in [(1, 2, "giá trị của học tăng cường đa tác nhân so với FSM"),
                      (2, 3, "giá trị riêng của giao tiếp giữa các tác nhân"),
                      (1, 3, "MAS đầy đủ so với FSM truyền thống")]:
        if {a, b} <= set(data.config.unique()):
            md.append(f"\n## Kiểm định Mann-Whitney U: cấu hình {a} vs {b} ({why})\n")
            md.append(f"| Chỉ số | TB cấu hình {a} | TB cấu hình {b} | p-value | Kết luận (α = 0,05) |\n|---|---|---|---|---|")
            for label, ma, mb, p, better in significance(data, a, b):
                verdict = "–" if pd.isna(p) else (f"có ý nghĩa: {better}" if p < 0.05 else "chưa đủ bằng chứng")
                md.append(f"| {label} | {ma:.2f} | {mb:.2f} | {p:.3g} | {verdict} |")

    md.append(performance())
    with open(os.path.join(OUT, "summary.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(md))
    print("\n".join(md))
    print(f"\nĐã ghi báo cáo vào {OUT}")


if __name__ == "__main__":
    main()
