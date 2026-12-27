# Kiến trúc — Budget Defense

Tài liệu này mô tả cách dự án được tổ chức: các lớp, luồng dữ liệu, thiết kế mô phỏng tất định, kiến trúc UI, quy trình kiểm thử và những thay đổi kiến trúc đã xảy ra trong quá trình phát triển. Các quyết định thiết kế kèm lý do và bảng tham số đầy đủ nằm ở [`DECISIONS.md`](DECISIONS.md).

## 1. Mục tiêu và nguyên tắc

1. **Luật chơi là C# thuần, tách khỏi Godot.** Toàn bộ mô phỏng, xác định thắng/thua, ghi kỷ lục và xem lại nằm trong thư viện `BudgetDefense.Core` (target `net10.0`), không tham chiếu `Godot.*`. Nhờ vậy có thể kiểm thử bằng xUnit, chạy bằng công cụ dòng lệnh `SimProbe`, và nâng cấp engine không ảnh hưởng luật chơi.
2. **Tất định tuyệt đối.** Mô phỏng tiến theo tick cố định `1/60` giây, không đọc đồng hồ hệ thống, không dùng số ngẫu nhiên, không phụ thuộc thứ tự duyệt `Dictionary`/`HashSet`. Cùng một màn + cùng một đội hình luôn cho ra đúng một trận đấu, tới từng sự kiện.
3. **Dữ liệu điều khiển nội dung.** Cây, zombie, màn chơi và mọi thông số cân bằng nằm trong `Data/*.json`; `GameDatabase` nạp và kiểm tra tính hợp lệ khi khởi động. Không hard-code giá, HP hay kích thước màn trong code mô phỏng.
4. **Một nguồn sự thật cho trạng thái trận đấu.** Lớp UI không tự tính toán luật chơi; nó chỉ đọc trạng thái `Simulation` (hoặc bản dựng lại từ `ReplayPlayer`) và vẽ. VFX được sinh ra từ nhật ký sự kiện.
5. **Không có API giả.** Không có mock trong đường chạy thật. Kiểm thử UI chạy chính ứng dụng Godot thật với tệp lưu cô lập (`QaRunner`).
6. **Không có GDScript.** Toàn bộ mã gameplay và UI là C#; các file `.tscn` chỉ là scene vỏ gắn script.

## 2. Sơ đồ lớp và phụ thuộc

```
                 ┌──────────────────────────── BudgetDefense.csproj (Godot 4.8 .NET) ───────────────────────────┐
                 │  Scripts/App   Main (router) · GameSession · SaveService · AppScreen · QaRunner                │
                 │  Scripts/UI    MainMenuScreen · LevelSelectScreen · PreparationScreen · BattleScreen ·         │
                 │                ResultScreen · BoardView · Art · Widgets · UiTheme · BackgroundLayer             │
                 └───────────────────────────────────────────┬──────────────────────────────────────────────────────┘
                                                             │ ProjectReference
                                                             ▼
                 ┌──────────────── src/BudgetDefense.Core (Microsoft.NET.Sdk, net10.0, không phụ thuộc Godot) ────┐
                 │  Models/        Enums · PlantDefinition · ZombieDefinition · LevelDefinition (+FormationEntry,  │
                 │                 FormationRules, ZombieSpawn)                                                     │
                 │  Data/          GameDatabase (nạp JSON, kiểm tra hợp lệ, tính chi phí đội hình)                  │
                 │  Simulation/    Simulation (partial: lõi · Plants · Zombies) + PlantInstance · ZombieInstance ·  │
                 │                 ProjectileInstance · SimEvent · SimConstants                                     │
                 │  Replay/        ReplayRecord · ReplayPlayer                                                      │
                 │  Save/          SaveData (LevelRecord, AttemptRecord, AttemptResult) · ProgressService           │
                 │  Serialization/ CoreJson (System.Text.Json dùng chung cho data, save, replay)                    │
                 └───────────────────────────────────────────▲──────────────────────────────────────────────────────┘
                                                             │
                 ┌───────────────────────────────────────────┴──────────────────────────────────────────────────────┐
                 │  tests/BudgetDefense.Core.Tests (xUnit)     │   tools/SimProbe (console)                               │
                 └──────────────────────────────────────────────────────────────────────────────────────────────────────┘
```

- `BudgetDefense.sln` gồm 4 project: `BudgetDefense.csproj` (Godot), `BudgetDefense.Core`, `BudgetDefense.Core.Tests`, `SimProbe`.
- `BudgetDefense.csproj` loại `src/**`, `tests/**`, `tools/**` khỏi biên dịch của assembly Godot để tránh biên dịch trùng; nó chỉ tham chiếu `BudgetDefense.Core`.
- Chiều phụ thuộc một chiều: `UI/App → Core`. Core không biết gì về Godot, file, hay giao diện.

## 3. Luồng dữ liệu của một lượt chơi

```
Data/plants.json ─┐
Data/zombies.json ─┼─► GameDatabase.LoadFromJson() ──► GameDatabase (đã kiểm tra hợp lệ)
Data/levels.json ─┘                                           │
                                                              ▼
Main.Boot() ──► SaveService.LoadProgress() ──► SaveData ──► GameSession (Db, Save, Storage, draft, LastReplay, LastResult)
                                                              │
PreparationScreen: người chơi sửa danh sách FormationEntry (chỉ dữ liệu; chi phí tính bằng FormationRules.TotalCost)
                                                              │  bấm Bắt đầu (qua được cổng ngân sách)
                                                              ▼
BattleScreen (live): new Simulation(db, level, formation, allowOverBudget)   ← đối tượng duy nhất nắm trạng thái trận
       │ mỗi khung hình: tích lũy thời gian thực × tốc độ → gọi Simulation.Step() 0..N lần
       │ BoardView đọc sim.Plants / sim.Zombies / sim.Projectiles để vẽ; sinh Fx từ các sự kiện mới
       ▼ khi sim.IsFinished
GameSession.CommitBattle(sim):
       ReplayRecord.FromSimulation(sim)                    (đội hình + toàn bộ sự kiện + kết quả + tổng tick)
       ProgressService.RecordBattle(Save, level, replay)   (cập nhật bộ đếm, BestCost, lịch sử; trả AttemptResult)
       SaveService.SaveProgress(Save) + SaveService.SaveLastReplay(replay)
       ▼
ResultScreen (đọc Session.LastResult, Session.LastReplay, Session.GetRecord(levelId))
       ├─ Xem lại  ──► BattleScreen (replay mode): ReplayPlayer(db, replay).Seek(tick) / AdvanceTick()
       ├─ Thử lại  ──► ShowPreparation(levelId)      (giữ đội hình nháp trong GameSession)
       └─ Màn tiếp ──► ShowPreparation(nextLevel)    (chỉ hiện khi Victory hợp lệ và còn màn kế)
```

Điểm mấu chốt: **không có hai bản luật chơi**. Trận trực tiếp và trận xem lại đều là `Simulation`; `BoardView` không phân biệt hai loại này, nó chỉ vẽ một `Simulation`.

## 4. `BudgetDefense.Core`

### 4.1 Mô hình và nội dung

- `Models/Enums.cs`: `PlantKind` (6), `ZombieKind` (5, gồm `Imp`), `ZombieState` (9), `BattleOutcome` (None/Victory/Defeat), `DamageSource`, `SimEventType` (26 loại), `AttemptOutcome` (Defeat/OverBudget/Victory).
- `PlantDefinition`, `ZombieDefinition`, `LevelDefinition`: POCO khớp trực tiếp với JSON. Trường không áp dụng cho một loại được bỏ qua (ví dụ `WallNut` không có trường tấn công). Các nhóm hành vi đặc biệt là object lồng nhau: `JumpSettings`, `ShovelSettings`, `GiantSettings`.
- `LevelDefinition.cs` còn chứa `ZombieSpawn` (kind, row, col, offsetX tuỳ chọn), `FormationEntry` (Kind, Row, Col) và `FormationRules` (`Normalize` theo hàng rồi cột, `TotalCost`, `FromGrid`).
- `GameDatabase.LoadFromJson` parse ba file bằng `CoreJson` rồi `Validate()`: đủ mọi `PlantKind`/`ZombieKind`, giá ≥ 0, HP/tốc độ/thời gian tấn công dương, zombie đặc biệt phải có cấu hình tương ứng, mã màn không trùng, toạ độ spawn trong bản đồ, ngân sách ≥ 0, mỗi màn có ít nhất một zombie. Lỗi ném `InvalidDataException` với danh sách tiếng Việt; `Main` bắt và hiện màn hình lỗi thay vì sập.
- `ValidateFormation(level, entries)`: loại cây tồn tại, toạ độ trong bản đồ, không hai cây một ô. `Simulation` gọi hàm này trong constructor và ném `ArgumentException` nếu sai. Cổng ngân sách do constructor xử lý riêng (`InvalidOperationException` khi vượt ngân sách mà không bật `allowOverBudget`), nên không thể lách luật bằng cách gọi thẳng Core.

### 4.2 Mô phỏng tất định

Toàn bộ trạng thái trận nằm trong `Simulation` (một class `partial` chia 3 file: lõi, cây, zombie). Không có `Random`, `DateTime`, `Guid`, `Stopwatch` hay API UI nào bên trong.

**Hệ toạ độ.** Trục hoành `X` tính theo đơn vị cột, tăng từ trái sang phải. Cây đứng tại tâm cột nguyên `X = Col` (0…8). Nhà ở `HomeX = -0.5` (mép trái cột 0). Zombie xuất hiện tại `X = Col + 0.35 + OffsetX`. `ContactRange = 0.55` là khoảng cách ngang để zombie chạm cây chặn đường. Trục tung chỉ là hàng rời rạc `Row`.

**Vòng lặp tick.** `Step()` làm đúng thứ tự sau (nếu trận đã kết thúc thì không làm gì):

1. `CurrentTick++` (thời gian mô phỏng `Time = CurrentTick / 60`).
2. `UpdatePlants(dt)` — duyệt cây theo thứ tự chèn (Id tăng dần; đội hình đã chuẩn hoá theo hàng, cột):
   - Đậu Hà Lan: giảm hồi chiêu; nếu hết hồi chiêu và có zombie cùng hàng trong `[Col − 0.15, Col + AttackRange]` có thể nhận sát thương `Pea` thì bắn một viên `ProjectileInstance` tại `Col + 0.38`, đặt hồi chiêu `AttackInterval`.
   - Khoai Tây Nổ: chưa kích hoạt thì tăng `ArmTimer`; đủ `ArmTime` thì `Armed`. Khi đã `Armed`, nếu có zombie **không** đang `Jumping`/`Emerging` cùng hàng trong `TriggerRange` thì kích hoạt tức thời (không có độ trễ).
   - Quạt / Ớt Lửa / Cherry Bomb: máy trạng thái dùng chung `UpdateConsumable(plant, dt, HasTarget, Resolve)`. Nếu chưa kích hoạt và có mục tiêu hợp lệ → `IsTriggered = true`, `TriggerTimer = ActivationDelay`, phát `PlantTriggered`. Khi đồng hồ về 0 → chạy `Resolve` (gây sát thương/đẩy lùi) rồi `ConsumePlant` (biến mất, nhả ô). Cây đã kích hoạt không kích hoạt lại và không đổi mục tiêu.
   - Hạt Óc Chó: không làm gì.
3. `UpdateProjectiles(dt)` — mỗi viên đạn còn hoạt động: `PrevX = X`, `X += Speed·dt`; tìm zombie cùng hàng nhận sát thương `Pea` đầu tiên (theo `X` nhỏ nhất, hoà thì Id nhỏ hơn) mà khoảng `[Z.X − PeaHitRadius, Z.X + PeaHitRadius]` giao với đoạn `[PrevX, X]` (chống xuyên qua mục tiêu ở tốc độ cao); nếu trúng thì gây `AttackDamage` và tắt đạn. Đạn ra khỏi `MaxX` cũng tắt.
4. `UpdateZombies(dt)` — chỉ duyệt `countAtStart` zombie có mặt đầu tick (Id tăng dần; Imp mới sinh không chen vào vòng lặp này):
   - Giảm `ShovelCooldown`, `ThrowCooldown`; lưu `PrevX`.
   - `Moving`: (Jumper) nếu còn lượt nhảy và có cây đầu tiên trên đường trong `TriggerRange` → bắt đầu nhảy; (Giant) nếu còn Imp và hết hồi chiêu ném, đã đi qua mốc `ThrowTriggerXs[ThrowsDone]` → bắt đầu ném; ngược lại nếu có cây chặn đường (cây `BlocksZombies` còn sống cùng hàng, khoảng cách `X − Col ≤ ContactRange`) → chuyển sang `AttackingPlant` hoặc (Shoveler) `Digging`; nếu không thì tiến `MoveSpeed·dt` và kiểm tra vào nhà.
   - `AttackingPlant`: định kỳ gây `AttackDamage` cho cây mục tiêu; cây chết thì quay lại `Moving`.
   - `Jumping`: nội suy vị trí theo `StateProgress`; kết thúc thì đáp xuống `X = plantCol − LandingBack`, giảm lượt nhảy, về `Moving`.
   - `Digging` (Shoveler): hết windup thì thực hiện hất nguyên tử: nếu ô `Col − 1` trống → dời cây sang trái, gây `FlingDamage`, phát `PlantFlung`; nếu có cây → không ai di chuyển, cả hai nhận `CollisionDamage`, phát `PlantCollision`. Sau đó `Recovering` rồi về `Moving`.
   - `Emerging` (Shoveler): đếm hết `EmergeTime` thì phát `ZombieEmerged`, vào `Moving`.
   - `Throwing` (Giant): hết windup thì tạo Imp trong `_pendingImps` tại `X = Giant.X − ThrowDistance` (kẹp ≥ `MinLandingX`), hoặc nếu ô đáp có cây thì ngay bên phải cây đó nhưng không vượt quá `Giant.X − 0.05`; phát `ZombieImpThrown`.
   - `Stunned`/`Recovering`: đếm hết thời gian rồi về `Moving`.
   - Nếu một zombie vào nhà (`X ≤ HomeX`) → `Breach`: phát `ZombieBreached`, kết thúc trận với `Defeat` và dừng vòng lặp zombie ngay.
5. `FlushPendingImps()` — chuyển Imp mới ném từ `_pendingImps` vào `_zombies` (nhận Id kế tiếp). Imp hành động từ tick sau.
6. `CleanupDead()` — xoá cây chết khỏi lưới và danh sách, xoá zombie chết, xoá đạn tắt. Việc dọn ở cuối tick giúp các vòng lặp phía trên không phải lo danh sách bị thay đổi giữa chừng.
7. `CheckOutcome()` — nếu chưa kết thúc: ưu tiên kiểm tra có zombie nào còn sống `X ≤ HomeX` (Defeat); nếu **mọi** zombie đều chết (kể cả Imp đã sinh) → `Victory`. Sự kiện `BattleEnded` được phát trong cả hai trường hợp.

**Vòng đời thực thể.** Mọi thực thể nhận Id đơn điệu tăng: cây theo thứ tự đội hình đã chuẩn hoá, zombie theo thứ tự spawn trong `levels.json` rồi tới Imp theo lúc ném, đạn theo lúc bắn. Id ổn định là một phần của hợp đồng tất định: nó quyết định thứ tự xử lý, thứ tự phát sự kiện, và thứ tự vẽ (hàng, rồi X giảm dần, rồi Id giảm dần).

**Sự kiện.** `Emit(...)` tạo `SimEvent` bất biến (sao chép khi ghi replay) gồm `Tick`, `Time`, `Type`, `Message` tiếng Việt, Id loại thực thể liên quan và các trường định vị tuỳ chọn (`Row`, `Col`, `ToCol`, `X`, `Value`, `Source`, `Flag`). Sự kiện vừa là nhật ký xem lại, vừa là nguồn phát VFX/âm thanh (hiện chỉ VFX) ở `BoardView`. Thứ tự phát sự kiện là cố định vì nó đi theo đúng thứ tự xử lý ở trên; test và QA so sánh từng sự kiện giữa trận gốc và bản dựng lại.

**Dấu vân tay trạng thái.** `GetStateSignature()` sinh chuỗi bằng `CultureInfo.InvariantCulture` mô tả tick, kết quả, chi phí, toàn bộ cây (vị trí, HP, hồi chiêu, armed/triggered), zombie (X, HP, state, timer, bộ đếm nhảy/xẻng/ném) và đạn. Đây là công cụ chứng minh tất định trong test.

**Bảng tham số hành vi** (giá trị thực tế lấy từ `Data/*.json`, xem bảng đầy đủ trong [`DECISIONS.md`](DECISIONS.md)):

| Cơ chế | Tham số |
| --- | --- |
| Khoai Tây Nổ | cần 5 s kích hoạt; vùng kích hoạt 0,55 ô; nổ 120 sát thương bán kính 0,6 ô cùng hàng; bỏ qua zombie `Jumping`/`Emerging`; không kích hoạt ở tick 0; một-shot Văn Phòng/Nhảy/Imp, hai quả cho Xẻng, bốn quả cho Khổng Lồ |
| Quạt | kích hoạt khi zombie gió-nhạy cảm (Normal/Imp/Jumper) trong 2,5 ô phía trước; trễ 0,25 s; vùng gió từ sau 0,5 ô tới trước 3,25 ô; Normal/Imp bị đẩy +3 ô (chặn trần `Columns − 0.25`; nếu đang tấn công thì về `Moving`); Jumper bị tiêu diệt bởi `BloverWind`; bỏ qua Giant/Shoveler |
| Ớt Lửa | kích hoạt khi zombie cùng hàng trong `[Col − 0.35, Col + 1.25]`; trễ 0,35 s; 300 sát thương toàn hàng; bỏ qua `Jumping`/`Emerging` |
| Cherry Bomb | kích hoạt khi zombie ở hàng của nó hoặc hàng kề trong `[Col − 0.5, Col + 1.25]`; trễ 0,55 s; 300 sát thương cho `abs(Δhàng) ≤ 1` và `abs(X − Col) ≤ 1.35`; bỏ qua `Jumping`/`Emerging` |
| Jumper | 0,48 ô/s; nhảy qua cây đầu tiên gặp trên đường (bất kể loại) ở 0,75 ô trước; 0,75 s; đáp tại `Col − 0.65`; tối đa 1 lần; miễn nhiễm mọi sát thương cây khi `Jumping`, trừ `BloverWind` |
| Shoveler | 0,36 ô/s; `Emerging` 1,25 s đầu; 0,45 s windup; 0,65 s hồi phục; tối đa 2 lần, hồi 6 s; hất 25 sát thương; va chạm 40 cho cả hai cây; cột 0 không bị hất (tấn công thường) |
| Giant | 0,22 ô/s; 80 sát thương mỗi 1,6 s; ném Imp tại `X ≤ 6.0` rồi `X ≤ 3.5`; windup 0,9 s; hồi 0,8 s; đáp cách 2,6 ô; sàn `X = 0.25` |
| Imp | 50 HP; 0,9 ô/s; 15 sát thương mỗi 0,5 s; gió đẩy lùi 3 ô; gió không giết |
| Chung | chạm cây ở `Col + 0.55`; nhà ở `X = −0.5`; bán kính trúng đạn 0,22 ô |

### 4.3 Replay

- `ReplayRecord` là ảnh chụp hoàn chỉnh của một trận: phiên bản, màn, ngân sách, tổng chi phí, cờ cho phép vượt ngân sách, `Qualified`, `Outcome` (thắng/thua trong chiến đấu), `TotalTicks`, `Duration`, thời điểm ghi, **đội hình** và **toàn bộ sự kiện**. `GetAttemptOutcome()` phân loại 3 trạng thái từ `Outcome` + `TotalCost` so với `Budget`: `Victory` (thắng và trong ngân sách), `OverBudget` (thắng nhưng vượt), `Defeat`.
- `ReplayRecord.FromSimulation(sim)` sao chép đội hình và sự kiện để bản ghi độc lập với đối tượng mô phỏng đang sống.
- `ReplayPlayer` **không phát lại bằng video hay phát lại input**. Nó dựng một `Simulation` mới từ đúng màn + đội hình đã ghi (luôn `allowOverBudget: true` để phát lại được cả trận vượt ngân sách). `AdvanceTick()` tiến đúng 1 tick tới khi chạm `TotalTicks`. `Seek(tick)` kẹp vào `[0, TotalTicks]`; nếu tiến thì chỉ cần `Step()` thêm; nếu lùi thì tạo lại từ tick 0 rồi tiến tới đích. Vì vậy mọi mốc thời gian đều tái tạo được trạng thái và sự kiện giống hệt trận gốc, kể cả khi tua qua lại nhiều lần.
- Ghi chú thiết kế: bản ghi lưu cả danh sách sự kiện để đối chiếu và để hiển thị/kiểm toán, nhưng nguồn dựng lại trạng thái là mô phỏng. Nếu mô phỏng và bản ghi lệch nhau, QA sẽ bắt được (so sánh toàn bộ sự kiện sau khi phát tự nhiên và sau khi tua).

### 4.4 Lưu trữ và kỷ lục

- `SaveData { Version, Levels: Dictionary<string, LevelRecord> }` (so sánh `Ordinal`).
- `LevelRecord`: `BestCost` (chỉ tính thắng hợp lệ, `null` tới khi có), `BestFormation`, `PlayCount`, `WinCount` (thắng hợp lệ), `CombatWinCount` (thắng trận, gồm cả vượt ngân sách), `OverBudgetCount`, `DefeatCount`, `LastPlayedUtc`, `History`.
- `AttemptRecord` trong lịch sử: màn, thời điểm, kết quả phân loại, chi phí, ngân sách, số tick, số cây.
- `ProgressService.RecordBattle(save, level, replay, nowUtc?)`:
  - luôn tăng `PlayCount`; tăng bộ đếm theo phân loại;
  - cập nhật `BestCost` + `BestFormation` **chỉ khi** `AttemptOutcome.Victory` và chi phí **nhỏ hơn** kỷ lục hiện có (hoặc chưa có kỷ lục); `IsNewBest` chỉ đúng khi thực sự ghi kỷ lục mới. Thắng vượt ngân sách không bao giờ chạm tới `BestCost`/`BestFormation`/`WinCount`;
  - chèn lượt mới vào đầu `History`, cắt còn tối đa 30 (`MaxHistoryPerLevel`), trong khi các bộ đếm vẫn tiếp tục tăng;
  - trả `AttemptResult` (Outcome, PreviousBest, BestCost, IsNewBest, Cost, Budget, Savings, Overspend) để màn kết quả hiển thị.
- Hỏng dữ liệu: `ProgressService.DeserializeSave` trả `SaveData` rỗng khi JSON hỏng; `DeserializeReplay` trả `null`. `SaveService` chuẩn hoá lại comparer của dictionary sau khi đọc và bỏ qua replay có màn không tồn tại.

### 4.5 Serialization

`CoreJson` là cấu hình `System.Text.Json` duy nhất: camelCase, đọc không phân biệt hoa thường, cho phép comment/dấu phẩy cuối, bỏ qua `null`, không escape ký tự tiếng Việt, enum ghi dạng chuỗi. Dùng chung cho `Data/*.json`, `progress.json` và `last_replay.json`; nhờ enum dạng chuỗi nên file lưu và replay đọc được bằng mắt.

## 5. Lớp Godot

### 5.1 `Main` và router

`Scenes/Main.tscn` là scene chính; `Main` (Scripts/App/Main.cs) dựng ba lớp con: `BackgroundLayer` (nền gradient + hoa văn thủ tục), `Content` (nơi đặt màn hình hiện tại), `Fatal` (ẩn, hiện khi không nạp được dữ liệu).

Trình tự khởi động `_Ready → Boot`:

1. `UiTheme.Initialize()` nạp 5 font Be Vietnam Pro từ `Assets/Fonts` (Regular, Medium, SemiBold, Bold, ExtraBold).
2. Dò tham số `--qa=<thư mục>` trong `OS.GetCmdlineUserArgs()` và `OS.GetCmdlineArgs()`.
3. Tạo `SaveService`: chế độ thường dùng `user://progress.json` + `user://last_replay.json`; chế độ QA dùng `user://qa_progress.json` + `user://qa_replay.json` và xoá sạch trước khi chạy.
4. Đọc 3 file JSON qua `Godot.FileAccess`, `GameDatabase.LoadFromJson` (kiểm tra hợp lệ), tạo `GameSession`, nạp tiến trình và bản ghi trận gần nhất (nếu màn còn tồn tại).
5. Nếu có tham số QA: gắn `QaRunner` và để nó điều khiển toàn bộ kịch bản (không mở menu). Ngược lại gọi `ShowMainMenu()`.
6. Mọi lỗi trong `Boot` được bắt, ghi log và hiển thị màn hình lỗi thân thiện.

Điều hướng: `Main` giữ các trường "pending" (màn chuẩn bị, trận đấu, đội hình, cờ cho phép vượt ngân sách, replay, cờ xuất phát từ kết quả) và đổi màn bằng `Swap<T>(scenePath)` — gỡ màn cũ khỏi cây, `QueueFree`, nạp `PackedScene`, đặt `App`, thêm vào `Content`. Các route:

| Route | Màn đích | Tham số |
| --- | --- | --- |
| `ShowMainMenu()` | `MainMenuScreen` | — |
| `ShowLevelSelect()` | `LevelSelectScreen` | — |
| `ShowPreparation(levelId, initialDraft?)` | `PreparationScreen` | `PendingPreparationLevelId`; nếu có `initialDraft` thì ghi vào draft của phiên |
| `ShowBattle(levelId, formation, allowOverBudget)` | `BattleScreen` (live) | `PendingBattleLevelId/Formation/AllowOverBudget`; đồng thời lưu draft |
| `ShowReplay(replay, fromResult)` | `BattleScreen` (replay) | `PendingReplay`, `PendingReplayFromResult` |
| `ShowResult()` | `ResultScreen` | đọc `GameSession.LastResult/LastReplay` |

Mọi màn kế thừa `AppScreen : Control` (Scripts/App/AppScreen.cs): `_Ready` đặt neo full-rect, chặn chuột, rồi gọi `Build()` trừu tượng. Mỗi màn là một scene `.tscn` riêng (vỏ `Control` + script) để có thể mở/kiểm tra độc lập trong editor.

### 5.2 `GameSession` và `SaveService`

- `GameSession` (Scripts/App/GameSession.cs) là trạng thái dùng chung giữa các màn: `Db`, `Storage`, `Save`, `LastReplay`, `LastResult`, `LastLevelId`, cờ `TestMode` (đang bật Chế độ thử nghiệm trong phòng chuẩn bị hay không), draft đội hình theo màn, `GetRecord`, `IsCleared`, `ClearedCount`, `TotalBestSavings`, `TotalPlayCount`, `TotalValidWins`, `GetBestFormation`.
- `CommitBattle(sim)` là nơi duy nhất ghi nhận một trận đã kết thúc: tạo `ReplayRecord`, gọi `ProgressService.RecordBattle`, cập nhật `LastReplay/LastResult/LastLevelId`, lưu cả hai file. Được gọi đúng một lần cho mỗi trận nhờ cờ `_completed` trong `BattleScreen`.
- `SaveService` (Scripts/App/SaveService.cs) chỉ là I/O mỏng trên `user://` dùng `ProgressService.Serialize*` / `Deserialize*`; không chứa luật.

### 5.3 Các màn hình

- **`MainMenuScreen`** — sân vườn minh hoạ (`HeroArtView` vẽ cảnh 3×9 bằng `Art.DrawHeroScene`), nút "Bắt đầu chiến dịch", "Cách chơi" (overlay luật cuộn được, đóng bằng `Esc`, "Đóng" hoặc "Đã hiểu"), "Xem lại trận gần nhất" (chỉ bật khi có replay đã lưu), thống kê tổng quan.
- **`LevelSelectScreen`** — lưới thẻ 3 cột cho 6 màn: số thứ tự, tên, phụ đề, danh sách zombie, ngân sách, kỷ lục hiện tại (`BestCost`), số lượt/thắng, nút "Đội hình" (mở phòng chuẩn bị với đội hình tốt nhất; chỉ có khi đã có kỷ lục) và nút "Vào phòng thủ" (mở phòng chuẩn bị với draft hiện tại), kèm hộp gợi ý chiến thuật lấy từ `level.Hint`. Có chú giải màu "Trong ngân sách" / "Vượt ngân sách — không tính kỷ lục".
- **`PreparationScreen`** — thanh chọn cây (giá, tên, mô tả, nút "Xóa hết"), `BoardView` ở chế độ chuẩn bị, bảng tổng chi phí / ngân sách / tiết kiệm hoặc vượt, nút "Bắt đầu trận đấu" (bị khoá khi vượt ngân sách và chế độ thử nghiệm tắt), ô "Chế độ thử nghiệm", gợi ý màn, kỷ lục + lịch sử gần đây, nút "Dùng đội hình tốt nhất" (khi đã có kỷ lục), nút "Chọn màn". Thao tác: chọn cây rồi nhấp ô trống để đặt; nhấp cây đã đặt để chọn rồi nhấp ô trống khác để dời; chuột phải để xoá; `Delete`/`Backspace` xoá cây đang chọn; `Esc` bỏ chọn/bỏ cọ; di chuột lên ô trống khi đang cầm cây hiện cây mờ + vùng ảnh hưởng. Vượt ngân sách: nút Bắt đầu bị khoá, hiện cảnh báo; bật Chế độ thử nghiệm mở khoá kèm ghi chú rằng trận đó không tính kỷ lục. `OnStartPressed` truyền `TestMode` làm `allowOverBudget` xuống `ShowBattle`.
- **`BattleScreen`** — một màn duy nhất cho cả trận trực tiếp và xem lại; chế độ được quyết định bởi `PendingReplay` có hay không (`IsReplayMode`). Bố cục: thanh trên (tên màn, trạng thái, ngân sách/chi phí, tốc độ, tạm dừng/thoát), `BoardView` ở chế độ giao chiến, thanh điều khiển.
  - Live: mỗi khung hình `_Process` cộng dồn `delta × tốc độ` (0,5× / 1× / 2× / 4×) và gọi `_liveSim.Step()` cho từng bước 1/60 s; `BoardView.AfterSimulationStep` nhận các sự kiện mới để sinh VFX. Tạm dừng bằng `Space` hoặc nút "Tạm dừng"/"Tiếp tục"; `Esc` mở hộp thoại xác nhận ("Ở lại tiếp tục" / "Rời trận" → về phòng chuẩn bị, giữ draft). Khi `IsFinished`: gọi `Session.CommitBattle` đúng một lần rồi `ShowResult()`.
  - Replay: dùng `ReplayPlayer`; `Space` phát/tạm dừng, `←`/`→` lùi/tiến 1 giây, `Home` về đầu, `Esc` quay lại (về `ResultScreen` nếu mở từ kết quả, ngược lại về chọn màn). Thanh trượt thời gian: khi bắt đầu kéo chỉ cập nhật nhãn xem trước; thả ra mới `Seek` tới tick đó. Ở cuối bản ghi, bấm phát sẽ tua về 0 và phát lại. Khi phát tự động tới `MaxTick` thì tự dừng.
  - Hộp thoại xác nhận rời trận là một overlay của màn; khi mở, board tự tạm dừng.
- **`ResultScreen`** — màn toàn màn hình với 3 biến thể: **Thắng hợp lệ** (kỷ lục mới → "Kỷ lục mới!", không phá kỷ lục → "Chưa phá kỷ lục"), **Thắng vượt ngân sách** ("Không tính kỷ lục", hiện số vàng vượt, không có nút màn kế), **Thất bại** ("Không tính kỷ lục"). Hiển thị chi phí, ngân sách, tiết kiệm/vượt, kỷ lục trước/sau, số tick, đội hình đã dùng. Hành động: "Thử lại" (về phòng chuẩn bị cùng màn, giữ draft), "Xem lại trận đấu" (mở replay từ kết quả), "Màn tiếp theo: <tên màn>" (chỉ khi Victory hợp lệ và `GetNextLevel` tồn tại), "Chọn màn khác", "Trang chủ"; thanh trên có "Chọn màn". Đuôi "vàng" của dòng kỷ lục được ẩn khi chưa có kỷ lục (`BestCost == null`) để câu chữ không bị vụng.

### 5.4 `BoardView`

`BoardView : Control` (Scripts/UI/BoardView.cs) vẽ toàn bộ sân bằng lệnh vector trong `_Draw`, không dùng node con cho từng ô. Nó có hai chế độ:

- `Preparation`: vẽ lưới, cây trong `_prepFormation` (do màn hình truyền vào qua `SetPreparation`), cây mờ theo cọ đang chọn, vùng ảnh hưởng của cây đang chọn/rê, chỉ dẫn ở chân sân. Nhận chuột (trái/phải/di chuyển) và phát sự kiện lên `PreparationScreen` qua callback; phần luật (đặt/dời/xoá, kiểm tra ô trống) nằm ở `PreparationScreen`, `BoardView` chỉ báo ô nào được nhấp.
- `Battle`: đọc trực tiếp `_sim` (`Simulation`) — không có bản sao trạng thái nào khác. `SetupBattle` gắn màn chơi; `ShowSimulation` dùng sau khi tua replay (xoá VFX, đặt con trỏ sự kiện bằng cuối danh sách); `AfterSimulationStep(sim, spawnEffects)` xử lý các sự kiện mới để sinh hiệu ứng; `_Process` cập nhật tuổi Fx và `QueueRedraw`. Khi `Paused`, Fx không tiến.

Thứ tự vẽ trong chế độ giao chiến: nền nhà → ô cỏ kẻ caro + số cột → vùng ảnh hưởng → cây (theo hàng, cột) → zombie (theo hàng, X giảm dần, Id giảm dần để con gần nhà vẽ đè lên) → đạn → VFX. Toạ độ: `XToPixel(x)` ánh xạ đơn vị cột sang pixel; `RowCenterY`/`RowGroundY` cho hàng.

VFX (`Fx` nội bộ) là các hiệu ứng thuần trình diễn, sinh từ `SimEvent.Type`: vòng kích hoạt, tia lửa khi armed, lửa hàng (Jalapeno), nổ (Cherry Bomb/Khoai Tây Nổ), luồng gió (Blover), cung ném Imp, khói poof, đất bay khi Shoveler trồi/hất, chữ sát thương bay lên, v.v. VFX **không bao giờ** ảnh hưởng mô phỏng; sau khi `Seek` thì xoá sạch. Khi QA chụp ảnh ở trạng thái tạm dừng, VFX giữ nguyên ở tuổi 0.

### 5.5 Art pipeline và hợp đồng biến đổi

Toàn bộ hình ảnh nhân vật/icon/cảnh được vẽ bằng code trong `Scripts/UI/Art.cs` (static class `Art`). Không có sprite hay texture ngoài `icon.svg` của ứng dụng. Các hàm công khai chính:

- `Art.DrawPlantAt(g, kind, look, position, rotation, scale)` và `Art.DrawZombieAt(g, kind, look, position, rotation, scale)`: điểm `position` là **chân** nhân vật (tiếp đất); `PlantLook`/`ZombieLook` gói thời gian, trạng thái hoạt ảnh (armed, triggered, health, state, stateProgress, crouch/air…) để phần vẽ không cần biết gì về mô phỏng.
- `Art.DrawPlantIcon`, `Art.DrawZombieIcon`, `Art.DrawIcon` cho badge/icon UI kích thước tuỳ ý.
- `Art.DrawHeroScene` vẽ cảnh minh hoạ sân vườn 3×9 cho màn hình chính (cỏ, lối đi, hàng rào, cây, zombie, khóm hoa tiền cảnh).

**Hợp đồng biến đổi (bắt buộc):**

1. Mọi hình ảnh thực thể phải đi qua `DrawPlantAt`/`DrawZombieAt` (hoặc các hàm icon gọi chúng). Không vẽ rời rạc với toạ độ tuyệt đối.
2. Bên trong hàm vẽ nhân vật, mọi hoạt ảnh cục bộ (nhấp nhô, rung, chui lên, nhảy) phải dùng `SetLocalOffset(g, localOffset, localRotation?)`. Hàm này đặt lại `DrawSetTransform` bằng **vị trí gốc + offset đã nhân scale và xoay theo rotation gốc**, không bao giờ gọi `DrawSetTransform` với vector tuyệt đối.
3. `DrawPlantAt`/`DrawZombieAt` tự đặt transform gốc trước khi vẽ và **khôi phục danh tính** (`Vector2.Zero, 0, Vector2.One`) trong `finally`, kể cả khi có ngoại lệ. Các hàm vẽ icon cũng tự khôi phục sau khi xong.
4. Biến trạng thái transform gốc là `[ThreadStatic]` (`_basePos`, `_baseRot`, `_baseScale`), nên gọi lồng nhau hay gọi từ nhiều luồng không giẫm lên nhau.

Lý do có hợp đồng này: ban đầu một số hàm vẽ nhân vật gọi thẳng `g.DrawSetTransform(new Vector2(...), ...)` với offset tuyệt đối bên trong thân hàm. Khi vẽ trong badge (đang có transform scale riêng) hoặc trên board đã đổi hệ toạ độ, lệnh đó ghi đè transform gốc và ném nhân vật về gốc `CanvasItem` với tỉ lệ 1:1 (hoặc về sai chỗ). Sửa bằng cách đưa mọi thay đổi cục bộ qua `SetLocalOffset` và để `Draw*At` quản lý transform gốc. Đây là một trong các "thay đổi kiến trúc" được ghi ở mục 7.

Các nguyên tắc vẽ khác: `RRect` (hình chữ nhật bo góc) và `Ellipse` có chặn polygon trùng/zero-area trước khi gọi `DrawColoredPolygon` (Godot báo lỗi tam giác suy biến); mọi kích thước tính theo tỉ lệ bảng/cell để board co giãn đúng ở 1440×900 và các cửa sổ khác; bảng màu tập trung ở `UiColors`.

### 5.6 Theme, widget và nền

- `UiTheme.cs` (static): nạp font, tạo `StyleBoxFlat` (panel, nút, pill, ô nhập…), helper dựng control (`Label`, `Heading`, `Button`, `Margin`, `Pill`, format tiền `Money`, v.v.).
- `Widgets.cs`: `ArtBadge` (vẽ icon vector qua `Art.DrawIcon`), `HeroArtView` (vẽ cảnh chính, có `TimeOffset` để hoạt ảnh nhẹ), `UiKit` (helper bố cục: `VBox`, `HBox`, `ScreenHeader`, `Pill`…), `UiColors`.
- `BackgroundLayer.cs`: nền gradient xanh đậm + hoa văn chấm/đường thủ tục, vẽ trong `_Draw`.
- Bảng màu: xanh rừng đậm (`BgDeep`), thẻ/kem xanh (`Card`, `CardRaised`), vàng (`Gold`) cho tiền/kỷ lục, bạc hà (`Mint`) cho trạng thái hợp lệ, đỏ cam (`Danger`) cho lỗi/vượt ngân sách.

## 6. Kiểm thử và QA

### 6.1 Unit test — `tests/BudgetDefense.Core.Tests` (xUnit)

34 trường hợp kiểm thử chia 3 nhóm (29 phương thức; một `[Theory]` có 6 dòng dữ liệu):

- `LevelContentTests` (6 phương thức, 11 trường hợp): lời giải tham chiếu cho 6 màn đều Victory và chi phí ≤ ngân sách (Theory 6 dòng); mọi màn thua với đội hình trống; metadata màn hợp lệ và thứ tự tăng; giá cây / HP zombie khớp bảng tuning; màn 1 cũng thắng được bằng Đậu Hà Lan; mọi loại cây và zombie (trừ Imp) đều xuất hiện trong chiến dịch.
- `SimulationMechanicsTests` (17 phương thức): Đậu Hà Lan giết Normal và sống sót; Khoai Tây Nổ không nổ ở t=0 và tôn trọng thời gian arm; Jumper nhảy qua mìn đã arm và miễn nhiễm khi bay; Quạt giết Jumper và tự tiêu hao; Quạt đẩy Normal tối đa 3 ô, chặn ở mép phải; Quạt không kích hoạt trên và không ảnh hưởng Giant; Ớt Lửa kích hoạt một lần và chỉ sát thương hàng mình; Cherry Bomb chỉ trúng hàng kề, đúng bán kính, không trúng zombie đang nhảy; Shoveler trồi → hất cây sang ô trống → hồi phục → đi tiếp → tấn công; Shoveler va chạm khi ô đích có cây (giữ nguyên hai cây, mỗi cây 40 sát thương); Shoveler tấn công thường khi cây chắn ở cột 0; Giant ném Imp, Imp tính là còn sống và phải chết mới thắng; Imp đáp bên phải cây khi ô đáp bị chiếm; đội hình vượt ngân sách bị từ chối trừ khi bật test mode; đội hình không hợp lệ bị từ chối; mô phỏng tất định và không phụ thuộc thứ tự đưa vào; chạy hai lần cho kết quả giống hệt.
- `ReplayAndSaveTests` (6 phương thức): seek + phát lại dựng đúng trạng thái và sự kiện; phát từ đầu bằng `AdvanceTick` tới cùng trạng thái cuối; replay thắng vượt ngân sách không `Qualified`; `ProgressService` chỉ cập nhật `BestCost` cho thắng hợp lệ và rẻ hơn; lịch sử bị cắt 30 nhưng bộ đếm tiếp tục; round-trip save và JSON hỏng trả save rỗng.

Chạy: `dotnet test tests\BudgetDefense.Core.Tests\BudgetDefense.Core.Tests.csproj -v minimal --nologo`.

### 6.2 `tools/SimProbe`

Công cụ console chạy trực tiếp Core (không cần Godot) để thử một đội hình bất kỳ:

```powershell
dotnet run --project tools\SimProbe\SimProbe.csproj -v q -- --level giant-step `
  --formation "PotatoMine:0:4,PotatoMine:1:7,PotatoMine:1:6,PotatoMine:1:5,PotatoMine:1:2,Blover:2:6" --verbose
```

In ra màn, ngân sách, chi phí, cờ vượt ngân sách, kết quả, số tick, thời gian, số zombie/HP còn lại, danh sách sự kiện (khi `--verbose`) và mã thoát. Dùng để cân bằng và tìm lời giải tham chiếu. Bỏ `--formation` để chạy đội hình trống; `--allow-over-budget` để thử đội hình vượt ngân sách.

### 6.3 `QaRunner` — kiểm thử tích hợp trong ứng dụng thật

Chạy:

```powershell
$g = 'C:\Users\yhci2\Downloads\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe'
& $g --path 'C:\learn\BudgetDefense' --resolution 1440x900 -- --qa=C:\learn\BudgetDefense\docs\screenshots
```

- `Main` nhận `--qa=<dir>`, chuyển `SaveService` sang `user://qa_progress.json` + `user://qa_replay.json`, xoá sạch hai file, rồi gắn `QaRunner`. Dấu `--` là bắt buộc để Godot chuyển phần sau cho ứng dụng.
- `QaRunner` chạy kịch bản async trên chính các màn hình thật (không mock scene, không gọi API giả):
  0. **Gieo dữ liệu**: chạy lời giải tham chiếu cho 4 màn đầu qua `Simulation` + `GameSession.CommitBattle` với thời điểm cố định, tạo save thực tế có 4 kỷ lục.
  1. **Màn hình chính + luật chơi**: mở menu, mở overlay luật, chụp `01-main-menu.png`, `02-rules.png`, đóng overlay.
  2. **Chọn màn**: mở `LevelSelectScreen`, chụp `03-level-select.png`.
  3. **Chuẩn bị (hợp lệ)**: mở `giant-step` với đội hình mẫu 100 vàng, đặt cọ Cherry Bomb + rê ô (1,1), kiểm tra nút Bắt đầu mở, chụp `04-preparation.png`.
  4. **Chuẩn bị (vượt ngân sách)**: mở `suburb-01` với `Peashooter:1:2,Peashooter:1:1,WallNut:1:5` (250/100), kiểm tra nút bị khoá, thử bấm Start (không chuyển màn), chụp `05-preparation-over-budget.png`; bật Chế độ thử nghiệm → nút mở, chụp `06-preparation-testmode.png`; bấm Start → vào trận.
  5. **Trận vượt ngân sách trực tiếp**: tạm dừng, tua tới tick 112, chụp `07-battle-live.png`; chạy nốt → `ResultScreen` vượt ngân sách, chụp `08-result-over-budget.png`; kiểm tra `Outcome=OverBudget`, `Cost=250`, `Overspend=150`, `BestCost` vẫn 25, `WinCount=1`, `CombatWinCount=2`, `OverBudgetCount=1`, `PlayCount=2`, lịch sử trên đĩa, `BestFormation` không đổi, nút màn kế ẩn; bấm Thử lại → về phòng chuẩn bị, giữ draft 3 cây.
  6. **Trận hợp lệ `giant-step`**: mở với lời giải 175/250, chạy trực tiếp, tạm dừng, tua tới tick 712 (Giant đã ném Imp), chụp `09-battle-giant-step.png`; chạy nốt → kết quả Victory, chụp `10-result-victory.png`; kiểm tra kỷ lục mới 175, tiết kiệm 75, `WinCount=1`, `BestFormation` 6 cây, nút màn kế hiện, replay dài 820 tick / 44 sự kiện.
  7. **Xem lại**: mở từ nút trên kết quả, tạm dừng, tua tới tick 700, chụp `11-replay.png`; kéo con trượt chỉ xem trước (mô phỏng vẫn 700, con trượt 300), thả ra tua đúng 300; tua 700 → 300 → 0 → 820, so sánh chữ ký trạng thái và toàn bộ sự kiện với bản gốc; phát tự nhiên tốc độ 4× từ 0 tới hết, so sánh lần nữa; bấm phát ở cuối → quay về 0; quay lại → về đúng màn kết quả.
  8. **Thất bại**: mở `rush-hour` đội hình trống, chạy hết → kết quả Defeat, chụp `12-result-defeat.png`; kiểm tra không có `BestCost`, bộ đếm đúng, không có nút màn kế.
  9. **Kiểm toán lưu trữ cuối**: đọc lại file save và replay từ đĩa, đối chiếu đủ 6 màn, kỷ lục, bộ đếm, lịch sử, phân loại lượt mới nhất và sự kiện replay khớp trong bộ nhớ.
- Kết quả: 164 check, 12 ảnh PNG 1440×900 (chụp bằng `GetViewport().GetTexture().GetImage()` sau `FramePostDraw`), báo cáo `qa-report.txt` (UTF-8 không BOM) trong thư mục đầu ra, `GD.Print("QA RESULT: PASS")` và mã thoát 0 chỉ khi mọi check đạt; có failure → mã thoát 1 và liệt kê trong báo cáo.
- Các hook QA nằm ngay trên màn hình thật: `MainMenuScreen.QaOpenRules/QaCloseRules`; `PreparationScreen.QaSetBrush/QaSetHover/QaSetTestMode/QaTryStart/QaSelectCell`; `BoardView.QaSetHover`; `BattleScreen.QaSetLivePaused/QaSetLiveSpeed/QaStepLiveTo/QaCompleteLive/QaSetReplayPlaying/QaSetReplaySpeed/QaReplaySeek/QaSetSliderDragging/QaSliderPreview/QaEndSliderDrag/QaOpenConfirm/QaCloseConfirm/QaBack`; `ResultScreen.QaRetry/QaOpenReplay`. Chúng chỉ gọi đúng các hàm xử lý mà chuột/phím thật gọi, không thay thế luật chơi. Chạy QA ở chế độ có cửa sổ (không `--headless`) là bắt buộc vì cần chụp viewport thật.

### 6.4 Trạng thái kiểm chứng gần nhất

- `dotnet build BudgetDefense.sln -v minimal --nologo`: thành công, 0 warning, 0 error.
- `dotnet test`: 34/34 đạt.
- QA: `Checks: 164   Screenshots: 12   Failures: 0`, `QA PASS`, mã thoát 0, không có dòng lỗi Godot (chỉ cảnh báo `2D MSAA is not yet supported for GLES3`). Ảnh và `qa-report.txt` trong `docs/screenshots/` được ghi lại từ lần chạy này.

## 7. Những thay đổi kiến trúc trong quá trình phát triển

Đây là các điều chỉnh so với phác thảo ban đầu, kèm lý do:

1. **Tách `BudgetDefense.Core` thành project riêng thay vì để chung trong project Godot.** Ban đầu có thể viết tất cả trong một assembly; nhưng `Godot.NET.Sdk` kéo theo phụ thuộc engine, khiến test và công cụ dòng lệnh phải chạy qua Godot. Tách project `net10.0` thuần cho phép `dotnet test` chạy vài trăm mili giây, `SimProbe` chạy không cần engine, và buộc code Core không lỡ tay dùng kiểu Godot. `BudgetDefense.csproj` loại `src/tests/tools` khỏi biên dịch để tránh biên dịch trùng.
2. **Tạo `BudgetDefense.sln` gồm 4 project.** Ban đầu chỉ có `BudgetDefense.csproj`; thêm solution để một lệnh `dotnet build` dựng cả game, Core, test và probe, đồng thời IDE mở được toàn bộ.
3. **Một `BattleScreen` cho cả trận trực tiếp và xem lại, một `BoardView` cho cả chuẩn bị và giao chiến.** Thay vì viết màn hình riêng cho replay (dễ lệch hiển thị và lệch luật), replay chỉ là chế độ của cùng màn hình: thay nguồn `Simulation` từ `_liveSim` sang `_player.Current` và đổi thanh điều khiển. Nhờ vậy mọi sửa đổi về sau ở board/VFX tự động đúng cho cả hai.
4. **Hợp đồng biến đổi trong `Art.cs`.** Phát hiện lỗi hình ảnh (zombie/cherry bomb vẽ lệch về gốc toạ độ hoặc sai tỉ lệ khi ở trong badge/board có transform) do các hàm vẽ nhân vật gọi `DrawSetTransform` tuyệt đối. Đã đưa toàn bộ vào `DrawPlantAt`/`DrawZombieAt` + `SetLocalOffset`; các hàm vẽ nhân vật trở thành private, chỉ còn các điểm vào công khai có quản lý transform. Đây là ràng buộc kiến trúc, không chỉ là sửa lỗi.
5. **Sinh ảnh nhân vật bằng vector thủ tục và font nhúng.** Không có bộ asset đồ hoạ; chọn vẽ bằng `CanvasItem` API trong `Art.cs` để dự án tự chứa, không phụ thuộc file ngoài, dễ chỉnh theo tham số. Font Be Vietnam Pro (OFL) được nhúng để tiếng Việt hiển thị đúng trên mọi máy, không phụ thuộc font hệ thống.
6. **Làm lại cảnh minh hoạ màn hình chính (`DrawHeroScene`).** Từ sân vườn dàn trải chung chung thành diorama 3×9 có hàng rào, lối đi, cây và zombie cụ thể; hàng rào tiền cảnh được vẽ lại thành dải nền + các khóm cây hình bầu dục có bóng đổ, viền sáng và hoa, phủ lên mép dưới bãi cỏ, để lấp khoảng trống phía trên các pill thống kê mà vẫn giữ chiều sâu. `HeroArtView` được đơn giản hoá chỉ còn vẽ thẻ + gọi cảnh.
7. **Thêm hộp gợi ý chiến thuật vào thẻ màn chơi.** Thẻ màn ban đầu có khoảng trống lớn; thêm `hint` vào `levels.json` và render thành panel vàng nhạt có biểu tượng, kích thước vừa đủ để 3 cột thẻ vẫn khít 1440×900. Nội dung gợi ý là dữ liệu, không phải logic.
8. **Hợp nhất cách lưu trữ và replay qua `CoreJson`, và đưa luật ghi nhận vào `ProgressService` (Core) thay vì UI.** Đảm bảo quy tắc "chỉ thắng hợp lệ + rẻ hơn mới lập kỷ lục" được test độc lập và không thể bị UI vô tình vi phạm.
9. **Thêm `QaRunner` như một chế độ chạy của chính game (`--qa=<dir>`), không phải bộ test riêng dùng mock.** Điều này buộc QA đi qua đúng router, đúng scene, đúng `SaveService` và đúng luật; đổi lại phải có các hook nhỏ trên màn hình và một tệp lưu cô lập. Ảnh chụp và báo cáo được sinh lại mỗi lần chạy nên không thể lỗi thời.
10. **Tách `Simulation` thành 3 file `partial` (`Simulation.cs`, `.Plants.cs`, `.Zombies.cs`).** Giữ lớp mô phỏng là một đơn vị trạng thái duy nhất nhưng mỗi loại thực thể có file riêng dễ đọc; các trường tư được chia sẻ trong cùng class.
11. **Sửa lỗi khởi tạo `ReplayPlayer.Current`.** Với nullable reference types bật, thuộc tính `Current` từng bị cảnh báo CS8618; được khởi tạo trong `Reset()` gọi từ constructor và khai báo `= null!` để build sạch cảnh báo (0 warning).
12. **Giữ `.tscn` và mã nguồn không BOM.** Godot không thích BOM ở một số tệp scene; các tệp `.tscn` được tạo/ghi cẩn thận không BOM. (Các tệp `.cs` hiện tại cũng không BOM.)

## 8. Giới hạn đã biết

- **Chưa có bản đóng gói Windows**: thư mục export template của Godot 4.8 trên máy phát triển đang trống, nên không thể xuất `.exe` nếu không tải thêm template. Game chạy trực tiếp từ source bằng Godot 4.8 .NET như hướng dẫn trong README.
- **Cảnh báo `2D MSAA is not yet supported for GLES3`**: do `project.godot` bật `anti_aliasing/quality/msaa_2d=1` với renderer GL Compatibility; vô hại với hiển thị và test. Có thể tắt nếu muốn log sạch hoàn toàn.
- **Chỉ có tiếng Việt**, không có âm thanh/nhạc, không hỗ trợ tay cầm, không có tuỳ chọn độ phân giải trong game (cửa sổ 1440×900, co giãn theo `canvas_items`/`expand`).
- **Lưu trữ cục bộ** (`user://`), không có đồng bộ đám mây hay bảng xếp hạng trực tuyến.
- **Chơi lại chỉ hỗ trợ trận gần nhất** (`user://last_replay.json`); lịch sử lưu số liệu tóm tắt từng lượt, không lưu file replay cho từng lượt.
- **Lời giải tham chiếu không được chứng minh là tối ưu tuyệt đối**; chúng chỉ chứng minh màn chơi giải được trong ngân sách.
- **Không có bộ test nào chạy trong CI**; các lệnh build/test/QA được chạy thủ công và ghi lại kết quả.
- **Hành vi UI phụ thuộc kích thước cửa sổ**: bố cục được tinh chỉnh cho 1440×900; cửa sổ nhỏ hơn nhiều có thể khiến chữ bị cắt hoặc cuộn.
