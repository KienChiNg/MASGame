# Pixel-art văn phòng (nguồn: Habblaud, giấy phép MIT)

Toàn bộ hình trong thư mục này được xuất từ dự án **Habblaud** của Márcio Junior
(https://github.com/marmottajr/habblaud, commit `faa1a01`), phát hành theo giấy phép MIT (xem `LICENSE.txt`).

- `Characters/`, `Furniture/`, `Floors/`, `Walls/`, `Rugs/`, `Icons/`: sinh từ code vẽ thủ tục
  `client/src/art/**` bằng script export riêng (chạy hàm gốc, không chỉnh sửa hình).
- `WallArt/`: copy nguyên từ `client/public/assets/art/` (tranh và poster).
- Không dùng logo, tên thương hiệu hay biển hiệu (`assets/brand/`) của Habblaud.

Quy ước: 1 tile = 16 px (Pixels Per Unit = 16). Pivot của nhân vật và đồ đạc là điểm chạm sàn,
lấy từ các file `_*.json` đi kèm.

## Bổ sung: cảnh ngoài trời và giao diện
- `Resources/Outdoor`, `Resources/UI`, `Resources/Decor`: xuất từ Habblaud (MIT) bằng `Tools/HabblaudArtExport/export-outdoor.ts`; bố cục ngoài trời viết lại cho văn phòng của MASGame. Biển hiệu "VP" và một số icon (tạm dừng, mặt trăng, cà phê...) vẽ mới.
- Các file C# sau viết lại theo mã nguồn Habblaud (MIT): `Visual/CameraFit.cs` (camera.ts), `Visual/DayNight.cs` (daylight.ts, lighting.ts), `Visual/RoomDecor.cs` (corridor.ts), `UI/WorldOverlay.cs` (overlay.ts), `UI/GameHUD.Panels.cs` và `UI/GameHUD.Drawer.cs` (styles.css, drawer.ts).
- Không dùng tên và logo Habblaud.
- Font tiêu đề VT323: SIL Open Font License, xem `Assets/Resources/Fonts/VT323-OFL.txt`.
