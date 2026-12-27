# Doi chieu co che Mech: ban goc 4.9.18 <-> ban PC 0.11.0  (ghi chu lam viec)

adb dung: %LOCALAPPDATA%\Android\Sdk\platform-tools\adb.exe (v41). KHONG dung HD-Adb (no giet server cua nguoi dung).
Tra bang: python scratchpad/tools/t.py  (DB Transfers/20261213T063144060151Z/Index/Archive.sqlite)
Chup BlueStacks: bash scratchpad/tools/bs.sh <ten> "input tap x y"  (toa do 1920x1080)

## Chac chan (bang + huong dan chinh thuc + man hinh song)
- Don vi: velocity_base/100 = don vi goc/giay (UI = /20; velocityBar = x5). Ban do PC thu nho .45 (Energy) / .43. PC chua nhan ti le cho toc do, tam ban, no, chem.
- repairSpeed = "Parts Repair": toc do tu sua BO PHAN hong. PC dung nham de hoi giap.
- Dan thuong: Gun.Through >= MechParts.defence -> xuyen, sat thuong lon; < -> khong xuyen, sat thuong nhe. AP=0 -> luon tinh la xuyen.
- Dan no (Grenade cua Cannon/Rocket/Mine, va Gun.Bomb): bo qua giap, danh thang HP, chi phu thuoc BombResistance; co the lam hong ky nang.
- ATKResistance/BombResistance = % sat thuong phai chiu tung bo phan (Body, Engine=chan, Armor=giap; vu khi: MechWeapon x; ky nang: MechSkill x).
  Nhe 80/30, trung 50/80, nang 100/80 (Engine nang 150/150).
- Diem yeu: dau x2; tay hong -> khong ban duoc; chan hong -> khong di duoc; tu sua theo thoi gian.
- DamageCoefficient.mechCoefficient theo hitPartId 1..7: 2.0 1.1 1.1 .75 1.05 1.0 .6
- MechJet.recover (1.3/1.0/1.5) PC bo qua. MechRule.Hit_pause=2, Savetime=5, Plus_min 5 / Plus_max 8 / Plus_dec 10, Base_shap.
- MechFlag (mang tinh the): Speed 10, Armor -20, Health -99, BuffWait 20s, BuffRate 1, BuffMax 50.
- Map.gravity = 10, jumpHeight 1 cho moi map mech.
- PropMap theo luat tran: 25001 6 hop [35,37,38,39] ti le [10,5,2,10] 20s + 2 diem dac biet [36,38] [10,5] 30s tai (-37.9,-27.8,-1.0),(122.7,-29.8,-.2);
  25002 6 hop [35,37,38,39] [10,5,2,10] 30s; 25003 4 hop [35,36,37,38] [20,10,20,10] 30s; 25005 8 hop [35,37,38,39] [10,5,2,5] 30s; 25008 10 hop [36,38,39] [30,10,10] 15s. 25004 va 270xx: khong co.
  Prop 35 HP+35 36 HP+50 37 AP+35 38 AP+50 39 EN+100 (%); time_out 100s; touchRange 200 (cm). Vi tri: node 'prop' trong SpawnPoints cua tung scene.
- Do ben: max 2000, lossPerMin 10, lossDead 10; tu sua 5 diem / 60s (mechrepairquantity/Per), sua nhanh 10 vang hoac .1 gem / diem. 3 trang thai: xanh >=70%, vang 10-70% (giam chi so), do <10% (khong vao tran).
- Khien: shieldAddDistribution (van ban duoc khi bat khien), shieldATKResistance .4, shieldBombResistance .5, rong 6-7 cao 4-5, ActiveTime 1, CloseTime 1.
- Min: emp 30.., install; Tru sung: hpperEn 50, enpersecond 5, healrange 10, nem ra (flyVelocity 35).
- Vu khi: hotRecoverGap 1|2; ATKRecover.
- Linh kien tui (inBag): chi so ngau nhien trong [min,max].
- UI chi so day du: Body HP, Body Armor, Armor Thickness, Move Speed, Max Energy, Energy Regain, Live fire Defence, Blast Proof, Cockpit/Weapon/Legs/SkillSet Durability, DMG Up, Weapon Cooling, Shooting Rate Up, Shooting Accuracy(=turnDistribution), Move Accuracy, Floating Stability, Shielding Stability, Accuracy Up(=standDistribution), Ballistic Diffusion Reduced(=shootDistribution), recoil reduced, Parts Repair.
  Mau song: Siren KE-I Lv7 (Reinforce Engine L11): Live fire 104, Blast proof 230. Hunter-E Lv3: 160 / 99.
- Tao phong Mech rieng: KHONG co trong ban nay.

## Con phong doan
- Cong thuc chia sat thuong AP/HP khi xuyen/khong xuyen; giap co tu hoi khong; thoi gian bo phan hong.

# KET LUAN CONG THUC (do tu video that, 24/12/2026)
Pham vi nguoi dung chot: CHI lam va build che do Mech.
- Dan thuong, con AP, Through < defence (khong xuyen):  HP -= D*part*rBody*P/(P+def) (P=Gun.penetration=8);  AP -= D*part*rArmor*0.66 (hang so .66 la SO KHOP, sai so +-2% tren 3 mau).
- AP=0 hoac Through>=defence: HP -= D*part*rBody (xuyen khi con AP: suy tu huong dan, chua co mau; AP khong doi).
- Dan no: HP -= Dmg*rBodyBomb, khong nhan part, khong dung AP. Mau: 201.5/vien, 170.6/vien.
- part: 1 dau 2.0; 2 nguc(Spine1) 1.1; 3 bung(Spine) 1.1; 4 chan .75; 5 tay 1.05; 6 1.0; 7 KHIEN .6.
- Khien: chan hinh hoc rong w x cao h truoc mat; moi vien tru nang luong = D*.6*shieldATKRes*shieldDmgAbsorb (no: shieldBombRes); AP/HP khong mat; het nang luong thi vo. Co hieu luc ~.5s sau khi bat. Van ban duoc, tan dan + shieldAddDistribution.
- Bo phan: be = do ben (weapon/leg/skill/cabinProtect); ve 0 -> hong; tu sua repairSpeed diem/giay; dung lai duoc khi DAY. Mau chan: 11.6s khop mo hinh.
- AP va HP KHONG tu hoi. Hoi sinh: nang luong = 30% max; dau tran day (hoac 30% + hoi trong luc dem nguoc o ban 2017).
- Phan luc: sau khi luot cho recover giay (icon toi), roi day trong refresh giay. G1 trung: 1.5+3.5=5.0s.
- Hop: HP +35/50% max, AP +35/50% max, nang luong day. So hop = so diem 'prop' trong scene = propCount; moi diem hoi sau propTime voi loai ngau nhien theo propRate.
- Bao ho 5s sau hoi sinh, hien thanh "Bao Ho" giua man hinh.
- Bieu tuong bo phan hong nhap nhay chu ky ~1.04s o (550,205)/1280x720. Sung do dan khi nong. Thanh HP: do khi trung don / <30%, xanh la khi hoi.
- Ti le ban do: Energy .45 (x-38,y+28,z) | HQ .46 (x-21,y,z) | Depot .45 (x,y+16.7,z) | Service .45 xoay 60 do t=(-9.891,9.868) y+14 | Griffin .43 (-z+57,y+8,x) | GriffinCTF .43 (-z,y+8,x) | Dragon .43
- Vung: Occupy Energy hinh cau r25; Griffin o vuong 40x40 (OccupyPoint); Hunt o vuong HQ 40x40, Depot/Service 24x24 tai PoliceField/RebelField; CTF ban kinh 10.
- Chi so linh kien % : do chinh xac cao hon la TOT hon (tan dan = goc / (pct/100)); PC dang nhan nguoc chieu.

# CHE DO TINH THE (Fight for Energy / 能量爭奪) - do tu video that 24/12/2026
Nguon: YouTube Zp4gmePZYag (Hunter, 1280x720, 2017) va WjhQOoGO9bA (mech nhe). Bang MechFlag/MechRule 25008 giong het nhau o 3.57.3 va 4.9.18.
- Nhat: thanh "採集中" 0->100% trong ~1 s (CTF_PickTime 1), bi ngat thi chay lai tu 0.
- Mang: AP va HP +10% toi da, cong THANG luc nhat (1300->1430, 2897->3186; 252->382, 2067->2356; 1179->1309), khi bo/giao thi giu TI LE (1390->1263, 382->347, 3186->2897). 5 lan do, khong lech.
- Mang: 0 lan phan luc trong 99 s, binh thuong 27 lan trong 181 s -> phan luc bi khoa. Toc do di bo khong doi (ti le 1.03 +- .1).
- 2 bieu tuong Icon_FlagDebuff1 "過載強化", Icon_FlagDebuff2 "能量守護" o goc trai thanh AP/HP.
- Giao: cham be nha la ghi diem ngay (khong co thanh cho). Phai co tinh the nha o nha (mo ta video + doan 204-213 s dung cho roi bo).
- Sau khi ghi diem CA HAI tinh the bien mat, 30 s sau cung tai tao ("晶體將於25秒後刷新" bat dau hien khi con 25 s; "雙方能量晶體已刷新").
- Roi: "敵方晶體已掉落"; khoa nhat vai giay ("能量晶體暫不可拾取，請等待"), do 4.6-4.85 s ~ CTF_Reload_Wait 5. Khong tu ve nha (it nhat 33.7 s van nam do). Dong doi cham la ve ngay (3.6 s sau khi roi van duoc).
- "浮空中，無法噴射": dang bay thi khong phan luc duoc.
- CTF_SaveTime 3, CTF_ShowDelay 6 va MechFlag Speed 10/Armor -20/Health -99/BuffWait 20/BuffRate 1/BuffMax 50: chua ro nghia.
- Hop HP: thung thep xanh den, dau thap/anh sang xanh la hinh non; hop AP: phat sang xanh duong. Man hinh khoi dong INF-TECH khi hoi sinh.
- PHAN LUC (doc vong tung 0.1 s, Zp4gmePZYag 156-169 s va 391-399 s, Hunter doi 2 = MechJet id 5): con luot -> vong chay lai tu 0 va day trong dung refresh 2.8 s (khong cho recover). Het luot -> toi 1.5 s (recover), lo dan tu tren xuong trong 2.8 s, luot 1 ve; sau do vong luot 2 bat dau tu 0. Mech 1 luot luon la truong hop "het luot": 1.5+3.5=5.0 s, khop so do cu.
- Canh bao mau thap: tam giac do nhap nhay ~.6 s o giua duoi man hinh khi thanh HP do.
- Hop AP: 0 -> 367 tren toi da 1050 = 35%.
