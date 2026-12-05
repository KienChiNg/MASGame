# KỊCH BẢN MỚI: "GIỮ CHO STUDIO SỐNG SÓT"

*Bản đề xuất để duyệt, chưa làm code. Tài liệu này chỉ thay phần lối chơi (Mục 4 của `KICH_BAN_GAME.md`). Nhân viên AI và phần nghiên cứu giữ nguyên. Mọi con số là giá trị khởi điểm, sẽ chỉnh lại bằng cách cho máy tự chơi nhiều tuần.*

---

## 1. Vì sao phải đổi

Bản hiện tại không giống một game vì ba lý do:

| Vấn đề | Biểu hiện |
|---|---|
| Không có mục tiêu dễ hiểu | "Đạt 50% việc đúng hạn" là một con số thống kê, người chơi không biết mình đang cố đạt điều gì |
| Không thể thua | Chơi tệ chỉ ít sao hơn, studio vẫn chạy bình thường |
| Quyết định không quan trọng | Không làm gì vẫn được khoảng 58% đúng hạn, chơi tốt nhất khoảng 77% |

Kịch bản mới sửa cả ba lỗi: **có tiền để giữ, có thể phá sản, và mỗi sáng phải chọn nhận việc gì.**

---

## 2. Ý tưởng trong một câu

> Bạn là chủ một studio nhỏ sắp hết tiền. **Nhận đúng việc vừa sức đội, trả được lương, đừng để studio phá sản.**

Nhân viên AI vẫn tự chọn việc, tự làm và tự giúp nhau như bây giờ. Người chơi không điều khiển từng người. Người chơi quyết định **đội nhận làm bao nhiêu việc, việc gì, và đầu tư vào đâu**.

---

## 3. Mục tiêu, thắng và thua

**Chiến dịch dài 10 ngày (2 tuần).** Mỗi ngày khoảng 5 phút ở tốc độ 1x, nên cả chiến dịch khoảng 50 phút; tăng tốc thì nhanh hơn. Game tự lưu mỗi tối, có thể chơi tiếp lần sau.

| Kết quả | Điều kiện |
|---|---|
| **Thua: phá sản** | Tiền dưới $0 vào cuối ngày (sau khi trả lương) |
| **Thua: mất uy tín** | Uy tín về 0 |
| **Thắng 1 sao** | Sống qua hết ngày 10 |
| **Thắng 2 sao** | Hết ngày 10 còn từ $6.000 trở lên |
| **Thắng 3 sao** | Hết ngày 10 còn từ $10.000 trở lên và uy tín từ 70 trở lên |

Sau mỗi ngày, thanh trên cùng luôn hiện ba con số: **Tiền, Uy tín, Ngày còn lại**. Người chơi luôn biết mình đang thắng hay sắp thua.

---

## 4. Vòng chơi một ngày

```
 SÁNG (đồng hồ dừng)        TRONG NGÀY (9:00–17:00)          TỐI (đồng hồ dừng)
 ┌──────────────────┐       ┌─────────────────────────┐      ┌──────────────────────┐
 │ 3 hợp đồng mới   │       │ AI tự chia nhau làm     │      │ Nhận tiền hợp đồng   │
 │ Chọn 0–3 cái     │ ───▶  │ Bạn xử lý tình huống:   │ ───▶ │ Trả lương + tiền nhà │
 │ Xem sức chứa đội │       │ GẤP, họp, khen, làm thêm│      │ Thuê người / mua đồ  │
 └──────────────────┘       │ Hợp đồng gấp giữa ngày  │      │ Xem dự báo ngày mai  │
                            └─────────────────────────┘      └──────────────────────┘
```

### 4.1. Buổi sáng: chọn hợp đồng

Mỗi sáng có **3 hợp đồng** của khách. Mỗi thẻ hợp đồng ghi:

```
┌─────────────────────────────────────────────┐
│  Web bán trà sữa                     VỪA    │
│  Code ■■■■  Design ■■  Test ■   Gặp khách 1 │
│  Khối lượng: 100 điểm                       │
│  Trả: $6 mỗi điểm đúng hạn   (tối đa $600)  │
│  Thưởng xong đẹp: +$150, uy tín +5          │
│  Làm hỏng: uy tín −10                       │
│                          [ Nhận ]  [ Bỏ ]   │
└─────────────────────────────────────────────┘
   Sức chứa đội hôm nay: ███████░░░  140 / 190 điểm
```

**Thanh sức chứa** là điều quan trọng nhất của màn này. Nó cho biết đội làm được khoảng bao nhiêu điểm việc một ngày (khoảng 47 điểm mỗi người, giảm khi đội mệt hoặc căng thẳng). Nhận vượt thanh thì thanh chuyển đỏ: vẫn nhận được, nhưng game cảnh báo sẽ có việc trễ.

| Cỡ hợp đồng | Khối lượng | Có từ khi |
|---|---|---|
| Nhỏ | 40–60 điểm | Ngày 1 |
| Vừa | 80–110 điểm | Ngày 1 |
| Lớn | 150–200 điểm, có việc LỚN | Uy tín từ 60 |

Thành phần mỗi hợp đồng khác nhau: có cái nhiều Design, có cái nhiều Code, có cái kèm gặp khách. Đội giỏi Code mà nhận hợp đồng nặng Design thì dễ trễ. Thẻ nhân viên đã hiện điểm kỹ năng C/D/T nên người chơi so được.

### 4.2. Trong ngày

Việc của hợp đồng đã nhận ra dần trên Bảng việc trong ngày, giống cách ra việc hiện nay: một phần có sẵn lúc 9:00, phần còn lại rải tới 16:45. Mỗi việc vẫn có hạn riêng như bây giờ, nên nhân viên AI gặp đúng loại tình huống đã học.

Người chơi giữ các thao tác cũ, giờ mỗi thao tác gắn với tiền:

| Thao tác | Tác dụng | Cái giá |
|---|---|---|
| Đặt GẤP / Thấp | Đội làm việc đó trước / sau | Không tốn tiền |
| Gọi họp (1 lần mỗi ngày) | Đội nhận việc nhanh hơn | Mất khoảng 30 phút làm việc |
| Khen | Giảm stress, thêm năng lượng | Mỗi người 1 lần mỗi giờ |
| Làm thêm tới 20:00 | Thêm khoảng 3 giờ làm | Lương ngày đó ×1,5; sáng hôm sau đội mệt hơn |
| Về sớm 17:00 | Đội hồi sức | Ít giờ làm hơn |

**Hợp đồng gấp** (từ ngày 3, khoảng 1 lần mỗi ngày): giữa ngày có khách nhờ việc gấp, nhỏ (30–50 điểm), trả gấp đôi, phải quyết trong khoảng 30 giây; đồng hồ không dừng. Đây là lúc người chơi phải đánh giá nhanh đội còn sức không.

Sự kiện ngẫu nhiên giữ nguyên (mất điện, server sập, khách tới bất ngờ). Giờ chúng có hậu quả rõ: mất điện làm trễ việc, tức là mất tiền.

### 4.3. Buổi tối

Màn báo cáo cuối ngày đổi thành **bảng tiền**:

```
  Hôm nay
  + Hợp đồng "Web bán trà sữa"   9/11 việc đúng hạn   +$540  +$150 thưởng
  + Hợp đồng "App đặt lịch"      4/7  việc đúng hạn   +$260   uy tín −10
  − Lương 5 người                                     −$600
  − Tiền thuê văn phòng                               −$300
  ─────────────────────────────────────────────────────────
  Lãi hôm nay: +$50           Tiền: $2.380     Uy tín: 45
  Ngày mai: BẬN (khách gửi nhiều hợp đồng Lớn hơn)
```

Sau đó người chơi có thể:
- **Thuê người:** chọn 1 trong 2 ứng viên (thấy kỹ năng C/D/T và tính cách). Phí tuyển $800, từ hôm sau trả lương mỗi ngày. Bắt đầu với 4 người, tối đa 8.
- **Mua đồ:** máy cà phê, sofa, máy arcade như hiện nay.

Đây là quyết định đầu tư: thuê người ngay thì tốn tiền hôm nay nhưng nhận được nhiều hợp đồng hơn những ngày sau.

---

## 5. Kinh tế (số khởi điểm, sẽ cân bằng lại)

| Khoản | Giá trị |
|---|---|
| Tiền ban đầu | $2.000 |
| Uy tín ban đầu | 50 (thang 0–100) |
| Tiền thuê văn phòng | $300 mỗi ngày |
| Lương | $120 mỗi người mỗi ngày (làm thêm: ×1,5) |
| Phí tuyển 1 người | $800 |
| Trả theo hợp đồng | $6 mỗi điểm việc xong đúng hạn, $2 nếu xong trễ |
| Thưởng hợp đồng xong đẹp (từ 80% việc đúng hạn) | +25% giá trị, uy tín +5 |
| Hợp đồng làm hỏng (dưới 50% đúng hạn) | uy tín −10 |
| Uy tín từ 70 | Khách trả thêm 20% |
| Đồ mua thêm | Sofa $2.000, máy cà phê $2.500, máy arcade $3.000 (sẽ xem lại cho hợp với nền kinh tế mới) |

**Ước tính từ số đo hiện có** (8 người làm khoảng 376 điểm mỗi ngày, khoảng 73% đúng hạn khi có họp):

| Đội | Chi mỗi ngày | Thu mỗi ngày nếu nhận vừa sức | Lãi |
|---|---|---|---|
| 4 người | $780 | khoảng $930 | khoảng +$150 |
| 6 người | $1.020 | khoảng $1.380 | khoảng +$360 |
| 8 người | $1.260 | khoảng $1.830 | khoảng +$570 |

Nghĩa là:
- **Không nhận hợp đồng nào:** mỗi ngày mất $780, phá sản vào ngày 3. Đứng xem không còn là cách chơi được.
- **Nhận hết mọi hợp đồng:** quá tải, nhiều việc trễ, uy tín tụt nhanh.
- **Nhận vừa sức rồi thuê thêm người đúng lúc:** lãi tăng dần, đủ tiền mua đồ và đạt 3 sao.

---

## 6. Ngày đầu có hướng dẫn

Ngày 1 dẫn từng bước như hiện nay, nhưng theo vòng chơi mới:

1. Giới thiệu ba con số Tiền, Uy tín, Ngày còn lại, và nói rõ cách thua.
2. Màn hợp đồng chỉ có 1 hợp đồng Nhỏ dựng sẵn. Chỉ vào thanh sức chứa, bấm "Nhận".
3. Xem đội tự nhận việc (giữ các bước cũ: chọn nhân viên, đặt GẤP, khen, gọi họp, đón khách).
4. Cuối ngày: đọc bảng tiền, thấy lương và tiền nhà bị trừ.
5. Màn thuê người: giới thiệu, chưa bắt buộc thuê.
6. Sáng ngày 2: 3 hợp đồng thật, người chơi tự chọn.

---

## 7. Những gì giữ nguyên

- **Nhân viên AI (MA-POCA, A\*, blackboard), mô hình đã huấn luyện, phần thưởng huấn luyện.** Nhân viên chỉ nhìn thấy danh sách việc trên bảng, không biết việc thuộc hợp đồng nào. Việc vẫn ra theo cùng kiểu (loại, độ khó, hạn, việc phụ thuộc), nên nhiều khả năng không phải huấn luyện lại.
- **Phần nghiên cứu Chương 3:** thử nghiệm 200 ngày so sánh FSM với MAS và khảo sát mù vẫn dùng cách ra việc tự động như cũ, nên số liệu không đổi.
- **Bản đồ, đồ hoạ, ngày đêm, khách đến Sảnh, giao diện chính.**

---

## 8. Những gì phải làm

| Phần | Nội dung |
|---|---|
| Hợp đồng | Sinh 3 hợp đồng mỗi sáng theo uy tín; đổi cách ra việc từ "kế hoạch ngày" sang "việc của các hợp đồng đã nhận" |
| Màn sáng | Thẻ hợp đồng, thanh sức chứa |
| Kinh tế | Lương, tiền nhà, thưởng/phạt hợp đồng, uy tín |
| Thắng / thua | Màn phá sản, màn kết thúc ngày 10 với số sao |
| Thuê người | Màn chọn ứng viên; bật thêm nhân viên vào văn phòng |
| Hợp đồng gấp | Thông báo giữa ngày có hẹn giờ |
| Tự lưu | Lưu cuối mỗi ngày, menu có nút "Chơi tiếp" |
| Hướng dẫn | Viết lại ngày 1 theo Mục 6 |
| Cân bằng | Cho máy tự chơi nhiều chiến dịch với nhiều cách chơi (không nhận gì, nhận hết, nhận vừa sức), chỉnh số tới khi: không nhận gì thì thua, nhận hết thì thua, chơi khéo thì 3 sao |
| Tài liệu | Cập nhật `KICH_BAN_GAME.md`, `HUONG_DAN.md`, đưa bản web mới lên |

---

## 9. Rủi ro cần kiểm tra trước

1. **Đội 4 người.** AI được huấn luyện với 6 đến 8 người. Phải đo xem đội 4 người còn phối hợp tốt không. Nếu kém rõ rệt thì cho bắt đầu với 6 người và giảm tiền ban đầu.
2. **Nhận quá tải.** Khi người chơi nhận vượt sức chứa, khối lượng có thể cao hơn mức cao nhất lúc huấn luyện (khoảng 1,45 lần ngày thường). AI có thể xử lý kém hơn bình thường; đó là hậu quả mong muốn, nhưng cần xem nó không làm game bị lỗi.
3. **Thời lượng.** 50 phút cho cả chiến dịch có thể dài với người chơi bản web. Nếu thử thấy dài, rút xuống 5 ngày (1 tuần) và hạ mục tiêu tiền.

---

## 10. Cần bạn quyết

- Chiến dịch **10 ngày** hay **5 ngày**?
- Bắt đầu **4 người** (cảm giác lớn dần rõ hơn) hay **6 người** (AI an toàn hơn)?
- Có giữ **hợp đồng gấp giữa ngày** không (thêm căng thẳng, nhưng thêm một thứ phải học)?
