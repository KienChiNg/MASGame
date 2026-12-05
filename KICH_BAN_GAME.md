# KỊCH BẢN GAME: "VĂN PHÒNG TÁC NHÂN" (Agent Office)

> Game minh họa cho đề án: **Nghiên cứu về Multi-Agent System và ứng dụng trong phát triển game**
> Thể loại: Mô phỏng quản lý văn phòng, pixel-art 2D góc nhìn từ trên xuống (top-down)
> Nền tảng: Unity 6 (URP 2D) + Unity ML-Agents

---

## 1. Giới thiệu và nguồn cảm hứng

### 1.1. Nguồn cảm hứng: Habblaud
[Habblaud](https://github.com/marmottajr/habblaud) (giấy phép MIT) là một dashboard mã nguồn mở. Nó vẽ các phiên làm việc của AI agent (Claude Code, Codex) thành **nhân vật pixel-art trong một văn phòng ảo**:

- Mỗi dự án là một **phòng**, mỗi agent là một **nhân vật** hiển thị việc đang làm (gõ phím, chờ người dùng, chờ lệnh, giao kết quả cho agent cha).
- Khi rảnh, nhân vật tham gia **"đời sống xã hội"**: xem TV, chơi bóng bàn, arcade, trò chuyện ở bếp, oẳn tù tì cược xu.
- Mỗi nhân vật có 2–3 **tính cách** (ví dụ Cạnh tranh, Buôn chuyện, Ngủ trưa), có **bạn bè và đối thủ**, có câu cửa miệng. Văn phòng có sảnh, bếp, phòng giải trí, nhà vệ sinh, vườn, đèn sáng/tối theo giờ.

**Hạn chế (cũng là cơ hội nghiên cứu):** Habblaud không phải game. Toàn bộ hành vi xã hội của nhân vật là **kịch bản cứng (scripted)**, chạy trên trình duyệt, không có ra quyết định, không học hỏi, và các nhân vật không thực sự phối hợp với nhau.

### 1.2. Ý tưởng của đề án
"Văn Phòng Tác Nhân" giữ lại **concept văn phòng pixel nơi các tác nhân vừa làm việc vừa giao lưu**, nhưng thay kịch bản cứng bằng một **Multi-Agent System thực sự**:

| | Habblaud | Văn Phòng Tác Nhân |
|---|---|---|
| Mục đích | Dashboard giám sát | Game có mục tiêu, thắng/thua |
| Hành vi nhân vật | Kịch bản cứng | Học tăng cường đa tác nhân (MA-POCA) |
| Phối hợp | Không có | Chia việc, hỗ trợ nhau qua bảng Kanban chung |
| Tính cách | Chỉ để hiển thị | Ảnh hưởng hàm phần thưởng, từ đó ảnh hưởng hành vi |
| Người chơi | Quan sát | Trưởng nhóm, điều hành gián tiếp |

> Đề án mượn **ý tưởng** và **hình ảnh pixel-art** của Habblaud (nhân vật, đồ đạc, sàn, tường, icon, tranh treo tường), dùng theo giấy phép MIT và giữ nguyên thông báo bản quyền (`Assets/Art/Habblaud/LICENSE.txt`). Không dùng tên, logo hay biển hiệu của Habblaud. Toàn bộ code game (gameplay, MAS, A\*, ML-Agents) được viết mới trên Unity.

---

## 2. Đối chiếu với đề cương

### 2.1. Các hướng tiếp cận MAS (mục 2 "Tổng quan" của đề cương)

| Hướng tiếp cận | Thể hiện trong game |
|---|---|
| Hành vi (Behavior-based) | Hành vi cơ bản: ngồi làm việc, đi lấy cà phê, nói chuyện; dùng làm **baseline FSM** |
| Lập kế hoạch (Planning-based) | **A\*/NavMesh** tìm đường đi tối ưu trong văn phòng |
| Học máy (Learning-based) | **MA-POCA**: nhân viên học cách chọn việc, nghỉ, hỗ trợ đồng đội |
| Hợp tác và giao tiếp (Coordination) | **Bảng Kanban chung (blackboard)** và tin nhắn "Tôi nhận ticket X", "Cần hỗ trợ" |
| Mô phỏng xã hội/đám đông (Crowd simulation) | Nhu cầu giao lưu, quan hệ bạn/đối thủ, stress lan truyền, nhóm nghỉ trưa cùng nhau |

### 2.2. Phạm vi nghiên cứu (mục 4 của đề cương)
> "Hệ thống MAS dự kiến bao gồm 1 thuật toán AI kết hợp với 1 giải thuật tuyến tính ứng dụng cho 1 NPC."

- **1 NPC** = 1 **loại** NPC: *Nhân viên*, có nhiều thể hiện (8 nhân viên mỗi văn phòng). MAS cần ít nhất 2 tác nhân, nên mọi nhân viên dùng chung một policy nhưng có trạng thái và tính cách riêng.
- **1 thuật toán AI** = **MA-POCA** (Multi-Agent POsthumous Credit Assignment), thuật toán học tăng cường đa tác nhân hợp tác có sẵn trong Unity ML-Agents. Thuật toán này đúng hướng với tài liệu tham khảo [2], [3] của đề cương (MARL).
- **1 giải thuật tuyến tính/cổ điển** = **A\*** (hoặc NavMesh của Unity, vốn dùng A\* trên lưới đa giác) để di chuyển.

### 2.3. Mục đích nghiên cứu (mục 3 của đề cương)
- *Hiểu cơ chế MAS:* Mô hình tác nhân (cảm biến, trạng thái, hành động, giao tiếp) được hiện thực đầy đủ.
- *Ứng dụng MAS vào game:* Nhân viên NPC tự chủ, là trung tâm gameplay.
- *Đánh giá hiệu quả:* So sánh với FSM truyền thống (Mục 9).

---

## 3. Cốt truyện

Người chơi vào vai **Trưởng nhóm** của "Pixel Studio", một startup phần mềm nhỏ vừa nhận hợp đồng đầu tiên. Trong **một tuần làm việc (5 ngày game, mỗi ngày khoảng 5 phút thực)**, studio phải hoàn thành các **ticket** (yêu cầu công việc) từ khách hàng trước deadline để giữ hợp đồng.

Vấn đề: Trưởng nhóm **không thể ra lệnh trực tiếp** cho từng nhân viên. Mỗi nhân viên có tính cách, sức lực và tâm trạng riêng; họ tự quyết định làm gì, khi nào nghỉ, có giúp đồng nghiệp hay không. Người chơi chỉ có thể **tạo điều kiện**: đặt độ ưu tiên, sắp xếp văn phòng, khen thưởng, xử lý sự cố.

Mỗi ngày kết thúc bằng một **báo cáo cuối ngày** (ticket hoàn thành, trễ hạn, tâm trạng nhóm). Cuối tuần, khách hàng chấm điểm studio từ 1 đến 3 sao theo điểm tuần = đúng hạn / (đúng hạn + trễ + lỗi khách phát hiện): 50% ★, 65% ★★, 80% ★★★, dưới 50% mất hợp đồng.

### Bản đồ văn phòng (khoảng 8 khu vực)
| Khu vực | Chức năng |
|---|---|
| Khu làm việc (2 phòng) | Bàn làm việc, nơi xử lý ticket |
| Phòng họp | Họp nhanh, chia việc, review |
| Bảng Kanban | Vị trí vật lý của blackboard, nơi nhân viên đến "nhận" ticket |
| Bếp | Hồi năng lượng (cà phê, ăn trưa), trò chuyện |
| Phòng giải trí | Bóng bàn, sofa, máy game: giảm stress, tăng giao lưu |
| Nhà vệ sinh | Nhu cầu cơ bản (tùy chọn, tăng tính chân thực) |
| Sảnh | Khách hàng đến và chờ được tiếp (loại việc "Gặp khách") |

Ánh sáng đổi theo giờ: sáng, trưa, chiều, tối (làm thêm giờ làm tăng stress).

---

## 4. Gameplay

### 4.1. Vòng lặp chính
```
Ticket mới xuất hiện ──► Người chơi đặt ưu tiên / bố trí / thưởng
        ▲                              │
        │                              ▼
Báo cáo & điểm ◄── Nhân viên (MAS) tự nhận việc, làm, nghỉ, hỗ trợ nhau
```

### 4.2. Ticket
- **Loại:** Code, Design, Test (mỗi loại cần kỹ năng tương ứng) và **Gặp khách**.
- **Gặp khách:** khách đến Sảnh (nhân vật mặc vest) và chờ; một nhân viên nhận việc, ra Sảnh đón rồi họp với khách ở Phòng họp. Người nhận đi thẳng ra Sảnh, không cần ghé bảng Kanban. Hạn 2,6–3,6 giờ (đã tính đường đi Sảnh → Phòng họp khoảng 0,8 giờ): quá hạn là khách bỏ về ngay. Không dùng kỹ năng chuyên môn (ai cũng làm được), người Hướng ngoại làm nhanh hơn 1,5 lần; không sinh lỗi, không cần review; trả gấp đôi tiền. Khách lớn (20%) có khối lượng gấp 3, một người tiếp một mình sẽ không kịp. Khách chiếm khoảng 17% số lượt sinh việc, tính vào tổng điểm của ngày, không đến sau 15:00.
- **Độ khó:** 1–3, quyết định khối lượng công việc: điểm công việc = độ khó × 10 (việc LỚN × 3).
- **Khối lượng theo ngày:** mỗi ngày có tổng điểm định sẵn; loại việc, độ khó và giờ ra vẫn ngẫu nhiên. Với 8 nhân viên:

  | Ngày | 1 | 2 | 3 | 4 | 5 |
  |---|---|---|---|---|---|
  | Mức | Nhẹ | Vừa | Bận | Vừa | Cao điểm |
  | Tổng điểm | 260 | 380 | 470 | 380 | 550 |

  Việc LỚN chiếm tối đa 35% điểm mỗi ngày. Việc cuối ra trước 16:45, khách tới trước 15:00. Trước đây khối lượng mỗi ngày hoàn toàn ngẫu nhiên (khoảng 230–540 điểm) và ngày 1 lại nặng nhất. Thử nghiệm dài lặp lại kế hoạch mỗi 5 ngày; huấn luyện lấy mức ngẫu nhiên.
- **Dự báo:** từ 16:00 game báo mức của ngày mai (mục Điều hành, thông báo, báo cáo cuối ngày).
- **Deadline:** tính bằng giờ làm việc trong game. Thời gian ngoài giờ (qua đêm) không bị trừ vào hạn của ticket dở dang.
- **Huỷ ticket:** cuối ngày, khách huỷ các ticket đã trễ hạn. Chúng vẫn được tính là trễ, nhưng không chất đống sang hôm sau.
- **Phụ thuộc:** một số ticket Test chỉ mở khi ticket Code tương ứng xong, tạo nhu cầu phối hợp.
- **Ticket lớn:** khối lượng lớn, cần ≥ 2 người cùng làm mới kịp hạn.

### 4.3. Hành động của người chơi
| Hành động | Tác dụng |
|---|---|
| Đặt ưu tiên ticket (Thấp/Thường/Gấp) | Tăng phần thưởng cho ticket đó trong quan sát của agent |
| Mua đồ: máy cà phê ($2500), sofa ($2000), máy arcade ($3000) | Cà phê: hồi năng lượng nhanh hơn 30%. Sofa: nghỉ ở đó giảm stress nhanh hơn 30%. Arcade: giảm stress và nhu cầu giao lưu nhanh hơn 30%. Nhân viên chọn món mới trước nếu còn trống |
| Khen thưởng một nhân viên | Tăng tâm trạng, nhưng có thể làm đối thủ của người đó ghen |
| Gọi họp (1 lần/ngày, theo phòng ban) | Cả đội mất khoảng 1 giờ làm, đổi lại làm nhanh hơn 50% tới hết ngày |
| Cho về sớm / yêu cầu làm thêm | Đánh đổi năng suất và stress |

### 4.3a. Giao diện và hướng dẫn chơi
- **Ngày đầu có hướng dẫn** tự bật ở lượt chơi đơn đầu tiên, mở lại bằng nút đầu tiên trong menu. Gồm hai phần:
  - *Từng bước (14 bước):* mỗi bước giao một thao tác thật: chọn nhân viên, đặt GẤP, khen, gọi họp, đổi tốc độ, đón khách (bước mua đồ chỉ giới thiệu vì lúc đó chưa đủ tiền). Mũi tên chỉ chỗ cần bấm, phần còn lại của màn hình bị làm tối, đồng hồ game dừng tới khi làm xong, rồi thẻ giải thích điều vừa xảy ra. Xen kẽ là các bước quan sát: game chạy, thanh dưới bản đồ nói đang chờ điều gì, quá lâu thì cho đi tiếp.
  - *Tự chơi tới hết ngày 1:* thanh mục tiêu (3 việc đúng hạn, tiếp 1 khách, khen 2 lần) và một gợi ý theo tình hình thật (khách đang chờ, việc sắp trễ chưa ai nhận, người căng thẳng). Báo cáo cuối ngày chấm mục tiêu và giải thích mốc sao.
  - Trong phần từng bước không sinh việc ngẫu nhiên; cả ngày 1 không có sự kiện bất ngờ. Phím Enter = nút chính, Esc = bỏ qua.
- **Bố cục** theo giao diện Habblaud (MIT): thanh trên (giờ, các con số, hai thẻ chỉ số tuần và đội, tốc độ, phóng to / thu nhỏ, ngày đêm), cột bên trái (tìm kiếm, lọc, bảng việc, nhân viên), nhật ký hoạt động và bảng điều hành ở dưới, ngăn chi tiết nhân viên bên phải.
- **Bảng việc:** chip chữ cái và màu theo loại (C, D, T, K), nền tiến độ, hạn chót cam khi còn dưới 1 giờ và đỏ khi trễ; Test đang chờ Code hiện mờ ngay dưới Code ("chờ #x", "→ mở khóa #y").
- **Ngăn chi tiết nhân viên:** chân dung, trạng thái, Theo dõi, Vào giữa, Khen, việc hiện tại, chỉ số, kỹ năng, tính cách, bạn thân, đối thủ, những câu vừa nói.
- **Trên bản đồ:** biển tên phòng kèm số người, nhãn tên có chấm trạng thái, bong bóng thoại và hoạt động. Bong bóng tự tránh nhau; ở toàn cảnh mỗi phòng chỉ hiện chữ của một bong bóng, còn lại thu thành icon.
- **Không gian:** cỏ, cây, phố có xe chạy, đèn đường, sân ngồi; cửa kính ở hai đầu hành lang (khách đi bộ từ vỉa hè vào cửa đông), khung cửa từng phòng, 78 món trang trí tính cả thảm và khung cửa. Chỉ có khi chơi: huấn luyện, thử nghiệm và đo hiệu năng dùng văn phòng gốc nên không cần huấn luyện lại. Đồ chiếm sàn chặn ô dưới chân, có kiểm tra tự động là mọi điểm làm việc vẫn tới được.
- **Ngày và đêm** theo giờ game: nắng qua cửa sổ, hoàng hôn từ 17 giờ, tối hẳn lúc làm thêm giờ, đèn đường và đèn phòng bật, phòng không người thì tối, đom đóm và đèn xe. Hết ngày trời tối dần sau báo cáo, sáng hôm sau có bình minh. Chỉ là hình ảnh, không đổi giờ game.

### 4.3b. Cân bằng: thao tác của người chơi có tác dụng không
Đo bằng bản tự kiểm tra (`GameSelfTest`, cấu hình 3, 32 tuần mỗi cách chơi trên cùng các seed 5000–5015 và 5100–5115, chênh lệch ghép cặp ± sai số chuẩn), với khối lượng theo ngày và giá đồ cũ (1000 / 1250 / 1500):

| Cách chơi | % đúng hạn | So với không làm gì | Số tuần đạt 0 / 1 / 2 / 3 sao |
|---|---|---|---|
| Không làm gì | 58,3 | – | 12 / 17 / 3 / 0 |
| Chỉ gọi họp mỗi sáng | 71,2 | +12,9 ± 1,0 | 2 / 13 / 16 / 1 |
| Họp + khách GẤP, việc trễ hạ Thấp + khen + mua đồ | 71,2 | +12,9 ± 1,3 | 2 / 11 / 18 / 1 |
| Như trên + làm thêm ngày bận và cao điểm | 74,3 | +15,9 ± 1,2 | 1 / 12 / 16 / 3 |
| Như trên + làm thêm mỗi ngày | 76,9 | +18,5 ± 1,2 | 0 / 7 / 22 / 3 |

**Giá đồ mới (sofa 2000, cà phê 2500, arcade 3000):** đo 16 tuần (seed 6000–6007, 6100–6107), chơi theo dòng thứ ba của bảng: 75,5% đúng hạn, hơn không làm gì 15,2 ± 1,3 điểm. Món đầu mua được trong ngày 2, món thứ hai thường trong ngày 3, đủ ba món phần lớn tới ngày 5. Seed khác bảng trên nên không so trực tiếp phần trăm.

**Hạn chế còn lại:** làm thêm giờ mỗi ngày vẫn tốt hơn chỉ làm thêm vào ngày bận, nên dự báo chưa tạo ra lựa chọn khó. Khen, mua đồ và đổi ưu tiên gần như không thêm điểm khi đã họp.

### 4.4. Sự kiện ngẫu nhiên (kiểm tra khả năng thích ứng)
- **Server sập:** xuất hiện ticket khẩn cấp với deadline rất ngắn.
- **Khách đổi yêu cầu:** một ticket đang làm bị reset một phần tiến độ.
- **Mất điện ở một phòng** (1,5 giờ): chỗ ngồi giảm, nhân viên phải đổi bàn; hết bàn thì làm tạm ở phòng họp, chậm hơn 25%.
- **Nhân viên ốm:** một agent nghỉ, các agent còn lại phải gánh việc.

---

## 5. NPC Nhân viên (tác nhân)

### 5.1. Chỉ số
| Chỉ số | Phạm vi | Ý nghĩa |
|---|---|---|
| Kỹ năng Code / Design / Test | 1–5 | Tốc độ xử lý từng loại ticket |
| Năng lượng | 0–100 | Giảm khi làm việc, hồi ở bếp và sofa |
| Nhu cầu giao lưu | 0–100 | Tăng dần, giảm khi trò chuyện hoặc chơi cùng người khác |
| Stress | 0–100 | Tăng khi gần deadline hoặc làm thêm; stress cao làm chậm và dễ sai |
| Tâm trạng | −1 … +1 | Tổng hợp từ các chỉ số trên, hiển thị bằng biểu tượng trên đầu |

### 5.2. Tính cách (mỗi nhân viên có 2–3)
Tính cách **thay đổi hệ số phần thưởng cá nhân**, vì vậy cùng một policy nhưng hành vi khác nhau:

| Tính cách | Ảnh hưởng |
|---|---|
| Chăm chỉ | Thưởng thêm khi đang làm việc; phạt nhẹ khi nghỉ |
| Hướng ngoại | Nhu cầu giao lưu tăng nhanh; thưởng thêm khi nghỉ cùng người khác |
| Cạnh tranh | Thưởng thêm khi tự hoàn thành ticket khó; thích giành ticket với đối thủ |
| Lười | Năng lượng giảm nhanh; thích sofa |
| Hay giúp đỡ | Thưởng thêm khi hỗ trợ đồng đội |
| Cầu toàn | Làm chậm hơn nhưng ít lỗi; thích review |

### 5.3. Quan hệ xã hội
- Mỗi nhân viên có **1 bạn thân** và có thể có **1 đối thủ**.
- Làm cùng bạn thân thì tăng tâm trạng; làm cùng đối thủ thì tăng stress nhưng cũng tăng tốc độ (cạnh tranh).
- **Stress lan truyền:** ngồi gần người stress cao thì stress của mình tăng nhẹ.

### 5.4. Tập hành động cấp cao (discrete actions)
| # | Hành động | Ghi chú |
|---|---|---|
| 0 | Nhận ticket *i* từ Kanban | *i* trong top-K ticket đang mở |
| 1 | Tiếp tục làm ticket hiện tại | |
| 2 | Gửi yêu cầu hỗ trợ | Đăng lên blackboard |
| 3 | Hỗ trợ đồng đội *j* | Nhận một phần khối lượng ticket của *j* |
| 4 | Review ticket đã xong | Giảm tỉ lệ lỗi |
| 5 | Nghỉ ở bếp | Hồi năng lượng |
| 6 | Nghỉ / chơi ở phòng giải trí | Giảm stress, tăng giao lưu |
| 7 | Trò chuyện với đồng nghiệp | Giảm nhu cầu giao lưu |

Sau khi policy chọn hành động, **A\*/NavMesh** đưa nhân vật đến vị trí tương ứng, rồi animation được phát.

### 5.5. Giao tiếp giữa các tác nhân
- **Blackboard (bảng Kanban chung):** danh sách ticket, người đang giữ, tiến độ, yêu cầu hỗ trợ đang mở.
- **Tin nhắn ngắn (hiển thị bằng bong bóng thoại):**
  - "Tôi nhận ticket #12" (đánh dấu ticket để người khác không tranh)
  - "Cần hỗ trợ ticket #7"
  - "Tôi đi nghỉ 10 phút"
- Phần này phục vụ hướng **Coordination** trong đề cương và là biến số chính khi so sánh cấu hình 2 với cấu hình 3 (Mục 9).
- **Hiện thực:** khi có blackboard, "Tôi nhận ticket #x" được đăng *ngay lúc quyết định* và giữ chỗ ticket 0,5 giờ game, nên người khác không đi tới bảng để tranh nữa. Không có blackboard thì chỉ biết ticket đã có người nhận khi đã đi tới bảng (tính là 1 lần tranh giành). Thử nghiệm nhanh 8 ngày với heuristic: 0 lần tranh giành/ngày khi có blackboard, so với khoảng 35 lần/ngày khi không có.

---

## 6. Kiến trúc AI

### 6.1. Sơ đồ tổng thể
```
┌───────────────────┐
│ Cảm biến          │  vị trí, ai ở gần, khu vực hiện tại
├───────────────────┤
│ Trạng thái bản thân│  năng lượng, stress, giao lưu, kỹ năng, tính cách
├───────────────────┤      ┌──────────────────────┐      ┌──────────────┐      ┌───────────┐
│ Blackboard chung  │ ───► │ MA-POCA Policy       │ ───► │ A* / NavMesh │ ───► │ Animation │
│ (Kanban + tin nhắn)│      │ (chọn hành động cấp  │      │ (di chuyển)  │      │ + bong    │
├───────────────────┤      │  cao mỗi 1–2 giây)   │      └──────────────┘      │ bóng thoại│
│ Thời gian, deadline│      └──────────────────────┘                            └───────────┘
└───────────────────┘
```

**Vì sao tách hai tầng:** RL chỉ học *nên làm gì* (không gian hành động nhỏ, rời rạc), còn A\* lo *đi như thế nào*. Cách tách này giúp huấn luyện nhanh hơn nhiều, hành vi ổn định và dễ debug. Đây là nội dung chính cho mục 2.4 (hiệu năng và tối ưu hóa).

### 6.2. Không gian quan sát (vector 121 chiều, hiện thực trong `EmployeeAgent`)
- Trạng thái bản thân (14): năng lượng, giao lưu, stress, tâm trạng, 3 kỹ năng, one-hot 6 tính cách, đang giữ ticket hay không
- Thời gian (2): tiến độ trong ngày, có đang làm thêm giờ không
- Ticket hiện tại (9): loại (4: Code / Design / Test / Gặp khách), tiến độ, thời gian còn lại, đang cần hỗ trợ*, số người hỗ trợ*, ticket lớn
- Top-K (K = 5) ticket trên Kanban (5 × 9): có/không, loại (4), độ khó, ưu tiên, deadline, ticket lớn. Khi có blackboard, danh sách chỉ gồm ticket **chưa ai nhận***
- Đồng đội (7 × 7, tối đa 8 nhân viên): có mặt, khoảng cách, đang làm, đang nghỉ, cần hỗ trợ*, bạn thân, đối thủ
- Tổng quan bảng (2): số ticket mở, có ticket chờ review*

(*) Thông tin lấy từ blackboard: bị đặt về 0 ở cấu hình 2 (không giao tiếp).

Hành động: 3 nhánh rời rạc [8 hành động của Mục 5.4, chỉ số ticket *i* (5), chỉ số đồng đội *j* (7)], có che hành động không hợp lệ (action masking). Agent xin quyết định mỗi 1,5 giây khi đứng yên.

### 6.3. Hàm phần thưởng
**Phần thưởng nhóm** (MA-POCA dùng để gán công lao cho từng agent):
| Sự kiện | Phần thưởng |
|---|---|
| Ticket hoàn thành đúng hạn | +1.0 × hệ số ưu tiên |
| Ticket trễ hạn | −1.0 |
| Ticket có lỗi (không review) | −0.3 |
| Hết ngày, điểm hài lòng khách hàng | +0 … +2 |

**Phần thưởng cá nhân (shaping theo tính cách):**
| Sự kiện | Phần thưởng |
|---|---|
| Stress > 80 | −0.01 / bước |
| Năng lượng = 0 | −0.05 / bước |
| Giao lưu khi đang rảnh | +0.005 / bước × hệ số Hướng ngoại |
| Hỗ trợ đồng đội thành công | +0.2 × hệ số Hay giúp đỡ |
| Hai agent cùng giành một ticket | −0.1 (khuyến khích dùng blackboard) |

### 6.4. Huấn luyện
- **Công cụ:** Unity ML-Agents (`com.unity.ml-agents`) và Python `mlagents`, trainer `poca`.
- **Huấn luyện song song:** 8–16 văn phòng giống nhau trong một scene, tăng tốc mô phỏng (time scale 20×).
- **Curriculum:**
  1. 2 nhân viên, chỉ ticket Code, không có sự kiện
  2. 4 nhân viên, đủ 4 loại việc (cả Gặp khách), có phụ thuộc
  3. 6 nhân viên, có sự kiện ngẫu nhiên và ticket lớn
  4. 8 nhân viên (quy mô khi chơi)
- **Ngẫu nhiên hóa:** tính cách, kỹ năng, bố trí đồ đạc thay đổi mỗi episode để policy tổng quát hóa.
- **Episode:** 1 ngày làm việc.

### 6.5. Nhật ký tinh chỉnh khi hiện thực (tư liệu cho Chương 3.2)
| Vòng | Thay đổi | Quan sát |
|---|---|---|
| Hiệu chỉnh môi trường | Tải 1,7 → 1,2 → 1,0 ticket/giờ; đợt ticket khởi đầu chỉ ở ngày 1 | Ở tải cao, mọi cấu hình đều tồn đọng không giới hạn (FSM rơi về 0% đúng hạn từ ngày 2), nên 200 ngày thử nghiệm không còn so sánh được |
| Giao tiếp | "Tôi nhận ticket #x" giữ chỗ ticket ngay khi quyết định | Heuristic: 0 lần tranh giành/ngày khi có blackboard, so với khoảng 35 khi không có |
| Huấn luyện vòng 1 (800k bước) | Phần thưởng đúng như Mục 6.3 | Phần thưởng nhóm gần như không tăng trong bài 3. Policy cấu hình 2 học chiến lược cực đoan "chỉ đi hỗ trợ": 3,7% đúng hạn trong 200 ngày (FSM: 40,8%) |
| Vòng 2 | Ngày huấn luyện 300 giây (trước là 120 giây, lệch với lúc chơi); thêm phần thưởng dày cho mỗi điểm công việc; trả chỗ giữ khi đổi ý | Cấu hình 2 cải thiện rõ (phần thưởng nhóm từ khoảng −7 lên khoảng −1 đến −3), cấu hình 3 vẫn kém |
| Vòng 3 (1,5M bước) | Mỗi người giữ một ticket mỗi lúc: đang có việc dở thì che hành động "nhận ticket" và "hỗ trợ" | Cấu hình 2 học tốt (phần thưởng nhóm từ khoảng −7,8 lên khoảng 0). Cấu hình 3 kẹt ở khoảng −12: kiểm tra trực tiếp thấy cả 6 agent **chỉ đi tán gẫu**, không nhận ticket nào (reward hacking) |
| Vòng 4 (1,5M bước) | "Giao lưu khi đang rảnh" chỉ được thưởng khi bảng không còn ticket nào nhận được (trước đó: chỉ cần không giữ ticket) | Phần thưởng giao lưu cộng dồn theo mỗi quyết định (1,5 giây) lớn hơn phần thưởng cá nhân của việc làm, còn phần thưởng hoàn thành lại chia cho cả nhóm, nên tán gẫu "lời" hơn làm việc. Sau khi sửa, cấu hình 2 vẫn tốt (phần thưởng nhóm lên tới +1,6) nhưng cấu hình 3 vẫn kẹt ở khoảng −11 |
| Vòng 5 (1,5M bước) | Bước ngắn (đi nhận ticket, tới giúp, review) không thể bị bộ não ngắt giữa chừng; chỉ được quyết định lại khi rảnh, khi đang ngồi làm hoặc khi đang nghỉ | **Lỗi gốc:** nhân viên đứng ở bảng 1,65 giây trước khi nhận ticket, mà agent được hỏi quyết định mỗi 1,5 giây. Chưa giữ ticket nên "làm tiếp" bị che, và mọi lựa chọn khác đều tự huỷ việc nhận ticket. Agent học được rằng "nhận ticket không bao giờ thành công", nên chỉ còn đi tán gẫu. **Sau khi sửa, cả hai cấu hình đều học được.** Phần thưởng nhóm của cấu hình 2 tăng đều từ khoảng −5 lên khoảng +4. Cấu hình 3 tăng từ khoảng −8 lên khoảng −1 (bước 1 triệu), sau đó dao động và giảm về khoảng −4,5. Tuy vậy, khi thử nghiệm 200 ngày, cấu hình 3 sụp từ ngày 2 (dưới 5% đúng hạn) dù ngày 1 đạt 63,6% |
| Sửa luật game (áp dụng cho cả 3 cấu hình) | (1) Deadline tính theo giờ làm việc, không trừ giờ qua đêm. (2) Cuối ngày khách huỷ ticket đã trễ | **Lỗi gốc:** mọi ticket dở dang đều trễ lúc 9:00 sáng hôm sau, rồi chiếm hết 5 chỗ trên bảng mà agent nhìn thấy. Lúc huấn luyện bảng được xoá mỗi ngày nên agent chưa từng gặp tình huống này (lệch phân phối giữa huấn luyện và thử nghiệm). Kiểm tra 8 ngày sau khi sửa: FSM 64%, cấu hình 2 78%, cấu hình 3 34% đúng hạn |
| Tinh chỉnh cấu hình 3 (v6) | Từ checkpoint 1,2M, learning rate 1e-4, cố định ở bài khó nhất, 12 văn phòng | Chọn model theo **hiệu quả thật trong game** (10 ngày mỗi checkpoint) thay vì phần thưởng huấn luyện. Kết quả: 25–51% đúng hạn tuỳ checkpoint; chọn v6 200k (51%) |
| Mở rộng v8 (8 nhân viên + "Gặp khách", 3M bước, 2 seed mỗi cấu hình) | Quan sát 121 chiều, curriculum 4 bài (2 → 4 → 6 → 8 nhân viên) | Chạy thử 5 ngày ở mốc 1M: FSM chỉ tiếp được 25% khách, các policy RL 0–23%; một seed cấu hình 3 sụp (0% đúng hạn). **Lỗi gốc:** hạn của khách (1,5–2,4 giờ) ngắn hơn quãng đường phải đi (bảng Kanban → Sảnh → Phòng họp, khoảng 1,2 giờ game) cộng thời gian họp, nên khách gần như luôn bỏ về và RL học cách né loại việc này. Sửa: nhận việc Gặp khách ngay lúc quyết định (không ghé bảng), hạn 2,6–3,6 giờ. FSM sau khi sửa tiếp được 11/12 khách. Dừng v8, huấn luyện lại thành v9 |
| Huấn luyện lại v9 (3M bước, 2 seed mỗi cấu hình) | Sau khi sửa luật Gặp khách | Chạy thử từng checkpoint (10 ngày, seed 202): cấu hình 2 học đều, bản 3M đạt 40,8% đúng hạn (FSM 37,8%). **Cấu hình 3 lại sụp ở bài 8 nhân viên:** % đúng hạn giảm từ 12,8% (1,5M) xuống 2,1% (3M), phần thưởng nhóm từ khoảng −3 xuống khoảng −14, cả 8 agent gần như ngồi không. Hai cấu hình chỉ khác một cờ `comm` và phần thưởng không có lỗ hổng (để quá hạn bị phạt −1 mỗi ticket), nên nhiều khả năng quá trình tối ưu rơi vào cực trị xấu. Nguyên nhân chính xác chưa được kiểm chứng riêng. Seed thứ hai của cấu hình 3 (v9b) cũng yếu (20% ở 1,5M) nên bị dừng sớm |
| Tinh chỉnh v10 (cả hai cấu hình, 1,5M bước, 2 seed) | Khởi tạo từ `office_nocomm_v9b` (3M); cố định bài khó nhất; learning rate 1e-4, buffer 20480, epsilon 0,15 (`poca_*_ft.yaml`) | Hai cấu hình có cùng không gian quan sát 121 chiều (cấu hình 2 chỉ thấy các trường blackboard bằng 0), nên policy cấu hình 2 dùng tiếp được cho cấu hình 3. Chỉ bật blackboard đã tăng từ khoảng 41% lên khoảng 56% đúng hạn và hết tranh giành. Cấu hình 2 được tinh chỉnh y hệt để so sánh công bằng. Chọn checkpoint bằng 20 ngày × 2 seed (303, 404): cấu hình 3 chọn v10b 1,25M (34,5% TB, tiếp 68% khách); cấu hình 2 giữ v9b 3M (30,7%) vì tinh chỉnh không tốt hơn; FSM 21,5% |

**Model dùng cho bản cuối (8 nhân viên + Gặp khách):** cấu hình 2 dùng `office_nocomm_v9b` (3M bước, curriculum 4 bài). Cấu hình 3 dùng checkpoint 1,25M của `office_full_v10b` (tinh chỉnh từ `office_nocomm_v9b`). Số liệu đánh giá từng checkpoint nằm trong `Experiments/checkpoint_sweep/v9_v10/`; kết quả của phiên bản 6 nhân viên trước đó lưu ở `Experiments/archive_v7_6nv/`.

---

## 7. Chế độ đa người chơi (đơn giản)
> **Đang tạm ẩn khỏi menu.** Code vẫn giữ; bật lại bằng `ShowTwoPlayer = true` trong `MainMenu.cs`.

Đề cương nhắc đến "game đa người chơi có cấu trúc không quá phức tạp", nên game có thêm **chế độ 2 người chơi cục bộ (local)**:

- Hai Trưởng nhóm điều hành **2 phòng ban** trong cùng văn phòng (mỗi bên 3 nhân viên).
- **Cạnh tranh:** cùng một hàng đợi ticket chung; ai hoàn thành nhiều hơn thì thắng.
- **Hợp tác:** có thể "cho mượn" nhân viên sang phòng ban kia. Nhân viên được mượn phải thích nghi với đồng đội mới.
- Kết quả là tương tác **giữa hai nhóm agent** (cạnh tranh tài nguyên), không chỉ trong nội bộ một nhóm. Phần này minh họa cho lý do chọn đề tài: "phối hợp chiến thuật, cạnh tranh tài nguyên".

---

## 8. Các tình huống nổi bật mong đợi (emergent behavior / novelty)

Đây là những hành vi **không được lập trình sẵn** mà kỳ vọng xuất hiện sau huấn luyện, và sẽ được ghi hình làm minh chứng trong Chương 3:

1. **Tự chia việc khi crunch:** Gần deadline, các agent tự tách một ticket lớn ra cùng làm.
2. **Người rảnh chủ động giúp:** Agent vừa xong việc tìm đến người đang có yêu cầu hỗ trợ thay vì đi nghỉ.
3. **Nghỉ luân phiên:** Không phải tất cả cùng đi uống cà phê một lúc, luôn có người ở bàn làm việc.
4. **Nhóm bạn thân:** Những người là bạn thân thường nghỉ cùng nhau và nhận ticket cạnh nhau.
5. **Đối thủ giành ticket khó:** Hai agent Cạnh tranh tranh nhau ticket độ khó 3.
6. **Thích ứng với sự kiện:** Khi một người ốm, những người còn lại tự phân bổ lại việc.
7. **Phản ứng với môi trường:** Khi người chơi đặt máy cà phê mới, agent thay đổi đường đi và thói quen nghỉ.

---

## 9. Kịch bản thử nghiệm và đánh giá (Chương 3.3 – 3.4)

### 9.1. Các cấu hình so sánh
| # | Cấu hình | Mô tả |
|---|---|---|
| 1 | **FSM + A\*** (baseline truyền thống) | Máy trạng thái: *Rảnh → Nhận ticket gần nhất → Làm → Năng lượng thấp → Nghỉ*. Tương đương "NPC kịch bản" kiểu Habblaud |
| 2 | **MA-POCA + A\*, không giao tiếp** | Agent không thấy blackboard (chỉ thấy ticket, không thấy ai đã nhận / ai cần hỗ trợ) |
| 3 | **MA-POCA + A\* + blackboard** (MAS đầy đủ) | Cấu hình đề xuất |

So sánh 2 với 3 chứng minh **giá trị riêng của giao tiếp giữa các tác nhân**. So sánh 1 với 3 chứng minh **giá trị của MAS so với phương pháp truyền thống**.

### 9.2. Chỉ số khách quan (chạy tự động khoảng 200 ngày game cho mỗi cấu hình)
| Chỉ số | Ý nghĩa |
|---|---|
| % ticket hoàn thành đúng hạn | Hiệu quả tổng thể |
| Thời gian chờ trung bình của ticket | Khả năng phản ứng |
| Độ lệch chuẩn khối lượng việc giữa các agent | Cân bằng tải (phối hợp) |
| Số lần hỗ trợ lẫn nhau / ngày | Mức độ hợp tác |
| Số lần tranh giành ticket | Hiệu quả giao tiếp |
| Stress trung bình của nhóm | "Sức khỏe" mô phỏng xã hội |
| Thời gian hồi phục sau sự kiện | Khả năng thích ứng |

### 9.3. Hiệu năng (mục 2.4 của đề cương)
- Thời gian suy luận của policy (ms/agent/quyết định)
- FPS khi có 4 / 8 / 16 / 32 agent
- So sánh chi phí giữa FSM và MA-POCA
- Tối ưu: quyết định mỗi 1–2 giây thay vì mỗi frame, chạy inference bằng Unity Inference Engine (Sentis) trên CPU, batch nhiều agent

### 9.3a. Kết quả đã đo (8 nhân viên + Gặp khách, khối lượng theo ngày, 3 seed × 200 ngày = 600 ngày game cho mỗi cấu hình)
Không có thao tác của người chơi.

| Chỉ số | 1. FSM + A\* | 2. MA-POCA (không giao tiếp) | 3. MA-POCA + blackboard |
|---|---|---|---|
| % ticket đúng hạn ↑ | 36,3 | 45,7 | **49,9** |
| Thời gian chờ nhận việc (giờ) ↓ | **1,62** | 2,59 | 2,42 |
| Độ lệch chuẩn khối lượng việc (cân bằng tải) ↓ | 18,2 | **16,4** | 17,0 |
| Số lần hỗ trợ / ngày ↑ | 0 | 71,1 | **76,0** |
| Số lần tranh giành ticket / ngày ↓ | 12,3 | 10,1 | **0** |
| Stress trung bình ↓ | **13,3** | 30,5 | 34,0 |
| Thời gian hồi phục sau sự kiện (giờ) ↓ | 1,82 | 1,03 | **0,84** |
| Mức hài lòng của khách ↑ | 0,22 | 0,25 | **0,26** |
| Lỗi khách phát hiện / ngày ↓ | **1,55** | 2,25 | 2,65 |
| % khách được tiếp (Gặp khách) ↑ | 78,0 | 76,1 | **90,3** |

% đúng hạn theo seed (cấu hình 1 / 2 / 3): seed 12345: 51,7 / 57,9 / 65,7; seed 2024: 32,8 / 45,7 / 48,8; seed 777: 24,5 / 33,5 / 35,2. Thứ hạng 3 > 2 > 1 giữ nguyên ở cả 3 seed. Chi tiết và biểu đồ nằm ở `Experiments/report/summary.md`.

**Diễn giải:**
- **Học tăng cường so với FSM: kết luận chắc.** Cả hai cấu hình MA-POCA hơn FSM về % đúng hạn ở cả 3 seed (trung bình +9,4 và +13,6 điểm), hồi phục sau sự kiện nhanh hơn nhờ hỗ trợ lẫn nhau. Đổi lại: stress cao hơn, chờ nhận việc lâu hơn, nhiều lỗi hơn.
- **Giá trị riêng của giao tiếp (2 so với 3):** blackboard xoá hẳn tranh giành ticket và tăng % khách được tiếp từ 76,1 lên 90,3. % đúng hạn hơn 4,2 điểm (p = 0,0004), nhưng ở seed 777 chỉ hơn 1,8 điểm, và các ngày trong cùng một lượt chạy không hoàn toàn độc lập nên p thực tế lớn hơn.
- **Lưu ý về huấn luyện:** cấu hình 3 huấn luyện từ đầu không ổn định (Mục 6.5, v9), nên bản cuối tinh chỉnh từ policy cấu hình 2. Cấu hình 2 cũng được tinh chỉnh y hệt nhưng không tốt hơn bản gốc.
- **Không huấn luyện lại sau khi đổi sang khối lượng theo ngày:** cả ba cấu hình cùng giảm 2,6–3,8 điểm (số cũ: 39,4 / 49,5 / 52,6), kể cả FSM không học, nên nhiều khả năng do tổng việc trung bình mỗi ngày tăng khoảng 8%, không phải do policy lạ với luật mới. Số liệu cũ: `Experiments/archive_truoc_ke_hoach_tuan/`.

**Hiệu năng (Mục 9.3, đo khi máy rảnh, i5-12400F, có đồ hoạ):** FPS gần như bằng nhau giữa FSM và MA-POCA ở mọi quy mô: 4 agent 941 so với 919 FPS, 32 agent 483 so với 468 FPS. Mỗi quyết định của MA-POCA (suy luận ONNX trên CPU, quan sát 121 chiều) tốn 0,6–2,1 ms, của FSM 0,01–0,07 ms. Chi phí theo agent giảm khi số agent tăng (gộp batch), và nhờ chỉ quyết định khi cần (Mục 6.1) nên AI không làm giảm FPS.

### 9.4. Khảo sát người chơi
- **15–20 người chơi thử**, mỗi người chơi cả cấu hình 1 và 3 theo kiểu **mù** (không biết bản nào là bản nào), thứ tự ngẫu nhiên. Mỗi phiên là 1 ngày làm việc dài 5 phút, bằng độ dài ngày lúc huấn luyện AI và thử nghiệm tự động. Mọi phiên dùng chung một ngày mức Vừa (seed 2064). Mở bằng `MASGame.exe -research` (mục Nghiên cứu đang ẩn khỏi menu).
- **Cách chọn ngày khảo sát:** đo 40 ngày (seed 2026–2065), mỗi ngày 6 lần cho mỗi cấu hình, không có thao tác người chơi. Chọn ngày có tổng độ lệch chuẩn hoá của FSM và MAS so với trung bình của chính nó nhỏ nhất (tiêu chí đặt trước khi xem số). Seed 2064: FSM 60,8%, MAS 58,9% đúng hạn (trung bình 40 ngày: 60,0% và 57,4%). Số liệu: `Experiments/survey_day/`.
- **Lưu ý khi diễn giải:** tính riêng ngày đầu tiên, hai cấu hình gần ngang nhau về % đúng hạn và FSM nhỉnh hơn một chút (MAS hơn ở 17/40 ngày). Lợi thế của MAS trong Mục 9.3a hiện ra khi chạy nhiều ngày. Phiên khảo sát 1 ngày vì vậy so sánh cảm nhận về hành vi, không so năng suất.
- **Thang Likert 1–5:**
  - Nhân viên hành xử có chân thực / "có hồn" không?
  - Văn phòng có sống động không?
  - Hành vi nhân viên có khó đoán (theo nghĩa tích cực) không?
  - Trò chơi có thú vị không?
  - Bạn có cảm thấy nhân viên phối hợp với nhau không?
- Kiểm định thống kê: Wilcoxon signed-rank test cho dữ liệu ghép cặp.

---

## 10. Phạm vi và công nghệ

| Hạng mục | Lựa chọn |
|---|---|
| Engine | Unity 6 (6000.3), project `MASGame` hiện có, URP |
| Đồ họa | Pixel-art top-down 3/4 của Habblaud (MIT), 1 tile = 16 px, xuất sẵn vào `Assets/Art/Habblaud/`: 8 nhân viên + 1 khách hàng × 52 animation, 136 đồ đạc, 17 loại sàn, 16 kiểu tường, 24 icon trạng thái |
| Di chuyển | Unity AI Navigation (NavMesh, đã cài) hoặc A\* tự viết trên lưới tile |
| AI | Unity ML-Agents (`com.unity.ml-agents`), Python `mlagents`, trainer MA-POCA |
| Baseline | FSM tự viết bằng C# |
| Đầu vào | Unity Input System (đã cài) |
| Thu thập số liệu | Ghi log CSV mỗi episode, phân tích bằng Python (pandas, matplotlib) |

### Phạm vi tối thiểu (MVP) để kịp tiến độ
- 1 bản đồ văn phòng, 8 khu vực
- 1 loại NPC (Nhân viên), 4–6 thể hiện
- 3 loại ticket, 4 loại sự kiện
- 1 chế độ chơi đơn và 1 chế độ 2 người chơi cục bộ
- 3 cấu hình AI để so sánh

### Phần mở rộng (nếu còn thời gian)
- Nhân viên mới tuyển (agent chưa quen văn phòng)
- Thêm loại NPC khách hàng
- Hiển thị "suy nghĩ" của agent (xác suất từng hành động) để minh họa khi bảo vệ

---

## 11. Ánh xạ vào cấu trúc đề án

| Chương / mục | Nội dung lấy từ kịch bản |
|---|---|
| 1.1 Khái niệm MAS | Định nghĩa tác nhân, minh họa bằng nhân viên văn phòng |
| 1.2 Ứng dụng MAS trong game | Habblaud (scripted) so với các game mô phỏng có AI |
| 1.3 Tương tác và thích ứng | MARL, CTDE (huấn luyện tập trung, thực thi phân tán), MA-POCA |
| 1.4 Lựa chọn mô hình | Lý do chọn MA-POCA + A\* (Mục 2.2, 6.1) |
| 2.1 Yêu cầu hệ thống | Mục 3, 4, 5 |
| 2.2 Kiến trúc | Mục 6.1 |
| 2.3 Luồng dữ liệu và hành vi | Quan sát → policy → A\* → animation; blackboard (Mục 5.5, 6.2) |
| 2.4 Hiệu năng | Mục 9.3 |
| 2.5 Mô hình hóa | Sơ đồ lớp (Agent, Ticket, Blackboard, OfficeManager), sơ đồ trạng thái FSM baseline |
| 3.1 Giới thiệu game | Mục 1, 3, 4 |
| 3.2 Xây dựng hệ thống | Hiện thực Mục 5, 6; quá trình huấn luyện (đồ thị reward) |
| 3.3 Thử nghiệm | Mục 9.1, 9.2, 9.4 |
| 3.4 Đánh giá | Bảng kết quả, biểu đồ, video hành vi nổi bật (Mục 8) |

### Lộ trình triển khai Chương III (09/02 – 15/04/2026 theo đề cương)
| Tuần | Công việc |
|---|---|
| 1–2 | Dựng bản đồ Tilemap, NavMesh, nhân vật, hệ thống ticket |
| 3 | FSM baseline và ghi log |
| 4–5 | Agent ML-Agents: quan sát, hành động, phần thưởng, blackboard |
| 6–7 | Huấn luyện theo curriculum, tinh chỉnh phần thưởng |
| 8 | UI người chơi, sự kiện, chế độ 2 người chơi |
| 9 | Thử nghiệm tự động và đo hiệu năng |
| 10 | Khảo sát người chơi, tổng hợp kết quả |

---

## 12. Tài liệu tham khảo

1. Uhrmacher, A. M., & Weyns, D. (eds.). *Multi-Agent Systems: Simulation and Applications*. CRC Press, 2018.
2. Li, H., et al. "Multi-Agent Reinforcement Learning in Games: Research and Applications." *Biomimetics* 10.6 (2025): 375.
3. Huh, D., & Mohapatra, P. "Multi-agent reinforcement learning: A comprehensive survey." arXiv:2312.10256 (2023).
4. Cohen, A., et al. "On the Use and Misuse of Absorbing States in Multi-agent Reinforcement Learning" (bài báo giới thiệu MA-POCA). arXiv:2111.05992 (2021).
5. Unity Technologies. *Unity ML-Agents Toolkit*. https://github.com/Unity-Technologies/ml-agents
6. marmottajr (Márcio Junior). *Habblaud* (nguồn cảm hứng về concept và nguồn hình ảnh pixel-art, giấy phép MIT). https://github.com/marmottajr/habblaud
