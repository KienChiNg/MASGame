# Kết quả thử nghiệm – Văn Phòng Tác Nhân

Dữ liệu: 9 file, 1800 ngày game.

## Chỉ số khách quan (Mục 9.2) – trung bình ± độ lệch chuẩn mỗi ngày

| Chỉ số | 1. FSM + A* | 2. MA-POCA (không giao tiếp) | 3. MA-POCA + blackboard |
|---|---|---|---|
| % ticket đúng hạn ↑ | 36.36 ± 21.07 | 47.79 ± 21.84 | **51.68 ± 23.72** |
| Thời gian chờ TB (giờ) ↓ | **1.62 ± 0.94** | 2.54 ± 1.02 | 2.39 ± 1.07 |
| Độ lệch chuẩn khối lượng việc ↓ | 18.20 ± 4.87 | **16.41 ± 4.84** | 17.12 ± 4.91 |
| Số lần hỗ trợ / ngày ↑ | 0.00 ± 0.00 | 63.70 ± 16.50 | **67.78 ± 17.83** |
| Số lần tranh giành ticket / ngày ↓ | 11.86 ± 4.27 | 10.48 ± 6.19 | **0.00 ± 0.00** |
| Stress trung bình ↓ | **12.97 ± 6.67** | 28.52 ± 9.93 | 29.47 ± 11.71 |
| Thời gian hồi phục sau sự kiện (giờ) ↓ | 1.97 ± 1.62 | 0.87 ± 1.20 | **0.87 ± 1.13** |
| Mức hài lòng của khách ↑ | 0.25 ± 0.21 | 0.30 ± 0.25 | **0.33 ± 0.27** |
| Lỗi khách phát hiện / ngày ↓ | **1.36 ± 1.18** | 1.97 ± 1.42 | 2.03 ± 1.51 |
| % khách được tiếp (Gặp khách) ↑ | 73.89 ± 34.00 | 77.60 ± 31.87 | **87.78 ± 24.09** |

(↑ cao hơn là tốt, ↓ thấp hơn là tốt; in đậm = tốt nhất)


### % đúng hạn theo từng lượt chạy (seed)

| Lượt chạy | 1. FSM + A* | 2. MA-POCA (không giao tiếp) | 3. MA-POCA + blackboard |
|---|---|---|---|
| seed12345 | 51.73 | 60.28 | 66.11 |
| seed2024 | 32.68 | 46.59 | 49.24 |
| seed777 | 24.65 | 36.50 | 39.70 |
![So sánh](metrics_comparison.png)

![Đúng hạn theo ngày](on_time_over_days.png)


## Kiểm định Mann-Whitney U: cấu hình 1 vs 2 (giá trị của học tăng cường đa tác nhân so với FSM)

| Chỉ số | TB cấu hình 1 | TB cấu hình 2 | p-value | Kết luận (α = 0,05) |
|---|---|---|---|---|
| % ticket đúng hạn | 36.36 | 47.79 | 2.12e-18 | có ý nghĩa: cấu hình 2 tốt hơn |
| Thời gian chờ TB (giờ) | 1.62 | 2.54 | 3.28e-54 | có ý nghĩa: cấu hình 1 tốt hơn |
| Độ lệch chuẩn khối lượng việc | 18.20 | 16.41 | 1.97e-09 | có ý nghĩa: cấu hình 2 tốt hơn |
| Số lần hỗ trợ / ngày | 0.00 | 63.70 | 1.65e-225 | có ý nghĩa: cấu hình 2 tốt hơn |
| Số lần tranh giành ticket / ngày | 11.86 | 10.48 | 1.6e-12 | có ý nghĩa: cấu hình 2 tốt hơn |
| Stress trung bình | 12.97 | 28.52 | 6.23e-127 | có ý nghĩa: cấu hình 1 tốt hơn |
| Thời gian hồi phục sau sự kiện (giờ) | 1.97 | 0.87 | 8.79e-32 | có ý nghĩa: cấu hình 2 tốt hơn |
| Mức hài lòng của khách | 0.25 | 0.30 | 0.000141 | có ý nghĩa: cấu hình 2 tốt hơn |
| Lỗi khách phát hiện / ngày | 1.36 | 1.97 | 4.95e-14 | có ý nghĩa: cấu hình 1 tốt hơn |
| % khách được tiếp (Gặp khách) | 73.89 | 77.60 | 0.0743 | chưa đủ bằng chứng |

## Kiểm định Mann-Whitney U: cấu hình 2 vs 3 (giá trị riêng của giao tiếp giữa các tác nhân)

| Chỉ số | TB cấu hình 2 | TB cấu hình 3 | p-value | Kết luận (α = 0,05) |
|---|---|---|---|---|
| % ticket đúng hạn | 47.79 | 51.68 | 0.0124 | có ý nghĩa: cấu hình 3 tốt hơn |
| Thời gian chờ TB (giờ) | 2.54 | 2.39 | 0.0166 | có ý nghĩa: cấu hình 3 tốt hơn |
| Độ lệch chuẩn khối lượng việc | 16.41 | 17.12 | 0.0227 | có ý nghĩa: cấu hình 2 tốt hơn |
| Số lần hỗ trợ / ngày | 63.70 | 67.78 | 4.83e-05 | có ý nghĩa: cấu hình 3 tốt hơn |
| Số lần tranh giành ticket / ngày | 10.48 | 0.00 | 4.88e-225 | có ý nghĩa: cấu hình 3 tốt hơn |
| Stress trung bình | 28.52 | 29.47 | 0.322 | chưa đủ bằng chứng |
| Thời gian hồi phục sau sự kiện (giờ) | 0.87 | 0.87 | 0.495 | chưa đủ bằng chứng |
| Mức hài lòng của khách | 0.30 | 0.33 | 0.123 | chưa đủ bằng chứng |
| Lỗi khách phát hiện / ngày | 1.97 | 2.03 | 0.536 | chưa đủ bằng chứng |
| % khách được tiếp (Gặp khách) | 77.60 | 87.78 | 7.79e-09 | có ý nghĩa: cấu hình 3 tốt hơn |

## Kiểm định Mann-Whitney U: cấu hình 1 vs 3 (MAS đầy đủ so với FSM truyền thống)

| Chỉ số | TB cấu hình 1 | TB cấu hình 3 | p-value | Kết luận (α = 0,05) |
|---|---|---|---|---|
| % ticket đúng hạn | 36.36 | 51.68 | 6.08e-27 | có ý nghĩa: cấu hình 3 tốt hơn |
| Thời gian chờ TB (giờ) | 1.62 | 2.39 | 4.65e-38 | có ý nghĩa: cấu hình 1 tốt hơn |
| Độ lệch chuẩn khối lượng việc | 18.20 | 17.12 | 0.000178 | có ý nghĩa: cấu hình 3 tốt hơn |
| Số lần hỗ trợ / ngày | 0.00 | 67.78 | 1.66e-225 | có ý nghĩa: cấu hình 3 tốt hơn |
| Số lần tranh giành ticket / ngày | 11.86 | 0.00 | 1.15e-225 | có ý nghĩa: cấu hình 3 tốt hơn |
| Stress trung bình | 12.97 | 29.47 | 5.76e-121 | có ý nghĩa: cấu hình 1 tốt hơn |
| Thời gian hồi phục sau sự kiện (giờ) | 1.97 | 0.87 | 1.14e-30 | có ý nghĩa: cấu hình 3 tốt hơn |
| Mức hài lòng của khách | 0.25 | 0.33 | 1.96e-07 | có ý nghĩa: cấu hình 3 tốt hơn |
| Lỗi khách phát hiện / ngày | 1.36 | 2.03 | 1.8e-15 | có ý nghĩa: cấu hình 1 tốt hơn |
| % khách được tiếp (Gặp khách) | 73.89 | 87.78 | 1.01e-13 | có ý nghĩa: cấu hình 3 tốt hơn |

## Hiệu năng (Mục 9.3)

| Cấu hình | Agent | FPS | ms/khung hình | Số quyết định | ms/quyết định | Policy |
|---|---|---|---|---|---|---|
| 1. FSM + A* | 4 | 940.5 | 1.06 | 13 | 0.0651 | - |
| 1. FSM + A* | 8 | 841.3 | 1.19 | 26 | 0.0149 | - |
| 1. FSM + A* | 16 | 654.7 | 1.53 | 52 | 0.0116 | - |
| 1. FSM + A* | 32 | 482.9 | 2.07 | 104 | 0.0099 | - |
| 3. MA-POCA + blackboard | 4 | 918.6 | 1.09 | 5 | 2.0822 | onnx |
| 3. MA-POCA + blackboard | 8 | 829.4 | 1.21 | 9 | 1.2565 | onnx |
| 3. MA-POCA + blackboard | 16 | 653.2 | 1.53 | 19 | 0.8121 | onnx |
| 3. MA-POCA + blackboard | 32 | 467.9 | 2.14 | 42 | 0.6041 | onnx |

![Hiệu năng](performance.png)
