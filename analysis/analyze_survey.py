"""
Phân tích khảo sát người chơi mù (Mục 9.4): mỗi người chơi cả cấu hình 1 (FSM) và 3 (MAS),
trả lời 5 câu Likert 1–5. Kiểm định Wilcoxon signed-rank cho dữ liệu ghép cặp.

Đầu vào : Experiments/survey.csv (do game ghi)
Chạy    : .venv\\Scripts\\python analysis/analyze_survey.py [Experiments/survey.csv]
"""
import os
import sys

import pandas as pd
from scipy import stats

PATH = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "Experiments", "survey.csv")
QUESTIONS = {
    "q1_realistic": "Nhân viên chân thực / có hồn",
    "q2_lively": "Văn phòng sống động",
    "q3_unpredictable": "Hành vi khó đoán (tích cực)",
    "q4_fun": "Trò chơi thú vị",
    "q5_coordination": "Cảm nhận nhân viên phối hợp",
}


def main():
    if not os.path.exists(PATH):
        sys.exit(f"Chưa có {PATH}. Hãy cho người chơi thử chế độ 'Khảo sát mù' trong menu.")
    df = pd.read_csv(PATH)
    fsm = df[df.config == 1].set_index("participant")
    mas = df[df.config == 3].set_index("participant")
    pairs = fsm.index.intersection(mas.index)
    print(f"Số người tham gia đủ 2 phiên: {len(pairs)} (khuyến nghị 15–20)\n")
    if len(pairs) == 0:
        return

    lines = ["| Câu hỏi | FSM (TB) | MAS (TB) | Chênh lệch | Wilcoxon W | p-value | Kết luận |", "|---|---|---|---|---|---|---|"]
    for col, label in QUESTIONS.items():
        a = fsm.loc[pairs, col].astype(float)
        b = mas.loc[pairs, col].astype(float)
        diff = b - a
        if len(pairs) >= 2 and (diff != 0).any():
            res = stats.wilcoxon(b, a, zero_method="wilcox", alternative="two-sided")
            w, p = res.statistic, res.pvalue
        else:
            w, p = float("nan"), float("nan")
        verdict = "–" if pd.isna(p) else ("MAS khác FSM có ý nghĩa" if p < 0.05 else "chưa đủ bằng chứng")
        lines.append(f"| {label} | {a.mean():.2f} | {b.mean():.2f} | {diff.mean():+.2f} | {w:.1f} | {p:.4g} | {verdict} |")

    order_effect = df.groupby("session")[list(QUESTIONS)].mean().round(2)
    text = "\n".join(lines) + "\n\nTrung bình theo phiên (kiểm tra hiệu ứng thứ tự):\n" + order_effect.to_string()
    print(text)
    out = os.path.join(os.path.dirname(PATH), "report")
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, "survey_summary.md"), "w", encoding="utf-8") as f:
        f.write("# Khảo sát người chơi (Mục 9.4)\n\n" + text + "\n")


if __name__ == "__main__":
    main()
