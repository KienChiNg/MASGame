# Kết quả thử nghiệm – Văn Phòng Tác Nhân

Dữ liệu: 9 file, 1800 ngày game.

## Chỉ số khách quan (Mục 9.2) – trung bình ± độ lệch chuẩn mỗi ngày

| Chỉ số | 1. FSM + A* | 2. MA-POCA (không giao tiếp) | 3. MA-POCA + blackboard |
|---|---|---|---|
| % ticket đúng hạn ↑ | 39.44 ± 20.84 | 49.52 ± 20.64 | **52.56 ± 23.57** |
| Thời gian chờ TB (giờ) ↓ | **1.49 ± 0.88** | 2.50 ± 0.91 | 2.39 ± 1.05 |
| Độ lệch chuẩn khối lượng việc ↓ | 18.17 ± 4.36 | **16.47 ± 4.63** | 17.00 ± 4.59 |
| Số lần hỗ trợ / ngày ↑ | 0.00 ± 0.00 | 65.48 ± 14.43 | **69.55 ± 15.26** |
| Số lần tranh giành ticket / ngày ↓ | 11.86 ± 4.18 | 10.67 ± 6.20 | **0.01 ± 0.16** |
| Stress trung bình ↓ | **12.04 ± 6.20** | 28.93 ± 9.61 | 31.60 ± 13.76 |
| Thời gian hồi phục sau sự kiện (giờ) ↓ | 1.75 ± 1.59 | 0.98 ± 1.20 | **0.89 ± 1.10** |
| Mức hài lòng của khách ↑ | 0.27 ± 0.22 | 0.31 ± 0.24 | **0.33 ± 0.28** |
| Lỗi khách phát hiện / ngày ↓ | **1.43 ± 1.26** | 1.99 ± 1.46 | 2.16 ± 1.52 |
| % khách được tiếp (Gặp khách) ↑ | 76.50 ± 32.04 | 76.48 ± 32.12 | **88.33 ± 21.91** |

(↑ cao hơn là tốt, ↓ thấp hơn là tốt; in đậm = tốt nhất)


### % đúng hạn theo từng lượt chạy (seed)

| Lượt chạy | 1. FSM + A* | 2. MA-POCA (không giao tiếp) | 3. MA-POCA + blackboard |
|---|---|---|---|
| seed12345 | 54.88 | 61.98 | 67.70 |
| seed2024 | 36.27 | 48.01 | 52.90 |
| seed777 | 27.18 | 38.57 | 37.08 |
![So sánh](metrics_comparison.png)

![Đúng hạn theo ngày](on_time_over_days.png)


## Kiểm định Mann-Whitney U: cấu hình 1 vs 2 (giá trị của học tăng cường đa tác nhân so với FSM)

| Chỉ số | TB cấu hình 1 | TB cấu hình 2 | p-value | Kết luận (α = 0,05) |
|---|---|---|---|---|
| % ticket đúng hạn | 39.44 | 49.52 | 1.6e-15 | có ý nghĩa: cấu hình 2 tốt hơn |
| Thời gian chờ TB (giờ) | 1.49 | 2.50 | 1.23e-73 | có ý nghĩa: cấu hình 1 tốt hơn |
| Độ lệch chuẩn khối lượng việc | 18.17 | 16.47 | 1.45e-10 | có ý nghĩa: cấu hình 2 tốt hơn |
| Số lần hỗ trợ / ngày | 0.00 | 65.48 | 1.64e-225 | có ý nghĩa: cấu hình 2 tốt hơn |
| Số lần tranh giành ticket / ngày | 11.86 | 10.67 | 6.27e-11 | có ý nghĩa: cấu hình 2 tốt hơn |
| Stress trung bình | 12.04 | 28.93 | 1.57e-146 | có ý nghĩa: cấu hình 1 tốt hơn |
| Thời gian hồi phục sau sự kiện (giờ) | 1.75 | 0.98 | 1.48e-17 | có ý nghĩa: cấu hình 2 tốt hơn |
| Mức hài lòng của khách | 0.27 | 0.31 | 0.00098 | có ý nghĩa: cấu hình 2 tốt hơn |
| Lỗi khách phát hiện / ngày | 1.43 | 1.99 | 9.37e-12 | có ý nghĩa: cấu hình 1 tốt hơn |
| % khách được tiếp (Gặp khách) | 76.50 | 76.48 | 0.981 | chưa đủ bằng chứng |

## Kiểm định Mann-Whitney U: cấu hình 2 vs 3 (giá trị riêng của giao tiếp giữa các tác nhân)

| Chỉ số | TB cấu hình 2 | TB cấu hình 3 | p-value | Kết luận (α = 0,05) |
|---|---|---|---|---|
| % ticket đúng hạn | 49.52 | 52.56 | 0.0383 | có ý nghĩa: cấu hình 3 tốt hơn |
| Thời gian chờ TB (giờ) | 2.50 | 2.39 | 0.0277 | có ý nghĩa: cấu hình 3 tốt hơn |
| Độ lệch chuẩn khối lượng việc | 16.47 | 17.00 | 0.0516 | chưa đủ bằng chứng |
| Số lần hỗ trợ / ngày | 65.48 | 69.55 | 7.25e-06 | có ý nghĩa: cấu hình 3 tốt hơn |
| Số lần tranh giành ticket / ngày | 10.67 | 0.01 | 7.25e-225 | có ý nghĩa: cấu hình 3 tốt hơn |
| Stress trung bình | 28.93 | 31.60 | 0.0119 | có ý nghĩa: cấu hình 2 tốt hơn |
| Thời gian hồi phục sau sự kiện (giờ) | 0.98 | 0.89 | 0.54 | chưa đủ bằng chứng |
| Mức hài lòng của khách | 0.31 | 0.33 | 0.786 | chưa đủ bằng chứng |
| Lỗi khách phát hiện / ngày | 1.99 | 2.16 | 0.0485 | có ý nghĩa: cấu hình 2 tốt hơn |
| % khách được tiếp (Gặp khách) | 76.48 | 88.33 | 5.87e-11 | có ý nghĩa: cấu hình 3 tốt hơn |

## Kiểm định Mann-Whitney U: cấu hình 1 vs 3 (MAS đầy đủ so với FSM truyền thống)

| Chỉ số | TB cấu hình 1 | TB cấu hình 3 | p-value | Kết luận (α = 0,05) |
|---|---|---|---|---|
| % ticket đúng hạn | 39.44 | 52.56 | 1.41e-20 | có ý nghĩa: cấu hình 3 tốt hơn |
| Thời gian chờ TB (giờ) | 1.49 | 2.39 | 6.94e-53 | có ý nghĩa: cấu hình 1 tốt hơn |
| Độ lệch chuẩn khối lượng việc | 18.17 | 17.00 | 6.93e-06 | có ý nghĩa: cấu hình 3 tốt hơn |
| Số lần hỗ trợ / ngày | 0.00 | 69.55 | 1.65e-225 | có ý nghĩa: cấu hình 3 tốt hơn |
| Số lần tranh giành ticket / ngày | 11.86 | 0.01 | 7.54e-224 | có ý nghĩa: cấu hình 3 tốt hơn |
| Stress trung bình | 12.04 | 31.60 | 6.45e-138 | có ý nghĩa: cấu hình 1 tốt hơn |
| Thời gian hồi phục sau sự kiện (giờ) | 1.75 | 0.89 | 4.98e-21 | có ý nghĩa: cấu hình 3 tốt hơn |
| Mức hài lòng của khách | 0.27 | 0.33 | 0.00198 | có ý nghĩa: cấu hình 3 tốt hơn |
| Lỗi khách phát hiện / ngày | 1.43 | 2.16 | 9.69e-18 | có ý nghĩa: cấu hình 1 tốt hơn |
| % khách được tiếp (Gặp khách) | 76.50 | 88.33 | 4.56e-11 | có ý nghĩa: cấu hình 3 tốt hơn |

## Hiệu năng (Mục 9.3)

| Cấu hình | Agent | FPS | ms/khung hình | Số quyết định | ms/quyết định | Policy |
|---|---|---|---|---|---|---|

![Hiệu năng](performance.png)
