# Đối chiếu chế độ Mech: bản gốc 4.9.18 và bản PC 0.13.0

Mỗi cơ chế dưới đây ghi rõ nguồn. Mục cuối liệt kê những chỗ còn phỏng đoán.

## Nguồn

| Ký hiệu | Nguồn |
| --- | --- |
| Bảng | 438 bảng cấu hình của bản 4.9.18 (build 760), cơ sở dữ liệu SQLite trong `Tu-lieu/DeviceImport/4.9.18/BlueStacks-760` |
| Gói | Bundle gốc: gói cài đặt, bộ tải thêm của game, và gói mech `Armor/0.1.1.1.zip` (479 tệp, 70 MB) |
| Client | Bản 4.9.18 đang chạy, chỉ xem, không bấm mua hay nhận gì |
| V1 | youtube JavlGU-orU4: Titan và Hunter chưa nâng cấp |
| V2 | youtube WjhQOoGO9bA: mech nhẹ, Fight for Energy |
| V3 | youtube Zp4gmePZYag: Hunter, Fight for Energy |
| V4 | youtube znFRRv6s2QA: Occupy ở Griffin, hai lần hiệp phụ (video chạy nhanh 1,295 lần) |
| V5 | youtube BD4aiQWNztM: trụ súng tự động |
| V6 | youtube -inIvaqPvwo, 8YhFdpxR4ZQ, sq0PG6OGges, z6zWtpV5jJk, XgaoshNaoHE, v1XO1tJ_P5A, x98g5XrMNJ4: loạt trận của AlphaSky |
| V7 | youtube ztqMgZ1vFjU: Dragon Strike mức khó, phần mech từ giây 497 đến 852 |
| Khác | youtube PgrEH4q-YdU, HGDy6NBcf0o, Oor1vbK2vds, fAbyykN0jeg, 6qj6L2T0rA0 |

## Sát thương

D là sát thương gốc, p hệ số bộ phận, f và b là khả năng chịu đạn và chịu nổ của tấm giáp, T sức xuyên, d độ dày giáp.

- Hết giáp: HP giảm `D·p·f`.
- Còn giáp, T ≥ d: HP giảm `D·p·f·0,75`.
- Còn giáp, T < d: HP giảm `D·p·f·0,3·T/d`.
- Còn giáp: AP giảm `D·p·f·(1 + 0,0038·(T − d))`.
- Vụ nổ bỏ qua giáp: HP giảm `D·b`, yếu dần theo khoảng cách từ tâm nổ tới chân mech.
- Hệ số bộ phận (Bảng `DamageCoefficient`): đầu 2,0; ngực và bụng 1,1; tay 1,05; chân 0,75.

Công thức do tôi khớp từ số đo, không phải mã nguồn của game. Mẫu đối chiếu:

| Vũ khí và mục tiêu | Đo được (AP / HP / HP khi hết giáp) | Công thức |
| --- | --- | --- |
| Gatling-3, D 63, T 35, Titan d 85 | 56,0 / 8,556 / 69,3 | 56,1 / 8,56 / 69,3 |
| Gatling-3, Hunter d 50 | 49,0 / 11,0 / 52,0 | 49,0 / 10,9 / 52,0 |
| Gatling-6, D 53, T 25, Hunter d 50 | 39,7 / 6,5 | 39,6 / 6,56 |
| Gatling-6, mech nhẹ d 35 | 69,0 / 15,2 / 70,86 | 68,2 / 15,2 / 70,9 |
| Mech Rifle, D 159, T 125, mech nhẹ d 35 | 286 / 160 / 213,2 | 286 / 160 / 213 |
| Mech Rifle T 110, d 60 | 129 / 82 / 109,2 | 130 / 82 / 109,2 |

Ở ba dòng cuối, khả năng chịu đạn f suy ra từ số đo khi hết giáp, nên cột đó không phải phép thử độc lập.

Khiên chắn theo hình học một tấm phẳng trước buồng lái. Mỗi viên trừ năng lượng bằng 0,6 sát thương rồi nhân khả năng chịu của khiên. Khiên có hiệu lực khoảng 0,5 giây sau khi bật.

## Thao tác vũ khí

| Việc | Số đo | Nguồn |
| --- | --- | --- |
| Bệ rocket nâng lên | 0,60 s | Gói (clip TakeIn), bốn loạt bắn trong video |
| Rocket đầu tiên, rồi mỗi quả | 0,80 s, cách nhau 0,20 s | Bốn loạt bắn trong video, Bảng |
| Bệ hạ xuống | 0,367 s | Gói (clip TakeOut) |
| Súng rút lên lại | 1,2 s | Gói (clip TakeIn của súng), Bảng `drawSpeed` |
| Kiếm bắt đầu chém | 0,42 đến 0,53 s sau khi bấm | Ba nhát chém trong video |
| Kiếm chạm mục tiêu | thêm 0,55 s | Như trên, Bảng |
| Súng trở lại sau nhát chém | khoảng 0,3 s | Như trên |

## Phản lực, năng lượng, hỏng hóc

- Còn lượt dự trữ thì lượt vừa dùng nạp lại ngay. Hết lượt mới chờ `recover` 1,5 giây rồi nạp 3,5 giây (V3, V2).
- Hồi sinh hoặc đổi mech bắt đầu với 30 % năng lượng, đầu trận thì đầy (video trận đấu).
- AP và HP không tự hồi. Vũ khí, chân, kỹ năng và buồng lái hỏng rồi tự sửa theo chỉ số `repairSpeed` (Bảng, V1).
- Trụ súng: ném ra bay 30 đến 35 m/s, khoá mục tiêu ở 45 m, bắn 2 giây nghỉ 0,5 giây. Chủ đứng trong vòng 10 m thì mất 5 năng lượng mỗi giây và trụ hồi máu (Bảng `Battery`, V5).

## Chế độ chơi

- **Occupy:** phần trăm của phe giữ tăng đều kể cả lúc tranh điểm. Điểm chỉ đổi chủ khi vạch chạm đầu bên kia. Hiệp phụ bắt đầu ở 99 %, thanh thời gian rút từ 8 về 5 giây và cộng dồn trong hiệp (V4, Bảng).
- **Energy Taken:** nhặt mất 1 giây, mang tinh thể cộng 10 % AP và HP, khoá phản lực. Phải có tinh thể nhà mới ghi điểm. Sau khi ghi, cả hai tinh thể trở lại sau 30 giây (V2, V3).
- **Cửa xuất phát:** đóng trong 15 giây đếm ngược mỗi hiệp, mở khi bắt đầu. Mỗi hiệp mở đầu bằng màn chọn mech (video trận đấu).
- **Sau khi bị hạ:** camera lùi về 10 m, quay sang kẻ hạ gục sau 3 giây, sau 5 giây hiện màn chọn mech. Trong Hunt chuyển sang xem đồng đội (Bảng `Mech`, video trận đấu).
- **Bảng điểm:** 10 điểm mỗi mạng, cộng điểm chuỗi theo bảng `ComboKill`, cộng điểm mục tiêu. Số S nhận được là một phần năm tổng điểm, làm tròn lên (bốn trang kết quả trong video).
- **Đội hình:** mỗi bên bốc ngẫu nhiên không trùng từ đủ tám loại mech.

## Dragon Strike

- Mech cho mượn 211101: AP 500, HP 5000, Gatling-3 A04, Rocket-12 (Bảng). Mech riêng là lựa chọn thêm của bản PC.
- Chuỗi hạ gục cộng sát thương 5, 10, 15, 20 % ở 10, 20, 30, 40 mạng (Bảng `ComboKill`). Thời gian giữ chuỗi 20, 25, 30 giây theo mức dễ, vừa, khó (Bảng `PVERule`).
- Lời thoại tiếng Anh lấy nguyên từ bảng `configsde3`.
- Trình tự (V7): con cuối chết, 1,5 giây sau hiện câu thứ nhất, 6,5 giây sau hiện "Reptile… Die!!!", phim 11,7 giây, dòng WARNING, thanh máu của rồng. Rồng gục thì nổ ngay, chữ VICTORY hiện sau 1,4 giây.
- Tỉ lệ bản đồ là 0,5 đơn vị cho một mét. Các bản trước dùng 0,43 cho điểm sinh quái, nay đã sửa.

## Hình ảnh

- **Mô hình:** 80 súng và kiếm góc nhìn thứ nhất, 44 mô hình cầm tay, 13 lớp sơn, 8 huy hiệu và các buồng lái lấy từ gói mech gốc.
- **Màu:** client dựng hình trong không gian tuyến tính. Bản PC nay cũng vậy. Bốn màu sơn đo trên video lệch dưới 1 %.
- **Góc nhìn:** 45 độ (prefab `fpsrole/m01`). Giải ngược từ hai khung hình video ra 46,0 ± 0,6 và 45,2 ± 0,2 độ.
- **Vật liệu bản đồ:** mỗi phần dùng đúng kiểu shader gốc. Dữ liệu nằm trong `Logs/StageLooks760.json`.
- **Ánh sáng bản đồ:** nhiều light map của 4.9.18 không khớp UV của mesh nên có mảng đen. Tôi nướng lại các phần hỏng bằng chính đèn trong scene gốc: Powerstation 20 %, Command Post 39 %, Frontline Post 46 %, Repair Center 31 %, Griffin 22 %, Griffin CTF 19 %, Lava Base 83 %. So với V6 ở Frontline Post, sàn lệch 1 %, phần lớn vật thể sát 1. Dữ liệu trong `Logs/StageLight760.json`.
- **Sương mù:** Command Post từ 10 đến 350 m theo tệp scene. Lava Base từ 0 đến 300 m, màu khớp V7.

## Còn phỏng đoán

Những điểm này chưa có bằng chứng đủ chắc:

- Độ giảm sát thương theo tầm (đường thẳng), lực EMP, năng lượng hồi ×0,8, lượng máu trụ súng hồi 50 HP/s, độ lệch của đạn 40 mm.
- Phạt 10 % chỉ số khi mech hỏng dưới 70 %, thời gian khoá nhặt tinh thể khoảng 5 giây, ý nghĩa các giá trị `MechFlag` còn lại.
- `Hit_pause` và `Savetime` hiểu theo tên. Ba bản đồ Hunt giữ mech đứng yên lúc đếm ngược.
- Xác mech còn 4,5 giây, vụ nổ thứ hai sau 1,05 giây, vị trí camera nhìn kẻ hạ gục.
- Hỗ trợ tính trong 10 giây, giao tinh thể 10 điểm, giữ điểm 0,37 điểm mỗi giây. Vàng và kinh nghiệm khớp từ bốn trang kết quả, mức thua chia theo bảng.
- Cấp độ trang bị của máy, chiến thuật của máy, đòn đánh và dấu cảnh báo trên đất của rồng, màu da quái.
- Hồi sinh trong Dragon Strike luôn 10 giây theo bảng. Một video mức khó cho thấy 18 đến 20 giây.
- Phòng chờ trận: chọn chế độ, bản đồ và nút đổi mech là phần thêm cho PC.

Những phần không có trong gói cài đặt nên phải dựng thay:

- Khiên cầm tay, trụ súng, mìn A02 và các hòm vật phẩm: dựng theo hình trong video.
- Hiệu ứng trúng giáp, nổ bom mech, tia lửa đầu nòng của bốn loại súng: dùng hiệu ứng gốc gần nhất.
- Bốn ảnh biểu tượng súng và kiếm đời II: vẽ từ mô hình gốc theo đúng khung của ảnh đời I và III.
- Bốn ảnh huy hiệu dùng chính hoạ tiết huy hiệu. Vài ảnh lõi mech dùng chung một ảnh.
- Con quái bay: tô lại màu từ mô hình cùng họ.
- Không tìm thấy video nào quay Command Post trên bản mới.
