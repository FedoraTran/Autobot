# Đối chiếu chế độ Mech: bản gốc 4.9.18 và bản PC 0.16.0

Khác với các bản trước, phần lớn luật dưới đây đọc thẳng từ mã của client 4.9.18 (build 760), không còn đo từ video. Tên trong ngoặc là lớp và hàm của client. Mục cuối liệt kê những chỗ còn phỏng đoán.

## Mới trong 0.16.0

Bản này làm lại đường đạn, trúng đạn, vụ nổ và sửa các kỹ năng.

- **Trúng đạn:** mỗi bề mặt một hiệu ứng riêng như client chọn: gai lửa và khói trên tường, lưới lục giác xanh trên giáp, mưa tia lửa trên thân máy.
- **Đầu đạn:** pháo 90 và 120 mm bay vồng rồi rơi và kéo vệt khói trắng. Lựu pháo bắn ra quả cầu điện. Đạn 23 và 37 mm là vệt sáng ngắn.
- **Vụ nổ:** mỗi họ súng một vụ nổ riêng thay cho một kiểu dùng chung, và mỗi vụ tồn tại đúng một giây.
- **Lửa nòng:** năm kiểu theo họ súng, có khói đầu nòng.
- **Kỹ năng:** tàng hình, bay và khiên tắt ngay khi bấm lần hai. Bản cũ không cho tắt tàng hình.
- **Mìn:** đặt tới chỗ đang ngắm, có đèn phân biệt hai phe và bắn phá được.
- **Bảng điểm:** giữ Tab rồi lăn chuột để xem đội địch. Danh sách chỉ hiện năm hàng một lúc.
- **Âm thanh:** bỏ tiếng "tích" của nút khi dùng phản lực, kỹ năng và kiếm.

Xem mục [Kỹ năng](#kỹ-năng) và [Đường đạn, trúng đạn và vụ nổ](#đường-đạn-trúng-đạn-và-vụ-nổ).

## Nguồn

| Ký hiệu | Nguồn |
| --- | --- |
| Mã | Mã chương trình của client 4.9.18 (thư viện il2cpp trong gói cài đặt) |
| Bảng | 438 bảng cấu hình của bản 4.9.18 trong `Tu-lieu/DeviceImport/4.9.18/BlueStacks-760` |
| Gói | Bundle gốc: gói cài đặt, bộ tải thêm của game và gói mech `Armor/0.1.1.1.zip` |
| Ep7 | youtube v1XO1tJ_P5A: Mech Team ở Frontline Post |
| Ep24 | youtube NuXK9J-8ROA: Occupy ở Powerstation |
| Ep6 đến Ep34 | Loạt video của kênh AlphaSky, 2022 đến 2023: 29 trận một chọi một, có cả bảng kết quả. Đọc từng khung hình để tính điểm, vàng, EXP và tốc độ chiếm cứ |
| Ep10, Ep13, Ep17, Ep23 | youtube xPjQxcYjmiU, UV9kJhUwxGY, qIxe4fFIlqQ, dGSzTwkU5VA: Occupy |
| Ep14 | youtube kSi41XHikEQ: Hunt, địch chiếm căn cứ ở giây 84 đến 96 |
| Ep15, Ep19, Ep26 | youtube XgaoshNaoHE, zdkxk57fOVc, fkKBzMdmqWY: tinh thể |
| Ep30, Ep31 | youtube Wv6xxiuSkQA, q5Duk8KVx1A: Occupy ở Griffin |
| Ep34 | youtube sq0PG6OGges, năm 2023 |
| Rồng 1 | youtube ztqMgZ1vFjU: Dragon Strike mức khó, giây 497 đến 908, năm 2022, có cả thẻ thưởng và bảng kết quả. Có nhạc phủ lên nên chỉ dùng để xem hình |
| Rồng 2 | youtube uIOk3ghnHEM: hai trận, mức dễ (giây 318 đến 634, có thẻ thưởng) và thường (giây 930 đến 1371), tháng 3 năm 2023, còn nguyên tiếng game |
| Rồng 3 | youtube wdVfLOgcwTk: Dragon Strike mức khó chơi một mình, client tiếng Việt, năm 2021 |
| Đạn 1 | youtube JavlGU-orU4, 720p: Titan với pháo 90 mm (giây 120 đến 245), đạn 23 mm (giây 486) và 37 mm (giây 447) |
| Đạn 2 | youtube kBsmFxkWK6Y, 720p: lựu pháo điện, từ giây 49 và 205 |
| Đạn 3 | youtube D6azNqIl_Tk, 1080p: súng săn bắn vào giáp và thân máy, giây 161 đến 163 |
| Đạn 4 | youtube D_b1nks1UUc, 720p: loạt tên lửa từ giây 65 |
| Đạn 5 | Ep25 (youtube 8YhFdpxR4ZQ) và Ep31, 2400 x 1080: trúng nền, trúng tường, trúng giáp, từng khung hình |
| Khác | Các video đã dùng cho [bản 0.13.0](Mechanics-0.13.0.md) |

Khi mã và số đo cũ khác nhau, tôi theo mã.

## Thân mech và di chuyển

- **Kích thước:** cao 5,5 m, bán kính 1,5 m, mắt ở 4,6 m, mech nặng 5,0 m.
- **Chạy:** tăng tốc, giảm tốc và đổi hướng theo `Warrior.UpdateAccDec`. Nửa bước đầu giữ hướng ban đầu. Mang tinh thể thì chạy 90 %.
- **Địa hình:** trọng lực 10, không tự dính sàn, dốc trên 37 độ đẩy ra 1 m/s, rơi tối đa 0,5 m mỗi khung hình.
- **Chân hỏng:** không đi được và không phản lực được.
- **Phản lực:** đi theo hướng đang chạy, đứng yên thì theo hướng nhìn. Hết lực thì dừng hẳn. Bấm lần nữa khi đang phản lực thì bắt đầu lại.
- **Bay:** thời gian bằng `boostActiveTime` cộng năng lượng chia mức hao. Mắt nhấp nhô 7 cm.
- **Khiên và tàng hình:** đổi tốc độ, không sinh nhiệt.

## Súng và kiếm

- **Theo tầm:** đủ sát thương tới tầm hiệu quả, giảm thẳng tới mức tối thiểu ở tầm tối đa, xa hơn thì bằng 0 (`AttackProperty.SetGun`).
- **Tâm ngắm:** mỗi phát nở thêm, thu lại theo bảng `Gun`. Đứng và chạy dùng hai bộ số. Phản lực, bay hoặc giơ khiên thì nở hết cỡ.
- **Giật:** mỗi phát đẩy góc nhìn và chỉ hồi khi nhả cò.
- **Nhiệt:** quá nhiệt thì khoá súng tới khi nhiệt xuống dưới mức riêng của từng khẩu, từ 7 đến 30 %.
- **Kiếm:** chỉ trúng một địch đầu tiên trong tầm. Lệch dưới 5 độ trúng đầu, dưới 15 trúng ngực, dưới 25 trúng bụng, còn lại trúng chân (`ClientManager.IsAlarmEnemy`).
- **Tên lửa:** quả đầu rời bệ ngay khi bệ lên xong, các quả sau theo `rocketFreq`.
- **Trụ súng:** quét 90 độ mỗi giây, bắn theo loạt, ngắm lệch trong nửa chiều cao mục tiêu.

Công thức sát thương lên giáp vẫn là công thức khớp từ số đo của bản 0.13.0, vì máy chủ mới là nơi tính.

## Kỹ năng

- **Bật tắt:** đang bay, giơ khiên hay tàng hình thì bấm lần nữa là tắt ngay và giữ phần năng lượng còn lại (`MechaSettings.OnSkill`). Đủ mức năng lượng khởi động thì bật lại được liền. Chỉ nhát kiếm đang chém mới khoá nút (`AMelee.get_Locked`).
- **Tàng hình và phản lực:** dùng chung được. Hết tàng hình thì rút súng ra lại (`Warrior.MechFadeEnd`). Tắt sớm thì tiếng ngân vẫn kéo dài hết thời gian năng lượng ban đầu, như trong mã gốc.
- **Mìn đất:** đặt xuống nền dưới tâm ngắm, xa nhất 25 m, lệch ngẫu nhiên tối đa 1 m (`AMine.CanDistribute`, `Mine.install`). Ngắm vào tường hay quá xa thì báo "Unable to install or out of range" và không mất năng lượng.
- **Mìn bay:** sáu quả rải ngẫu nhiên trong nửa trên của quả cầu bán kính 5 m quanh chân máy (`AMine.Distribute`). Bản cũ xếp thành vòng tròn đều.
- **Đèn phân biệt:** client gắn hai đèn xanh lá `P_Mine` cho mìn phe mình và để trơn mìn địch (`AMine.OnSideChanged`). Đèn đỏ của mìn địch là phần thêm theo yêu cầu, không có trong bản gốc.
- **Phá mìn:** mìn là vật có máu (`AHPItem`). Một viên đạn trúng, hoặc vụ nổ của pháo và tên lửa ở gần, là phá được mìn địch.

## Đường đạn, trúng đạn và vụ nổ

### Đạn thường

- **Trúng ngay:** súng trường, súng săn và Gatling không có đạn bay. Trúng hay trượt tính ngay lúc bóp cò (`AGun`).
- **Dấu trên cảnh:** client dò riêng bức tường hay nền trên đường ngắm, hết tầm súng, kể cả khi viên đạn đã trúng một mech đứng trước. Mỗi phát nhiều nhất 6 dấu, dù súng săn có 8 hay 12 viên. Dấu gồm lỗ đạn 0,2 m trong một giây và `P_JijiaHit` dựng theo mặt tường (`AAmmo.SpawnBulletHole`).
- **Vệt sáng của người khác:** bay 110 m trong 0,3 giây rồi biến mất, không dừng ở chỗ trúng (`AAmmoTrail.Trigger`).
- **Súng của chính mình không có vệt sáng:** `AAmmo.Trigger` bỏ qua khi bắn từ buồng lái. Các video cũng không có.
- **Công tắc "Bullet Trail":** client có mục này (`GameOptions.BulletTrail`) và mặc định tắt. Khi tắt, đạn của người khác không để lại vệt lẫn dấu trên tường. Ở đây nằm trong bảng Record, phím Esc.
- **Trúng mech:** còn giáp thì `P_JiJiaHujiaHit`, hết giáp thì `P_JiJiaHit01`, trúng khiên thì `P_JJShieldHit01`, quay về phía người bắn (`TipInjure.GetHitFX`). Không vẽ trên mech của chính mình. Sát thương nổ hiện ở độ cao 3 m. Quái trong Dragon Strike dùng `P_HitMetal`, vì bảng `Role` ghi `metal` là 1.

### Đầu đạn

| Họ súng | Tốc độ | Đường bay | Đầu đạn | Vụ nổ | Tầm nổ |
| --- | --- | --- | --- | --- | --- |
| Pháo tự động 23 mm | 300 m/s | thẳng | bi xám, vệt sáng ngắn | `P_JipaoBomb01` | 6 m |
| Pháo tự động 37 và 40 mm | 250 m/s | thẳng | bi xám, vệt sáng ngắn | `P_JipaoBomb` | 7 m |
| Pháo 90 mm | 190 m/s | vồng | bi xám, vệt khói trắng | `P_RpgBombHigh` | 10 m |
| Pháo 120 mm | 230 m/s | vồng | bi xám, vệt khói trắng | `P_RpgBombHigh` | 10 m |
| Lựu pháo (Tesla) | 120 m/s | thẳng | quả cầu điện | `P_ElectricBallBOMB` | 7 m |
| Tên lửa | 150 m/s | thẳng | bi xám lớn, vệt khói trắng | `P_HuojiandanBomb` | 10 m |

- **Điểm bắn:** đầu đạn rời nòng và hướng tới điểm của cảnh dưới tâm ngắm, tối đa 100 m. Đạn pháo không hề tản, dù tâm ngắm đang nở rộng (`ACannon.GetSendDir`). Bản cũ cho tản như súng thường.
- **Đạn vồng:** hướng bắn nâng thêm 0,015 rồi rơi với trọng lực 9,8 m/s² (`ACannon.Send`, `PhysicsManager`). Ở 57 m, đạn 90 mm bay cao hơn đường ngắm khoảng 0,4 m. Bản cũ dùng một đường cong tự đặt.
- **Ngòi nổ:** đạn pháo tự nổ sau 1,5 giây, tên lửa sau 2 giây.
- **Thời gian vụ nổ:** đúng một giây rồi biến mất, kể cả khi khói còn dày (`AProjectile.PresentBlast`). Đạn 1 cho thấy đúng như vậy ở giây 140,4 đến 141,4.

### Lửa nòng

Bảng `Gun` chia năm kiểu: 19 cho súng săn, pháo và lựu pháo, 20 cho súng trường, 21 cho Gatling, 22 cho tên lửa, 23 cho pháo tự động.

### Phần dựng lại

Không gói nào đã cài chứa các hiệu ứng trên. Tôi dựng lại bằng ảnh gốc còn trong gói:

- **Giữ đúng số gốc:** các mảnh `GrenadeBomb09` và `RpgBombHigh04` nằm sót trong `dynamic/p_12th_01`, hai mảnh `XuanfuBomb02` trong `preload/fightpreload`. Chúng cho thời gian sống, cỡ, số hạt và đường cong của cầu lửa 37 mm, các vệt lửa của pháo 90 mm và mìn bay.
- **Chỉnh theo khung hình:** mọi con số khác. Bốn hình nhỏ do tôi vẽ vì không còn bản gốc: gai lửa, vành cầu điện, dải khói và cụm lục giác ghép từ `T_JiJiaShieldGai003`.

## Giao diện trong trận

- **Bắn trúng:** dấu trúng hiện 0,5 giây, trúng buồng lái dùng dấu đỏ (`FrontSight`).
- **Bị bắn:** dấu chỉ hướng hiện trong 0,1 giây, giữ 0,6 giây, mờ trong 0,4 giây. Mất hơn 50 đến 60 máu thì dùng dấu lớn.
- **Thanh máu:** nháy, đổi dần và đổi màu theo mã, dưới 25 % thì đỏ.
- **Thanh "Invincible Time" sau khi hồi sinh:** đã bỏ. Mã 4.9.18 chỉ gọi nó cho người không lái mech (`ClientManager.AvoidDamage`). Hai video năm 2023 (Rồng 2, Ep34) cũng không có, còn các video 2017 đến 2022 thì có. Năm giây bất tử vẫn giữ.
- **Tên kỹ năng:** lấy từ bảng `Item` như client. Bảng `MechSkill` tôi dùng trước đây có 12 tên cũ, ví dụ "PVE Rocket-12" thay vì "Rocket-12 Destroy".
- **Ra-đa:** bán kính 120 m. Địch chỉ hiện khi ở trước mặt và không bị tường che.
- **Bộ phận hỏng:** biểu tượng sáng và tắt mỗi 0,5 giây.
- **Huy hiệu hạ địch:** bật lên trong 0,3 giây, giữ 1,7 giây.
- **Bảng điểm:** vị trí từng cột đo ở Ep34, giây 349,45. Chữ của mình màu xanh (`ScorePersonItem`).
- **Bảng khi bị hạ:** tên, cấp, danh hiệu và số huy chương vàng, bạc, đồng, như Ep34.
- **Cửa sổ tạm dừng:** công tắc và nút ở đúng chỗ của cảnh gốc (Ep34, giây 349). "Lens Shift" làm mượt góc nhìn: cứ 1/60 giây thì đi nửa quãng còn lại, mặc định tắt (`TouchRotator.OnLerpRotChanged`). "report" và "Vote" cần máy chủ, nên chỉ hiện câu "You don't have permission." của client.
- **Bảng của Dragon Strike khi tạm dừng:** năm hàng, huy hiệu hạng 1 đến 4, mạng hạ, điểm và số lần hồi sinh, không có hai dải ALLIES và REBELS (`ScorePanel.OnEnable`).
- **Bảng kết quả:** tab "Mech Details" liệt kê cả đội hình với "+EXP" của trận, thanh EXP và độ bền (`MechRewardForm.RefreshMechs`).
- **Khi bị hạ:** camera lùi 4 m trong 0,25 giây, đứng 2 giây rồi bay tới trước mặt kẻ hạ mình. Xác nổ sau 0,7 giây.
- **Sảnh:** mech đổi thế sau mỗi 5 đến 12 giây.

- **Hiệu ứng hạt của giao diện:** nút START, nút cửa hàng, con trỏ chiếm cứ, thanh hiệp phụ, thanh căn cứ, tinh thể đang nhặt, cúp ghi điểm, bảng hồi sinh, thẻ thưởng, cửa sổ lên cấp và cửa sổ nhận quà chạy bằng 26 prefab gốc. Chúng chỉ sáng đúng lúc client bật, ví dụ đèn trên con trỏ chỉ sáng khi phần trăm của phe đó đang tăng (`MechaOccupyScoreBoard`).

## Màu và chữ

- **Màu:** engine gốc không giải mã sRGB cho màu của hình và chữ, nên chúng sáng hơn. Chữ START trong ảnh chụp từ client là (133, 109, 82). Tính theo luật này ra (139, 108, 85), còn bản trước vẽ (66, 42, 22).
- **Chữ trong danh sách cuộn** là ngoại lệ. Shader `Unlit/Dynamic Font (SoftClip)` nâng màu lên luỹ thừa 2,2, nên màu hiện đúng bằng số trong bảng. Chữ "LV.7" ở Hangar đo được (187, 208, 112), theo luật là (178, 212, 102). Cùng màu đó ở phòng chờ, ngoài danh sách, đo được (223, 236, 171). Các số lệch nhẹ vì iPhone lưu ảnh chụp theo chuẩn Display P3.
- **Thẻ (tab):** màu chữ và viền của trạng thái thường và đang chọn lấy từ `UIImageButtonAttachment`.
- **Độ bền:** xanh từ 90 %, vàng từ 30 %, cam khi còn dưới 30 %, đỏ sẫm và chữ "Damaged" khi hết (`MechaManager.RefreshDurableUI`).
- **Chữ:** màu, viền, bóng và chuyển màu của 398 nhãn lấy từ cảnh gốc. Bóng cách chữ theo cỡ chữ (`UIFont`), và chữ có bóng thì tối hơn (`UILabel.OnFill`).
- **Chuyển màu:** bản trước vẽ ngược đầu và chân chữ. Số sát thương chí mạng giờ trắng ở trên, đỏ cam ở dưới như Rồng 2.

## Tranh mech

- **Thẻ chọn mech** dùng tranh gốc (`role/<tên>_bust`), không còn dựng từ mô hình 3D. Tôi so tranh với khung hình của Ep34 và youtube gpXDsHxml4o để lấy tỉ lệ và chỗ cắt, độ khớp 0,93 đến 0,99.
- **Ảnh vuông** ở hàng đồng đội, lúc đếm ngược, trong bảng điểm và bảng kết quả là cùng tranh đó. Mech đời 1 đứng trước núi tuyết, mech đời 2 trên nền xanh lá, như Siren KE-II trong Ep24 ở giây 205.
- **Góc thẻ I và II** là hình gốc `Icon_Generation`.
- **Thẻ ở Hangar:** độ mờ, màu và vị trí của thẻ chưa mở lấy từ `MechaListItem.UpdateState`.

## Thẻ EXP và sơn

- **Cửa sổ "Select MagCard"** dựng theo cảnh gốc `MechExpFillDlg` và mã của nó: chọn số thẻ, xem trước cấp, đổi mech. Giữ nút + hoặc - thì sau 0,4 giây nó tự lặp, nhanh dần tới 20 lần một giây. Chọn quá số thẻ đang có thì số chuyển màu cam, và bấm "use" sẽ hỏi mua phần thiếu bằng kim cương.
- **Sơn cộng chỉ số** (bảng `MechPaint`, chữ 6403 đến 6405): City Camo và Metal Camo cộng 10 độ bền chân, NT Coating cộng 2 độ dày giáp, huy hiệu Evil Power và Devotion cộng 10 làm mát súng. Client chỉ hiện chữ, phần cộng do máy chủ tính. Tôi cộng vào đúng cột cùng tên của bảng `MechParts`.
- **Cách trả:** sơn có sẵn là vật phẩm 70 kim cương. Ba lớp "X" và sáu huy hiệu pha từ nguyên liệu và bình sơn theo bảng (`checkCanPaint`), ví dụ City Camo cần 4 Curing Agent, 2 X-Solution, 6 Spray Gun và 2 bình màu.

## Tài khoản

- **Cấp:** 130 cấp với huy hiệu và số EXP của bảng `Rank`. Từ cấp 25 lên 26 cần 45.139 EXP. EXP của mọi trận cộng vào đây. Trước bản này "LV.25" và thanh EXP là hình cố định.
- **Thanh EXP:** không bao giờ ngắn hơn 15 % (`UserInfo.Render`).
- **Lên cấp:** cửa sổ "Lvl Up" với huy hiệu mới và tiếng `Rank_Upgrade` (`LevelUpDialog`), mở sau khi đóng các bảng của trận.
- **Máy chơi cùng:** tên, ảnh và cấp bốc từ bảng `RobotDesc`, như trận offline của chính client (`OfflineAssist.RandomPrototype`). Tôi chỉ lấy người từ cấp 20, vì chế độ Mech mở ở cấp đó.
- **Sảnh trận:** cấp, danh hiệu, hai loại mech hay dùng nhất và bốn hàng "Waiting Teammate" theo ảnh chụp từ client.

## Chế độ chơi

- **Ghép trận ngẫu nhiên:** nút Random Match bốc theo trọng số của bảng `GameReward`: Occupy và tinh thể 200, Hunt 100, Mech Team 20. Hunt ở Command Post và Mech Team ở Command Post có trọng số 0, nên chỉ vào được khi tự chọn.
- **Cửa phòng xuất phát:** trượt đều trong 1 giây.
- **Mở điểm Occupy:** điểm mở ở giây 25. Tiếng đếm bắt đầu ở giây 20 (Ep24: 20,0), chữ báo hiện 4,5 giây.
- **Con trỏ Occupy:** đi liền từ đầu phe giữ qua giữa sang đầu kia (Ep31).
- **Tốc độ chiếm:** một mech đẩy con trỏ 12 % mỗi giây: 8,3 giây cho điểm trống, 16,7 giây cho điểm địch đang giữ. Đo trên từng khung hình của Ep30 và Ep17: 14,8 và 14,7 điểm ảnh mỗi giây trên nửa thanh dài 122,8, tức 0,120. Mỗi mech thêm cộng 20 %, tối đa ba mech. Bản trước hiểu số 12 là số giây nên chậm hơn.
- **Trúng đạn:** ngừng chiếm 2 giây (Ep14, giây 91,0 đến 93,3).
- **Bỏ điểm giữa chừng:** con trỏ đứng yên 5 giây rồi tự chạy về với tốc độ của một mech (Ep31: địch chết ở giây 180,3, con trỏ chạy từ 185,3 đến 200,3). Phe giữ điểm bước vào vòng thì nó về ngay.
- **Căn cứ Hunt:** mất 3 % mỗi giây ngay từ giây đầu, 33 giây cho một mech, 18,5 giây cho ba mech. Command Post là 2,2 %. Địch bỏ đi quá 5 giây thì căn cứ đầy lại ngay lập tức (Ep14, giây 102). Bản trước bắt chiếm bệ trước rồi mới rút máu trong 50 giây, nên thua căn cứ chậm hơn nhiều.
- **Tinh thể:** giữ nút 1 giây để nhặt, người vừa đánh rơi phải chờ 3 giây. Dấu người mang hiện với đối thủ sau 6 giây.
- **Tỉ số tinh thể "0/3":** đứng cách tâm 157 đơn vị như Ep15 và youtube Zp4gmePZYag. Cảnh gốc ghi 168, nhưng ở đó chữ đè lên biểu tượng mech đầu tiên.
- **Lúc gấp:** còn dưới 30 giây hoặc một phe quá 80 % thì đổi nhạc (`UrgentMoment`), chỉ ở Occupy và Hunt.

## Điểm, vàng và EXP

Máy chủ gốc tính các số này. Tôi tìm công thức từ bảng kết quả của 29 trận một chọi một (Ep6 đến Ep34), chín bảng điểm giữa trận, và năm trận năm chọi năm: youtube Zp4gmePZYag và WjhQOoGO9bA (tinh thể), td0i24S5TK0, znFRRv6s2QA và A23S2VoOLRY (Occupy).

**Điểm trận:**

| Việc | Điểm | Bằng chứng |
| --- | --- | --- |
| Hạ một mech | 10, cộng 1, 2, 4, 6, 8, 10, 14, 16, 20 theo chuỗi | bảng `GameReward`, khớp mọi trận |
| Hỗ trợ | 5 | sáu người thua của ba trận: 36, 61, 81, 122, 45 và 12 điểm |
| Thắng một hiệp Occupy hoặc Hunt | 30 cho cả đội | td0i24S5TK0: 0 mạng, 2 hỗ trợ, 80 điểm. Hunt thắng 3:0 với 3 mạng luôn là 123 |
| Mỗi giây đẩy con trỏ của điểm chưa phải của mình | 1 | điểm trống 9, điểm của địch 17: Ep8 có 9 + 9, Ep10 có 9 + 17 |
| Mỗi giây giữ điểm khi có địch trong vòng, trừ 2 giây sau khi trúng đạn | 1 | Ep30, Ep31 |
| Kéo con trỏ về | 0 | Ep8, Ep24 |
| Đưa một tinh thể về | 10 cho cả đội, thêm 20 cho người mang | tỉ số 1:0 cho người không mang 45 điểm, 2:0 cho 55 |
| Trả tinh thể của phe mình | 15 | Ep15, và một người thua của WjhQOoGO9bA |
| Thắng trận tinh thể | 50 khi đủ ba tinh thể, 35 khi hết giờ | Ep15, Ep19; hai trận năm chọi năm |

**Vàng và EXP của trận thắng**, với T là số giây từ lúc mở cửa hiệp đầu đến hết trận (tính cả giờ nghỉ, nhiều nhất 304). Người vào muộn chỉ được phần thời gian có mặt.

- EXP = 300 × T / 600 + EXP hạ địch.
- Vàng = 280 × T / 600 + một phần ba EXP hạ địch.
- EXP hạ địch: 10 cho mỗi mạng, từ mạng thứ tư mỗi mạng kém mạng trước 0,31, và 0,25 cho mỗi hỗ trợ.
- Mech Team nhân phần thời gian với số mạng của đội chia 30.

280 và 300 là số của bảng `GameReward`. Công thức khớp cả 31 trận thắng đọc được, sai nhiều nhất 1 đơn vị. Ví dụ Ep31: 231 giây, 5 mạng, video ghi 123 vàng và 164 EXP. Bài kiểm `MechanicsChecks` tính lại đủ 31 trận này.

**Trận thua:** chỉ có một bảng (znFRRv6s2QA: 10 mạng, 143 điểm, 77 vàng, 125 EXP, 15 xu S). Nó khớp khi dùng cột `passReward` 150/150, nhân EXP hạ địch với 0,785, và tính xu S bằng 10 % điểm thay vì 20 %.

## Huy chương

Bảng `Medal` có 17 huy chương của trận mech (số 25 đến 41): ba bậc Senior, Elite, ACE cho mỗi hạng mech khi hạ 5, 10, 15 địch, và tám kỳ tích như Eye for An Eye, Close Call, Invulnerable. Mỗi huy chương mở một trang riêng sau trận (`GetMedalDialog`), rồi mới tới bảng kết quả, tất cả ở trong sảnh như bản gốc.

Hình của chúng chỉ được tải khi chơi và không còn trên máy chủ. Bốn cái có trong video (Ep13, Ep31, Ep33, Ep34) được vẽ lại bằng hình học, màu và vị trí tranh đo ngay trên khung hình. Mười ba cái còn lại theo cùng khuôn và là phỏng đoán.

## Dragon Strike

Mốc thời gian đo từng khung hình ở cả hai trận của Rồng 2, tính từ lúc hạ con quái cuối:

| Giây | Sự kiện |
| --- | --- |
| 1,55 và 7,6 | Hai câu thoại, mỗi câu 5 giây |
| 11,55 | Màn hình tối dần trong 1 giây, đen 2,5 giây |
| 15,05 | Phim rồng chạy từ khung đầu, đúng tốc độ gốc. Rồng phun lửa ở giây 6,5 của phim, theo clip `Begin` |
| +8,52 | Phim bị cắt, buồng lái sáng lại trong nửa giây. Chỗ đứng, hướng nhìn và chuỗi hạ giữ nguyên |
| +1,05 | Rồng ra đời: bảng WARNING 2 giây và còi (`ClientManager.SignBoss`) |
| +1,4 | Thanh máu rồng hiện. Trống 1 giây, rồi mỗi lớp trong 5 lớp đầy trong 0,4 giây (`BloodBar.Filling`) |

Bản 0.13.0 che mất 3,2 giây đầu của phim, chạy phim chậm sai tốc độ và quay mặt phi công về phía rồng.

### Rồng

- **Đường bay:** 29 đường gốc, đòn cách nhau `cdTime` tính từ lúc ra đòn trước.
- **Đòn:** cầu lửa, phun lửa, cào, cột lửa và gọi quái, với tầm, góc, nhịp và sát thương của bảng `MonsterSkill`.
- **Cầu lửa:** quả cầu dung nham và vụ nổ đầy lửa cam như Rồng 2 ở giây 427,8 và 1213. Hai hiệu ứng này là bản xanh gốc đổi màu. Lớp lửa cam vốn có sẵn trong bản xanh nhưng bị tắt.
- **Cột lửa** (`SkillMissile`): khối sáng cam thấp bao quanh phi công, bán kính 14 m, sáng dần trong 2,5 giây (dễ) hoặc 2,0 và 1,3 giây (thường, khó). Trong lúc đó rồng loé sáng ba lần cách nhau 0,55 giây, rồi cả vòng tròn bốc cháy. Rồng 2: 599,3 → 601,8 và 1253,45 → 1255,45. Bản trước gán nhầm ba lần loé sáng này cho đòn gọi quái.
- **Gọi quái** (mức thường và khó): 8 đến 18 quả cầu lửa sống, 189.000 hoặc 150.000 máu, đi 5 hoặc 3 m/s tới chỗ phi công rồi tự nổ 9.000 → 4.500 trong 10 m (`MonsterSkill` 406, 407). Rồng tụ một quầng sáng khi gọi (Rồng 2, giây 1177,8). Ở giây 1201,9 hai quả lăn tới từ bên trái và phi công mất ngay 5000 máu. Bản trước thay chúng bằng cầu lửa bay thẳng.
- **Lúc chết:** thanh máu tắt ngay, huy hiệu KILL BOSS sau 0,2 giây, rồng ngửa đầu đập cánh, chữ VICTORY sau 2,8 giây, vụ nổ cuối ở 3,87 giây. Đồng hồ chạy thêm 5 giây, phi công vẫn đi và bắn được.
- **Hiệu ứng:** phun lửa, gom lửa, loé sáng và lúc chết lấy từ cảnh Sky Queen, vì hai con dùng chung bộ xương. Quầng đỏ quanh thân sáng suốt trận.

### Quái

- **Đòn đánh** theo bảng `ChallengeMonster`, `SkillThrow`, `SkillPhysical` và `SkillRapid`: quái bò cắn; quái bay phun cầu lửa 500 → 250 sau 1 giây, bay 55 m/s; người nhân bản ném máu từ 25 m; Snow Giant lao tới 20 m/s hoặc dậm đất 75 sát thương trong 5 m.
- **Xác** nằm lại 3 giây (`Role.bodyTime`). Quái bay rơi xuống sàn (Rồng 2, giây 344).

### Mech mượn

- **Không có kiếm:** bảng ghi `unlockMelee` 0 và không video nào có nút chém. Chỗ đó là túi cứu thương.
- **Hệ số sát thương 200 %** (cấp 9 của `PveMechLevel`): tên lửa trong Rồng 2 gây 10.318 đến 17.357 lên quái xung quanh, đúng khoảng 20.000 → 10.000 trong 20 m.
- **Tên lửa trúng rồng** gây khoảng 92 % và không nhân điểm yếu: Rồng 2 ghi 17.953, 18.477 và 18.625.

### Trạng thái Rage

Bảng `ComboKill` thưởng vật phẩm 48 "Rage" khi chuỗi hạ đạt 25, 55 và 95. Nó kéo dài 15 giây, có lửa đỏ và tia điện quanh màn hình (`P_AttackScreen`), biểu tượng với bóng quét như kim đồng hồ và tiếng riêng.

Trong Rồng 2, mỗi viên đạn gây 3140 trước mạng thứ 25 và 4082 sau đó, tức hơn 30 %. Hiệu ứng tắt ở giây 357, đúng 15 giây sau. Các bản trước chưa có trạng thái này.

### Cửa hàng và túi cứu thương

- **Cửa hàng** (`FieldStoreOption` 51 đến 56): ba chỗ quanh bãi đáp, nút SHOP chỉ hiện khi đứng gần. Hawk, Siren, Odyssey, Titan và Troy giá 10 kim cương, mỗi loại một lần; Hellfire 10 vàng, ba lần.
- **Cửa sổ "BF MALL":** Rồng 1 quay cảnh mua Odyssey ở giây 521 đến 526. Ban đầu chưa chọn gì, các thẻ hiện dần, nền trận tối đi 78 % và trận vẫn chạy.
- **Giao hàng:** mech cũ còn bắn thêm 0,75 giây, rồi mech mới khởi động với đầy máu và 150 trên 500 năng lượng. Dòng "Purchase Successful!" hiện trên khung xanh trong 3 giây (`HUDMessage`).
- Hai "trạm sửa chữa" của các bản trước là biển hiệu cửa hàng (`shangdian`). Tôi đã bỏ luật sửa chữa đó.
- **Túi cứu thương** (vật phẩm 900133): hồi đầy máu, chờ 10 giây giữa hai lần (`MechaManager`). Bản gốc bán chúng ở chặng bay vào, chặng này chưa có, nên tôi để trong cùng cửa hàng với giá gốc.

### Hồi sinh

- **Lần đầu miễn phí và tức thì:** khi còn lượt miễn phí, client không mở bảng nào (`ClientManager.Response`). Rồng 2, giây 1201,95: hết máu, 0,25 giây sau đã đứng dậy.
- **Ba lần sau:** hiện TEAM KILL và "14 sec(s) GAME OVER", 0,7 giây sau đổi sang bảng "9 SEC(S) Revive Again". Chờ đủ 10 giây thì tự hồi sinh, không mất gì. Trong Rồng 1 đồng đội đếm từ 9 về 0 rồi đứng dậy đầy máu.
- **Từ lần thứ năm:** thời gian chờ tăng lên 15, 20 rồi 30 giây (dòng 3 của `CostRelive`), không còn ngắn hơn 15 giây đếm ngược của cả đội nữa, nên không trả thì thua.
- **Trả để quay lại ngay:** 1 xu cho hai lần đầu, rồi 2, 4, 6 xu; không đủ xu thì 5, 10, 20, 30 kim cương. Rồng 1 và Rồng 2 đều khớp.
- **Chỗ đứng:** trong trận rồng là bệ tròn phía vực núi, ô 10×10 m của `PveStage` "Dragon_Fight". Tôi giải ngược vị trí từ bốn khung hình của Rồng 1, cả bốn đều nằm trong ô này. Bản trước đặt ở bệ phía hangar.
- **Sau khi đứng dậy:** giữ hướng nhìn cũ, góc ngẩng về 0, năng lượng 150 trên 500.

### Điểm và phần thưởng

- **Điểm hạ quái:** 10.000 hoặc 20.000 nhân thưởng chuỗi, con cuối cộng 3.000.000.
- **Điểm sát thương:** đúng số máu rồng mất. Rồng 2: 7.019.788 với con rồng 7.020.000 máu.
- **Điểm thời gian:** 300 × (566 + số giây còn lại). Rồng 2 ghi 262.500 khi còn 5:09, Rồng 1 ghi 239.100 khi còn 3:51.
- **Xếp hạng B, A, S, SS** theo bảng `ChallengeMode`: 5.000.000, 8.700.000, rồi 10.400.000 (dễ), 10.900.000 (thường), 11.400.000 (khó). Vàng, kinh nghiệm và điểm nghiên cứu theo hạng. Rồng 1: hạng SS nhận 62.700 điểm nghiên cứu, đúng bảng.
- **Thẻ thưởng** (`DragonRewardDialog`): điểm chạy lên thanh theo thứ tự sát thương, hạ quái, thời gian; hạng rơi xuống kèm tiếng riêng; A lật một thẻ, S hai, SS ba. Thẻ tiếp theo giá 10, 20, 40, 60, 80 kim cương. Sau 90 giây thẻ miễn phí tự lật. Tỉ lệ theo bảng `LotteryReward`.
- **Mỗi ngày ba trận có thưởng:** Rồng 1 và Rồng 2 đều hiện "Rewards Round: 3" ở trận đầu.
- **Bảng kết quả** (`DragonResultDialog`): điểm trận, kỷ lục tuần, kỷ lục chung và chuỗi hạ dài nhất.

### Giao diện

- **Bảng đội:** bốn chỗ xếp theo điểm, có máu, giáp và điểm (`TeammateIndicator`).
- **Số sát thương:** cỡ theo khoảng cách, bay cong lên 1,6 m trong 1 giây, chí mạng màu đỏ cam (`AText3D`).
- **Bộ đếm mạng:** đổi màu theo chuỗi, mỗi 10 mạng có vệt đỏ quét qua.
- **Ánh sáng Lava Base:** bản đồ sáng gốc của 4.9.18, với toạ độ sáng của bản 3.57.3 vì gói 4.9.18 đánh mất chúng. Không còn sương mù: cảnh gốc tắt sương ở đây.
- **Tiếng:** xem bảng ở mục Âm thanh.

## Âm thanh

Tôi thu tiếng của các video ngay trong trình duyệt rồi so khớp dạng sóng với tệp gốc. Số trong ngoặc là độ khớp cao nhất, 1 là trùng khít.

| Luật | Mã | Video |
| --- | --- | --- |
| Tiếng của mình phát phẳng, của người khác phát trong không gian, tắt hẳn ở 30 m, bước chân ở 25 m | `AWeapon.PlayAudio`, `AudioManager`, `Warrior.StepAudio` | |
| Bước chân theo nhịp riêng của mech | `Warrior.StepAudio` | Ep7: mỗi 0,56 giây (0,74) |
| Trúng đạn phát `hitMech`, trúng buồng lái phát tiếng riêng | `TipInjure.GetAudio` | Ep7 (0,82) |
| Khởi động buồng lái mỗi lần vào mech | `ACabin` | Ep7, Ep24 (0,84) |
| Mọi người nghe mọi mạng hạ, đếm theo chuỗi của người hạ | `ClientManager.KillAudio` | Ep7 (0,53) |
| Chỉ mech của mình có tiếng lúc bị hạ | `FPSBehaviour.OnKilled` | Ep7: có khi mình chết (0,60), không có khi địch chết. Ep24 (0,84) |
| Occupy và Hunt có hiệu lệnh và nhạc, Mech Team và tinh thể thì không | `Level.MusicRoundStart` | Ep24 (0,75), Ep30, Ep31 có; Ep7 không |
| Tiếng đếm trước khi mở điểm | `PositionUnlock` | Ep24 (0,99) |
| Đang chiếm: tiếng lặp mỗi 0,75 giây | `AudioByStatus` | Ep24 (0,96), Ep31 (0,94) |
| Chiếm xong, và mỗi lần trạng thái đổi khi phe mình giữ điểm | `AudioByStatus` | Ep24, Ep31 (0,84) |
| Còi báo khi địch đã đẩy con trỏ qua giữa và trạng thái đổi | `AudioByStatus` | Ep31: 11 tiếng, cách nhau đúng 1,0 giây. Địch giữ hẳn điểm thì im: youtube gpXDsHxml4o, giây 129 đến 143 |
| Phản lực nghe tại chỗ bật, bay tắt tiếng khi đáp, tàng hình kêu hết thời gian năng lượng | `Warrior.MechaJet`, `MechFloatEnd`, `MechFadeEnd` | |
| Nhặt vật phẩm chỉ có một tiếng chung `Pick_Item`, dù gói có sẵn tệp riêng cho từng loại | | youtube D6azNqIl_Tk: ba lần nhặt giáp ở giây 73, 80 và 173 (0,38) |
| Rồng: nhạc trận kéo dài hết phim, nhạc trùm từ lúc vào trận | `Level.PlayMusic`, bảng `StorySection` | Rồng 2: nhạc trận khớp 0,96. Không nghe thấy nhạc trùm |
| Rồng: tiếng gầm của phim phát từ chỗ con rồng, nghe từ chỗ phi công | Cảnh `pve_mechkill_dragon` | Rồng 2 (0,92), lệch trái phải như nguồn 3D |
| Rồng: còi lúc ra đời, tiếng chết phát phẳng | `SignBoss`, bảng `ChallengeMonster` | Rồng 2 (0,92 và 0,96) |
| Dragon Strike: phi công bị hạ phát giọng `Guide_26`, còn `Guide_25` dành cho đồng đội. | `ClientManager.HumanKillAudio` | Rồng 2, giây 1250,7 (0,45). Không chỗ nào có `Guide_25` |
| Rồng: tiếng đập cánh lặp mỗi 1,75 giây | | Rồng 2, trận đầu (0,71). Trận hai không có |
| Rồng: các đòn không có tiếng gầm, cầu lửa chỉ có tiếng nổ | Cảnh gốc không gắn tiếng | Rồng 2: quét hết hai trận không thấy, tiếng nổ khớp 0,96 |

- **Không bao giờ phát:** tiếng động cơ, còi máu thấp, tiếng xoay thân, tiếng vỡ khiên. Bảng có tên chúng nhưng mã không gọi, và video im lặng tuyệt đối giữa hai bước chân. Bản 0.13.0 phát nhầm các tiếng này.
- **Nút bấm:** tiếng, âm lượng và cao độ lấy từ giao diện trận gốc. Cửa sổ ở căn cứ theo cùng thói quen đó.
- **Âm lượng:** theo bảng `Audio` và `AudioGun`. Tôi giảm chung một nửa vì mức gốc dành cho loa điện thoại.

## Còn phỏng đoán

Những điểm này không có trong mã hay trong tư liệu tìm được:

- **Máy chủ tính:** công thức giáp và trang bị của máy.
- **Khi nào được tính hỗ trợ:** không nơi nào ghi. Ở đây phải gây ít nhất 35 % máu và giáp của địch. Tôi chọn mức này để máy hỗ trợ nhiều bằng người thật: 116 lần cho 261 mạng.
- **Điểm giữ vòng:** Ep30 và Ep31 chỉ cho biết có khoảng 1 điểm mỗi giây. Việc ngừng tính khi trúng đạn là suy từ luật chiếm điểm.
- **Trận thua:** hệ số 0,785 lấy từ một bảng kết quả duy nhất.
- **Điểm hỗ trợ, điểm tinh thể của cả đội và trận thua** đọc từ năm trận năm chọi năm của bản game cũ, khoảng 2016 đến 2017. Vàng và EXP của các trận đó khớp đúng công thức rút ra từ video 2022 đến 2023, nên tôi coi luật không đổi, nhưng chưa có video năm chọi năm nào của bản 4.9.18 để kiểm.
- **Tài khoản:** cấp 25 và 22.177 EXP lúc đầu đọc từ ảnh chụp tài khoản.
- **Huy chương:** điều kiện lấy từ chữ của bảng. Với "Air Strike" (ba mạng khi đang bay), tôi đếm trong một lần sống. Mười ba hình chưa có tư liệu, gồm cả ba bậc của mech hạng nặng.
- **Tranh mech:** ảnh vuông gốc (`MechGeneration`) không có trong gói, nên nền trời, tuyết và nền xanh vẽ lại theo khung hình. Khung cắt của Odyssey, Titan, Troy và Mammoth, cùng thẻ của Troy và Mammoth, chưa có video để đo.
- **Sơn có sẵn dùng hết một món cho mỗi lần sơn:** client đếm số món nhưng việc trừ nằm ở máy chủ. Lớp sơn đã mua ở các bản trước vẫn dùng mãi không mất.
- **Mua nguyên liệu sơn:** bản gốc rơi từ rương trận và ghép ở cửa sổ "Combine Paint". Bản offline cho mua phần thiếu bằng EP theo giá của bảng, và bán cả năm lớp sơn mà cửa hàng gốc không bày.
- **Máu của mìn:** máy chủ giữ con số này. Ở đây một phát trúng là vỡ, và mìn vỡ không gây sát thương.
- **Đèn của mìn bay:** `P_Floating` không có trong gói, dùng đèn của mìn đất.
- **Vỏ đạn:** client ném vỏ đồng cỡ 1,2 cm, sống 0,2 giây cạnh súng của mình. Không video nào thấy được nên chưa làm.
- **Lửa nòng và vệt của tên lửa nhìn từ buồng lái:** bảng ghi vệt `P_JianongDandao`, nhưng hai loạt tên lửa quay từ buồng lái không thấy rõ vệt khói. Tôi theo bảng.
- **EMP và `MechFlag`:** cách trừ năng lượng của mìn bay, và các số Armor, Health, Buff của người mang tinh thể.
- **Phản lực khi mang tinh thể:** bị khoá, chỉ có video làm bằng chứng.
- **Tiếng nổ của tên lửa, mìn và mìn bay:** dùng tệp gốc cùng tên. Bảng không nói rõ, vì tiếng nằm trong hiệu ứng không có trong gói.
- **Rồng:** động tác của bốn đòn Skill04 đến 07 và lúc chết không có trong gói. Lúc chết diễn theo video.
- **Quái:** động tác tấn công và ngã không có trong gói. Vệt máu của người nhân bản thay bằng đốm lửa nhỏ.
- **Nhạc trùm:** bảng 4.9.18 ghi rõ, nhưng bản game năm 2023 không phát. Tôi theo bảng.
- **Hồi sinh trong Dragon Strike:** một lượt miễn phí mỗi trận, đọc từ một video duy nhất vì máy chủ mới giữ con số này. Từ lần thứ năm tôi cho thua khi hết 15 giây.
- **Sát thương súng mượn:** 2000, trúng đầu 3200, là số gốc của bảng. Các video ghi 2147, 3140 và 3202 tuỳ tài khoản, vì có thêm phần thưởng riêng của tài khoản.
- **Vật phẩm chọn trước trận** (`InitialProps`, ba biểu tượng ở góc phải trong Rồng 2): chưa làm. Phần lớn chỉ dành cho lính bộ.
- **Hình bệ tên lửa của Hellfire và Odyssey** trong cửa hàng (`Icon_Skill_5Rocket_4`) không có trong gói đã tải, đang dùng hình cùng loại.
- **Trận thua** cũng có thẻ và bảng kết quả, vì mã không phân biệt; chưa video nào quay cảnh này.
- **Thẻ thưởng:** phần lớn là đồ của lính bộ, ở đây chỉ cất vào kho. Xu hồi sinh và túi cứu thương thì dùng được.

Những phần không có trong gói cài đặt nên phải dựng thay:

- Vụ nổ xác mech, cột lửa và vùng cảnh báo: ghép từ các mảnh hiệu ứng gốc, theo từng khung hình của video. Đất cháy sau cầu lửa cũng ghép như vậy nhưng không có video để so.
- Cầu lửa và vụ nổ của nó: bản xanh gốc đổi sang màu lửa.
- Vụ nổ tên lửa: mới chỉ thấy rõ từ xa, khi bắn rồng (Rồng 2, giây 559). Cận cảnh là phỏng theo.
- Trúng khiên: chưa video nào quay rõ, nên dùng cùng kiểu với trúng giáp nhưng lớn hơn.
- Vệt sáng của đạn 23 và 37 mm: chỉ biết tên `P_JipaoDandao`, hình là phỏng đoán.
- Mìn đất: `P_Dileibomb` không có trong gói, dùng vụ nổ lựu đạn gốc.
- Khiên cầm tay, trụ súng, mìn A02, hòm vật phẩm, con quái bay: như bản 0.13.0.
- Không tìm thấy video nào quay Command Post trên bản mới.
