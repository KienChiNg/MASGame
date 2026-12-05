# Kết quả thử nghiệm – Văn Phòng Tác Nhân

Dữ liệu: 9 file, 1800 ngày game.

## Chỉ số khách quan (Mục 9.2) – trung bình ± độ lệch chuẩn mỗi ngày

| Chỉ số | 1. FSM + A* | 2. MA-POCA (không giao tiếp) | 3. MA-POCA + blackboard |
|---|---|---|---|
| % ticket đúng hạn ↑ | 36.32 ± 18.45 | 45.69 ± 18.34 | **49.92 ± 19.94** |
| Thời gian chờ TB (giờ) ↓ | **1.62 ± 0.70** | 2.59 ± 0.82 | 2.42 ± 0.86 |
| Độ lệch chuẩn khối lượng việc ↓ | 18.22 ± 4.30 | **16.35 ± 4.18** | 17.03 ± 4.28 |
| Số lần hỗ trợ / ngày ↑ | 0.00 ± 0.00 | 71.13 ± 13.99 | **75.97 ± 15.84** |
| Số lần tranh giành ticket / ngày ↓ | 12.29 ± 4.11 | 10.12 ± 5.00 | **0.00 ± 0.00** |
| Stress trung bình ↓ | **13.25 ± 5.96** | 30.51 ± 7.50 | 34.03 ± 11.14 |
| Thời gian hồi phục sau sự kiện (giờ) ↓ | 1.82 ± 1.52 | 1.03 ± 1.31 | **0.84 ± 1.00** |
| Mức hài lòng của khách ↑ | 0.22 ± 0.18 | 0.25 ± 0.21 | **0.26 ± 0.23** |
| Lỗi khách phát hiện / ngày ↓ | **1.55 ± 1.28** | 2.25 ± 1.51 | 2.65 ± 1.62 |
| % khách được tiếp (Gặp khách) ↑ | 77.99 ± 29.81 | 76.12 ± 29.94 | **90.32 ± 19.02** |

(↑ cao hơn là tốt, ↓ thấp hơn là tốt; in đậm = tốt nhất)


### % đúng hạn theo từng lượt chạy (seed)

| Lượt chạy | 1. FSM + A* | 2. MA-POCA (không giao tiếp) | 3. MA-POCA + blackboard |
|---|---|---|---|
| seed12345 | 51.66 | 57.89 | 65.72 |
| seed2024 | 32.80 | 45.72 | 48.84 |
| seed777 | 24.49 | 33.46 | 35.22 |
![So sánh](metrics_comparison.png)

![Đúng hạn theo ngày](on_time_over_days.png)


## Kiểm định Mann-Whitney U: cấu hình 1 vs 2 (giá trị của học tăng cường đa tác nhân so với FSM)

| Chỉ số | TB cấu hình 1 | TB cấu hình 2 | p-value | Kết luận (α = 0,05) |
|---|---|---|---|---|
| % ticket đúng hạn | 36.32 | 45.69 | 2.42e-17 | có ý nghĩa: cấu hình 2 tốt hơn |
| Thời gian chờ TB (giờ) | 1.62 | 2.59 | 3.87e-82 | có ý nghĩa: cấu hình 1 tốt hơn |
| Độ lệch chuẩn khối lượng việc | 18.22 | 16.35 | 1.41e-13 | có ý nghĩa: cấu hình 2 tốt hơn |
| Số lần hỗ trợ / ngày | 0.00 | 71.13 | 1.64e-225 | có ý nghĩa: cấu hình 2 tốt hơn |
| Số lần tranh giành ticket / ngày | 12.29 | 10.12 | 1.12e-21 | có ý nghĩa: cấu hình 2 tốt hơn |
| Stress trung bình | 13.25 | 30.51 | 9.49e-168 | có ý nghĩa: cấu hình 1 tốt hơn |
| Thời gian hồi phục sau sự kiện (giờ) | 1.82 | 1.03 | 3.72e-21 | có ý nghĩa: cấu hình 2 tốt hơn |
| Mức hài lòng của khách | 0.22 | 0.25 | 0.114 | chưa đủ bằng chứng |
| Lỗi khách phát hiện / ngày | 1.55 | 2.25 | 2.38e-16 | có ý nghĩa: cấu hình 1 tốt hơn |
| % khách được tiếp (Gặp khách) | 77.99 | 76.12 | 0.182 | chưa đủ bằng chứng |

## Kiểm định Mann-Whitney U: cấu hình 2 vs 3 (giá trị riêng của giao tiếp giữa các tác nhân)

| Chỉ số | TB cấu hình 2 | TB cấu hình 3 | p-value | Kết luận (α = 0,05) |
|---|---|---|---|---|
| % ticket đúng hạn | 45.69 | 49.92 | 0.000385 | có ý nghĩa: cấu hình 3 tốt hơn |
| Thời gian chờ TB (giờ) | 2.59 | 2.42 | 0.000218 | có ý nghĩa: cấu hình 3 tốt hơn |
| Độ lệch chuẩn khối lượng việc | 16.35 | 17.03 | 0.00481 | có ý nghĩa: cấu hình 2 tốt hơn |
| Số lần hỗ trợ / ngày | 71.13 | 75.97 | 9.28e-09 | có ý nghĩa: cấu hình 3 tốt hơn |
| Số lần tranh giành ticket / ngày | 10.12 | 0.00 | 1.15e-225 | có ý nghĩa: cấu hình 3 tốt hơn |
| Stress trung bình | 30.51 | 34.03 | 7.71e-08 | có ý nghĩa: cấu hình 2 tốt hơn |
| Thời gian hồi phục sau sự kiện (giờ) | 1.03 | 0.84 | 0.306 | chưa đủ bằng chứng |
| Mức hài lòng của khách | 0.25 | 0.26 | 0.728 | chưa đủ bằng chứng |
| Lỗi khách phát hiện / ngày | 2.25 | 2.65 | 1.36e-05 | có ý nghĩa: cấu hình 2 tốt hơn |
| % khách được tiếp (Gặp khách) | 76.12 | 90.32 | 2.33e-19 | có ý nghĩa: cấu hình 3 tốt hơn |

## Kiểm định Mann-Whitney U: cấu hình 1 vs 3 (MAS đầy đủ so với FSM truyền thống)

| Chỉ số | TB cấu hình 1 | TB cấu hình 3 | p-value | Kết luận (α = 0,05) |
|---|---|---|---|---|
| % ticket đúng hạn | 36.32 | 49.92 | 1.72e-29 | có ý nghĩa: cấu hình 3 tốt hơn |
| Thời gian chờ TB (giờ) | 1.62 | 2.42 | 5.9e-58 | có ý nghĩa: cấu hình 1 tốt hơn |
| Độ lệch chuẩn khối lượng việc | 18.22 | 17.03 | 4.1e-06 | có ý nghĩa: cấu hình 3 tốt hơn |
| Số lần hỗ trợ / ngày | 0.00 | 75.97 | 1.65e-225 | có ý nghĩa: cấu hình 3 tốt hơn |
| Số lần tranh giành ticket / ngày | 12.29 | 0.00 | 1.15e-225 | có ý nghĩa: cấu hình 3 tốt hơn |
| Stress trung bình | 13.25 | 34.03 | 9.09e-165 | có ý nghĩa: cấu hình 1 tốt hơn |
| Thời gian hồi phục sau sự kiện (giờ) | 1.82 | 0.84 | 1.02e-26 | có ý nghĩa: cấu hình 3 tốt hơn |
| Mức hài lòng của khách | 0.22 | 0.26 | 0.0727 | chưa đủ bằng chứng |
| Lỗi khách phát hiện / ngày | 1.55 | 2.65 | 1.38e-33 | có ý nghĩa: cấu hình 1 tốt hơn |
| % khách được tiếp (Gặp khách) | 77.99 | 90.32 | 3.39e-14 | có ý nghĩa: cấu hình 3 tốt hơn |

## Hiệu năng (Mục 9.3)

| Cấu hình | Agent | FPS | ms/khung hình | Số quyết định | ms/quyết định | Policy |
|---|---|---|---|---|---|---|

![Hiệu năng](performance.png)
