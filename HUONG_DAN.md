# Hướng dẫn: Văn Phòng Tác Nhân (Agent Office)

Game minh họa cho đề án *Nghiên cứu về Multi-Agent System và ứng dụng trong phát triển game*.
Kịch bản đầy đủ: [KICH_BAN_GAME.md](KICH_BAN_GAME.md).

## 1. Chơi

- **Bản build:** `Builds/Final/MASGame.exe`
- **Bản web:** menu Unity `MASGame > Build Web` tạo `Builds/Web`; đưa nội dung thư mục này lên nhánh `gh-pages` của repo `KienChiNg/MASGame`
- **Trong Unity:** mở `Assets/Scenes/MainMenu.unity` rồi bấm Play.

| Menu | Nội dung |
|---|---|
| Ngày đầu có hướng dẫn từng bước | Ngày 1 vừa chơi vừa học: 14 bước làm thật (game dừng chờ bạn bấm đúng chỗ), rồi tự chơi tới hết ngày với mục tiêu và gợi ý. Tự bật ở lần chơi đơn đầu tiên |
| MAS đầy đủ | Nhân viên dùng policy MA-POCA + A\* + blackboard (cấu hình 3) |
| MA-POCA không giao tiếp | Cấu hình 2: agent không thấy ai đã nhận ticket, ai cần hỗ trợ |
| FSM truyền thống | Cấu hình 1 (baseline) |
| 2 người chơi (đang tạm ẩn) | Hai phòng ban Xanh / Cam, chung một hàng đợi ticket |
| *Các mục dưới đây đang ẩn* | Chạy `Builds\Final\MASGame.exe -research` để menu hiện mục Nghiên cứu |
| Khảo sát mù | Chơi 2 phiên A/B (FSM và MAS, thứ tự ngẫu nhiên), mỗi phiên 1 ngày (5 phút), rồi chấm điểm Likert |
| Thử nghiệm tự động | Chạy 3 cấu hình × 50 ngày game ở tốc độ ×30, ghi CSV |
| Đo hiệu năng | FPS và ms/quyết định với 4 / 8 / 16 / 32 agent |

Văn phòng có **8 nhân viên** và **4 loại việc**: Code, Design, Test (đợi Code xong) và **Gặp khách**: khách tới Sảnh, một nhân viên ra đón rồi họp ở Phòng họp. Khách chỉ chờ khoảng 2–3 giờ, quá hạn là bỏ về; khách trả gấp đôi tiền.

**Trưởng nhóm không ra lệnh trực tiếp.** Người chơi chỉ tạo điều kiện cho nhân viên:

- Bấm vào ticket trong **Bảng Kanban** để đổi ưu tiên (Thấp → Thường → Gấp).
- **Khen** một nhân viên: tăng tâm trạng, nhưng đối thủ của người đó sẽ ghen.
- **Gọi họp:** mọi người về phòng họp 0,4 giờ, sau đó làm nhanh hơn 50% tới hết ngày. Mỗi ngày họp 1 lần, nên gọi ngay buổi sáng.
- **Làm thêm giờ** (tới 20:00, stress tăng) hoặc **Về sớm** (17:00, hôm sau hồi sức tốt hơn).
- **Mua đồ:** máy cà phê ($2500, hồi năng lượng nhanh hơn 30%), sofa ($2000, nghỉ ở đó giảm stress nhanh hơn 30%), máy arcade ($3000, giảm stress và nhu cầu giao lưu nhanh hơn 30%). Tiền kiếm được từ ticket hoàn thành.
- **Tốc độ:** `||` / 1x / 2x / 4x, hoặc phím Space để tạm dừng.
- **Chọn nhân viên:** bấm thẻ bên phải hoặc bấm nhân vật trên bản đồ (mũi tên vàng). Thẻ chuyển đỏ khi stress > 70.

Một tuần có 5 ngày, mỗi ngày khoảng 5 phút. Cuối tuần, khách hàng chấm từ 1 đến 3 sao, hoặc rút hợp đồng. Điểm tuần = việc đúng hạn / (đúng hạn + trễ + lỗi khách phát hiện); mốc 50% ★, 65% ★★, 80% ★★★.

**Khối lượng việc:** ngày 1 nhẹ, 2 vừa, 3 bận, 4 vừa, 5 cao điểm. Từ 16:00 mục Điều hành báo mức của ngày mai.

**Cách chơi hiệu quả** (đo trên 32 tuần mỗi cách): gọi họp ngay 9:00 mỗi sáng: khoảng 71% đúng hạn, so với 58% khi không làm gì. Thêm làm thêm giờ vào ngày bận và cao điểm: 74%; làm thêm mỗi ngày: 77%. Ngoài ra: khách tới thì đặt GẤP, việc đã trễ thì hạ Thấp, khen người căng thẳng, mua đồ khi đủ tiền.

**2 người chơi** (đang tạm ẩn khỏi menu, bật lại bằng `ShowTwoPlayer` trong `MainMenu.cs`): người chơi 1 dùng phím Q / W / E, người chơi 2 dùng I / O / P (họp phòng / khen người mệt nhất / cho mượn nhân viên).

**Bản đồ và giao diện:**

| Thao tác | Tác dụng |
|---|---|
| Lăn chuột, phím + và − | Phóng to, thu nhỏ tại con trỏ |
| Kéo chuột, phím mũi tên | Di chuyển bản đồ |
| Nút khung vuông, phím 0 | Về toàn cảnh |
| Bấm nhân viên (bản đồ hoặc danh sách) | Mở ngăn chi tiết: chỉ số, kỹ năng, tính cách, quan hệ, việc đang làm, câu vừa nói |
| Nút Theo dõi, phím F, bấm đúp nhân viên | Camera đi theo người đó |
| Nút đồng hồ / mặt trời / mặt trăng | Ánh sáng theo giờ game, luôn ngày, luôn đêm |
| Ô tìm kiếm (phím /), nút Code / Design / Test / Khách | Lọc nhân viên và việc |
| Space | Tạm dừng, chạy tiếp |

## 2. Huấn luyện MA-POCA (Mục 6.4)

```powershell
.venv\Scripts\activate
# Giai đoạn 1: huấn luyện từ đầu với curriculum (3M bước)
mlagents-learn ML/config/poca_nocomm.yaml --run-id=office_nocomm_v9b --seed=2 --base-port=5105   # cấu hình 2
mlagents-learn ML/config/poca_full.yaml   --run-id=office_full_v9    --seed=1 --base-port=5005   # cấu hình 3 (dễ sụp, xem Mục 6.5)
# Giai đoạn 2: tinh chỉnh 1,5M bước ở bài khó nhất, khởi tạo từ policy cấu hình 2
mlagents-learn ML/config/poca_full_ft.yaml   --run-id=office_full_v10b   --seed=2 --base-port=5205 --initialize-from=office_nocomm_v9b
mlagents-learn ML/config/poca_nocomm_ft.yaml --run-id=office_nocomm_v10b --seed=2 --base-port=5305 --initialize-from=office_nocomm_v9b   # đối chứng
# Có thể chạy song song thêm seed khác (--seed=2, cổng khác) rồi chọn bản tốt nhất.
tensorboard --logdir ML/results                                    # xem đồ thị reward
```

- Mỗi lượt huấn luyện chạy bản build riêng `Builds/Train/MASGame.exe` (tham số `-train -offices 8`) với 8 văn phòng song song, time scale 20, curriculum 4 bài (2 → 4 → 6 → 8 nhân viên). Tính cách, kỹ năng và đồ đạc mua thêm được ngẫu nhiên hoá mỗi episode (1 ngày làm việc).
- Bản build huấn luyện tách khỏi `Builds/Final`, để việc build lại cho huấn luyện không ghi đè bản đang chạy thử nghiệm.
- **Chọn model theo hiệu quả thật trong game, không theo phần thưởng huấn luyện:** `MASGame.EditorTools.ModelSweep.BuildVariant(onnx, full, tên)` build riêng một bản cho mỗi checkpoint vào `Builds/Sweep/<tên>`; chạy thử mỗi bản khoảng 10 ngày (`-experiment -config 3 -days 10`) rồi chọn bản có % đúng hạn cao nhất.
- File cấu hình `.yaml` phải là ASCII (không dấu): `mlagents-learn` đọc bằng bảng mã mặc định của Windows. Phần thưởng huấn luyện và hiệu quả thực tế có thể lệch nhau (xem Mục 6.5 trong kịch bản).
- Model hiện tại: cấu hình 2 lấy `office_nocomm_v9b` (3M bước); cấu hình 3 lấy `office_full_v10b`, checkpoint 1,25M (tinh chỉnh từ `office_nocomm_v9b`). Chọn bằng `Tools/eval_sweep.sh <config> 20 <seed> <tên các bản>` với 2 seed.
- Sau khi train xong, chép file `ML/results/<run-id>/OfficeWorker.onnx` vào `Assets/ML/Models/OfficeWorker_full.onnx` (hoặc `_nocomm.onnx`), rồi chọn menu **MASGame > Assign Trained Models**.
- Nếu chưa có model, game tự dùng heuristic (luật có dùng blackboard) để vẫn chơi được.

## 3. Thử nghiệm và đánh giá (Mục 9)

```powershell
# Chỉ số khách quan: mỗi cấu hình 200 ngày game. Cùng seed thì cùng chuỗi ticket và sự kiện.
# Chạy song song cả 9 lượt (3 cấu hình × 3 seed) để tận dụng CPU nhiều nhân (khoảng 35 phút trên i5-12400F).
Builds\Final\MASGame.exe -batchmode -nographics -experiment -config 1 -days 200 -timescale 30 -seed 12345 -label seed12345
Builds\Final\MASGame.exe -batchmode -nographics -experiment -config 2 -days 200 -timescale 30 -seed 12345 -label seed12345
Builds\Final\MASGame.exe -batchmode -nographics -experiment -config 3 -days 200 -timescale 30 -seed 12345 -label seed12345
#   ... và lặp lại với -seed 777 -label seed777, -seed 2024 -label seed2024

# Hiệu năng (cần đồ hoạ, không dùng -nographics; chạy khi máy RẢNH để số liệu FPS chính xác)
Builds\Final\MASGame.exe -benchmark

# Phân tích
.venv\Scripts\python analysis/analyze_results.py Builds/Final/Experiments
.venv\Scripts\python analysis/plot_training.py
.venv\Scripts\python analysis/analyze_survey.py  Builds/Final/Experiments/survey.csv
```

Kết quả nằm trong thư mục `Experiments/` cạnh file .exe (hoặc ở gốc project khi chạy trong Editor):

- `results_<cấu hình>.csv`: một dòng cho mỗi ngày game, gồm các chỉ số của Mục 9.2.
- `performance.csv`: FPS và ms/quyết định (Mục 9.3).
- `survey.csv`: câu trả lời Likert (Mục 9.4).
- `report/summary.md` và các biểu đồ `.png`, do script phân tích tạo ra.

## 4. Cấu trúc mã nguồn

| Thư mục | Nội dung |
|---|---|
| `Assets/Scripts/Core` | Ticket, KanbanBoard (blackboard), GameClock, TicketSpawner, GameSettings, GameBootstrap, TrainingArea |
| `Assets/Scripts/Office` | OfficeEnvironment (môi trường MAS, phần thưởng nhóm, hiệu ứng xã hội, hành động người chơi), OfficeGrid, OfficeLayout, InteractionPoint, RandomEvents, MetricsRecorder, PurchasableSlot |
| `Assets/Scripts/Navigation` | GridPathfinder (A\*) |
| `Assets/Scripts/Agent` | Employee (chỉ số, tính cách), EmployeeController (8 hành động cấp cao), FsmBrain (cấu hình 1), EmployeeAgent (ML-Agents, cấu hình 2/3), EmployeeMotor, MLStepper |
| `Assets/Scripts/Visual`, `UI` | Animation, thứ tự vẽ, icon, Kanban, ánh sáng theo giờ, HUD, menu, khảo sát |
| `Assets/Scripts/Editor` | Import art, dựng toàn bộ prefab và scene (**MASGame > Build All**) |
| `ML/config` | Cấu hình huấn luyện MA-POCA và curriculum |
| `analysis` | Script phân tích Python |

## 5. Nguồn hình ảnh

Pixel-art của dự án Habblaud (Márcio Junior, giấy phép MIT), xem `Assets/Art/Habblaud/LICENSE.txt`.
