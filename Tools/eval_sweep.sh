#!/usr/bin/env bash
# Chạy thử nghiệm headless ngắn cho từng bản build trong Builds/Sweep/<tên> rồi tổng hợp % đúng hạn.
# Dùng: Tools/eval_sweep.sh <config 2|3> <số ngày> <seed> <tên1> [tên2 ...]
# Các bản chạy song song (mỗi bản 1 tiến trình Unity headless).
set -u
cd "$(dirname "$0")/.."
cfg=$1; days=$2; seed=$3; shift 3
pids=()
for name in "$@"; do
  exe="Builds/Sweep/$name/MASGame.exe"
  [ -f "$exe" ] || { echo "thiếu $exe"; continue; }
  rm -f "Builds/Sweep/$name/Experiments/"results_${cfg}_*_s${seed}.csv
  "$exe" -batchmode -nographics -experiment -config "$cfg" -days "$days" -timescale 30 -seed "$seed" -label "s${seed}" \
    -logFile "Builds/Sweep/$name/eval_s${seed}.log" > /dev/null 2>&1 &
  pids+=($!)
done
for p in "${pids[@]}"; do wait "$p"; done
PYTHONIOENCODING=utf-8 .venv/Scripts/python - "$cfg" "$seed" "$@" <<'PY'
import glob, sys
import pandas as pd
cfg, seed, names = sys.argv[1], sys.argv[2], sys.argv[3:]
for n in names:
    fs = glob.glob(f"Builds/Sweep/{n}/Experiments/results_{cfg}_*_s{seed}.csv")
    if not fs:
        print(f"{n:28s} (không có kết quả)"); continue
    d = pd.read_csv(fs[0])
    srv = (d.clients_served.sum() / max(1, d.clients.sum()) * 100) if "clients" in d else float("nan")
    print(f"{n:28s} ngày={len(d):3d}  đúng hạn={d.on_time_pct.mean():6.2f}%  "
          f"trễ/ngày={d.overdue.mean():5.2f}  khách được tiếp={srv:5.1f}%  hỗ trợ={d.help_joins.mean():5.1f}  tranh={d.conflicts.mean():5.1f}")
PY
