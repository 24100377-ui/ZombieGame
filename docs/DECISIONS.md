# Quyết định thiết kế & tham số — Budget Defense

Tài liệu này ghi lại **những gì đã được quyết định, vì sao, và bằng số liệu nào** trong lúc làm Budget Defense: nhật ký quyết định kiến trúc, cách diễn giải các điểm mơ hồ của đề bài, bảng tham số khởi điểm đầy đủ, kế hoạch milestone và bằng chứng kiểm chứng. Phần mô tả cấu trúc mã nằm ở [`ARCHITECTURE.md`](ARCHITECTURE.md).

## 1. Quy ước

- **Bảng**: 3 hàng × 9 cột. Trong tài liệu và JSON, `row` và `col` đều **bắt đầu từ 0**: `row 0` là hàng trên cùng, `col 0` là cột sát nhà (bên trái), `col 8` là cột phải cùng. Trong thông báo tiếng Việt hiển thị cho người chơi, hàng/cột được cộng thêm 1 ("hàng 1", "cột 9").
- **Toạ độ ngang `X`**: tính bằng đơn vị cột (không phải pixel). Cây đứng tại tâm cột nguyên `X = Col`; `X` giảm dần khi zombie tiến về nhà.
- **Thời gian**: tick cố định `Dt = 1/60` giây; `Time = Tick / 60`. Mọi thời lượng trong tài liệu là giây.
- **Tiền**: đơn vị "vàng".
- **Kết quả một lượt** (`AttemptOutcome`): `Victory` = thắng trận và tổng chi phí ≤ ngân sách; `OverBudget` = thắng trận nhưng chi phí > ngân sách; `Defeat` = thua trận (bất kể chi phí).
- **Đội hình** (`FormationEntry`): `Kind:row:col`. Cú pháp trong QA/probe/tài liệu: `PotatoMine:1:4,Blover:2:6`.

## 2. Nhật ký quyết định kiến trúc

### D1 — Godot 4.8 .NET + C#, target `net10.0`

- **Bối cảnh**: đề bài yêu cầu Godot .NET + C#, không dùng GDScript cho gameplay, không dùng Unity. Máy phát triển có sẵn Godot 4.8 bản mono và .NET SDK 10.0.301.
- **Quyết định**: dùng `Godot.NET.Sdk/4.8.0` với `<TargetFramework>net10.0</TargetFramework>`; Godot 4.8 .NET yêu cầu `net10.0`. Không viết bất kỳ file `.gd` nào.
- **Hệ quả**: project build bằng `dotnet` lẫn bằng Godot editor. Cảnh báo: Godot C# không có implicit usings mặc định — mọi file cần `using` tường minh (`System`, `System.Collections.Generic`, `System.Linq`, `Godot`…).

### D2 — Thư viện lõi thuần C# tách riêng

- **Bối cảnh**: cần test được luật chơi mà không phải khởi động engine, và cần một công cụ dòng lệnh để cân bằng màn chơi.
- **Quyết định**: toàn bộ luật chơi, dữ liệu, replay, lưu trữ nằm trong `src/BudgetDefense.Core` (SDK `Microsoft.NET.Sdk`, không tham chiếu Godot). Project Godot tham chiếu nó; `tests/` và `tools/` là project riêng. `BudgetDefense.sln` gom cả 4 project.
- **Hệ quả**: `dotnet test` chạy vài trăm mili giây; `SimProbe` chạy không cần engine; lớp UI không thể vô tình trở thành nơi chứa luật chơi vì mọi thứ nó cần đã nằm trong Core (và Core không tham chiếu ngược lại).

### D3 — Mô phỏng tick cố định, hoàn toàn tất định

- **Bối cảnh**: yêu cầu trận đấu tự động, tất định, xem lại được tới từng mốc thời gian.
- **Quyết định**: `Simulation.Step()` tiến đúng 1/60 giây; không đọc thời gian thực, không dùng `Random`, không phụ thuộc thứ tự `Dictionary`/`HashSet`. Mọi danh sách được giữ theo thứ tự Id đơn điệu tăng; đội hình được chuẩn hoá theo `(row, col)` trước khi cấp Id cây. Thứ tự xử lý trong tick và thứ tự phát sự kiện là cố định (mô tả ở `ARCHITECTURE.md` §4.2).
- **Hệ quả**: cùng màn + cùng đội hình → cùng trận đấu, tới từng sự kiện, trên cùng runtime .NET. Có thể chứng minh bằng `Simulation.GetStateSignature()` và so sánh danh sách sự kiện; QA làm việc này cho cả tua tới/lui lẫn phát tự nhiên.

### D4 — Replay bằng cách dựng lại mô phỏng, không ghi video/input

- **Bối cảnh**: cần Play/Pause/Restart/tốc độ/tua mọi mốc/lùi lại, kể cả nhảy cóc tới cuối rồi lùi về giữa.
- **Quyết định**: `ReplayRecord` lưu màn, đội hình, kết quả, tổng tick và toàn bộ sự kiện để đối chiếu; `ReplayPlayer` dựng `Simulation` mới từ màn + đội hình rồi `Step()` tới tick đích (lùi = dựng lại từ 0 rồi tiến). Replay luôn dùng `allowOverBudget: true` để phát lại được cả trận thử nghiệm.
- **Hệ quả**: replay luôn khớp luật chơi hiện tại; không cần lưu ảnh/khung hình; thanh trượt kéo tới đâu tua tới đó với chi phí không đáng kể (trận dài nhất hiện tại 836 tick). Đánh đổi: nếu sau này sửa luật chơi, replay cũ có thể cho kết quả khác — khi đó cần tăng `ReplayRecord.Version` (hiện là 1) nếu muốn giữ tương thích ngược.

### D5 — Hệ toạ độ và va chạm

- **Bối cảnh**: đề bài cho lưới 3×9 nhưng không quy định đơn vị khoảng cách.
- **Quyết định**: `X` theo đơn vị cột; cây ở tâm cột `Col`; zombie spawn ở `Col + 0.35` (+ `offsetX` tuỳ chọn); chạm cây chặn khi `X − Col ∈ [−0.05, 0.57]` (tức `ContactRange = 0.55` cộng dung sai 0,02); nhà ở `X = −0.5` (mép trái cột 0); đạn trúng zombie khi `[Z.X − 0.22, Z.X + 0.22]` giao với quãng đường `[PrevX, X]` của đạn trong tick.
- **Hệ quả**: mọi cây cùng kích thước logic; vị trí tương đối giữa các zombie trong cùng hàng được so sánh trực tiếp bằng `X`; các bán kính/khoảng đẩy trong JSON đều cùng đơn vị "ô".

### D6 — Máy trạng thái zombie và thứ tự trong tick

- **Bối cảnh**: năm loại zombie với hành vi khác nhau (nhảy, trồi, đào/hất, ném, đi bộ/tấn công) cần chung một vòng cập nhật ổn định.
- **Quyết định**: `ZombieState` gồm `Moving`, `AttackingPlant`, `Jumping`, `Digging`, `Emerging`, `Throwing`, `Stunned`, `Recovering`, `Dead`. Mỗi tick: cây → đạn → zombie (chỉ các zombie có mặt đầu tick) → thêm Imp mới ném → dọn xác → kiểm tra kết thúc. `Stunned` được cài đặt đầy đủ nhưng hiện chưa loại nào dùng (dành cho mở rộng).
- **Hệ quả**: Imp mới ném không hành động ngay trong tick nó xuất hiện; zombie chết vẫn còn trong danh sách tới cuối tick nhưng `IsAlive` đã false nên không bị xử lý trùng; cây chết trong tick bị gỡ khỏi lưới ngay (`ClearGridSlot`) để zombie phía sau không tấn công cây đã chết.

### D7 — Phân loại kết quả, kỷ lục và bộ đếm

- **Bối cảnh**: đề bài yêu cầu thắng vượt ngân sách vẫn hiện kết quả nhưng không được cập nhật Best Cost.
- **Quyết định**: `ReplayRecord.GetAttemptOutcome()` là nguồn phân loại duy nhất. `ProgressService.RecordBattle` cập nhật `BestCost`/`BestFormation` **chỉ** khi `AttemptOutcome.Victory` và chi phí **nhỏ hơn nghiêm ngặt** kỷ lục hiện có. `WinCount` = số thắng hợp lệ; `CombatWinCount` = Victory + OverBudget; `OverBudgetCount` và `DefeatCount` đếm riêng; `PlayCount` = tổng số lượt. Lịch sử 30 lượt gần nhất mỗi màn, mới nhất ở đầu; cắt lịch sử không ảnh hưởng bộ đếm.
- **Hệ quả**: UI không thể vô tình "phá kỷ lục" bằng trận vượt ngân sách hay trận thắng đắt hơn; quy tắc này được test độc lập trong `ReplayAndSaveTests` và kiểm tra end-to-end trong QA (bước 5).

### D8 — Chế độ thử nghiệm vượt ngân sách

- **Bối cảnh**: nhà phát triển/người chơi muốn thử đội hình vượt ngân sách để hiểu vì sao nó thua hoặc để kiểm chứng luật "không tính kỷ lục".
- **Quyết định**: cổng chặn nằm ở cả UI lẫn Core: `PreparationScreen` khoá nút Bắt đầu khi chi phí > ngân sách và `Session.TestMode` tắt; `Simulation` ném `InvalidOperationException` nếu `ExceedsBudget && !allowOverBudget`. Khi bật "Chế độ thử nghiệm" (checkbox có cảnh báo), `allowOverBudget = true` được truyền vào; kết quả hiện "Không tính kỷ lục" (OverBudget) và không có nút màn kế.
- **Hệ quả**: cờ `TestMode` nằm trong `GameSession` (chỉ trong bộ nhớ, không ghi ra đĩa, tắt khi khởi động lại game); nó giữ nguyên khi người chơi quay lại phòng chuẩn bị trong cùng phiên (ví dụ sau khi bấm Thử lại) cho tới khi tự tắt. Màn kết quả liệt kê rõ đội hình có bao nhiêu cây, chi phí bao nhiêu, vượt bao nhiêu.

### D9 — Lưu trữ cục bộ dạng JSON, hỏng thì bỏ qua

- **Bối cảnh**: cần lưu kỷ lục, lịch sử, đội hình tốt nhất và replay gần nhất mà không cần cơ sở dữ liệu hay dịch vụ ngoài.
- **Quyết định**: `user://progress.json` và `user://last_replay.json`, cùng định dạng `CoreJson` (camelCase, enum dạng chuỗi, bỏ `null`). Đọc hỏng → `SaveData` rỗng / `null` replay, không làm sập game. Ghi lỗi → cảnh báo qua `GD.PushWarning`, game vẫn tiếp tục. Chỉ replay của trận gần nhất được lưu; lịch sử chỉ lưu số liệu tóm tắt.
- **Hệ quả**: người chơi có thể đọc/sửa file lưu bằng tay; QA dùng file riêng `user://qa_progress.json` + `user://qa_replay.json` (xoá sạch đầu mỗi lần chạy) để không đụng dữ liệu thật.

### D10 — Kiến trúc UI: một router, nhiều scene màn hình, một `BoardView`

- **Bối cảnh**: 5 màn hình (Chính, Chọn màn, Chuẩn bị, Giao chiến/Xem lại, Kết quả), nhiều luồng qua lại (Thử lại, Xem lại, Màn kế, về Chọn màn).
- **Quyết định**: `Main` là shell + router (`Swap<T>(scenePath)`); mỗi màn là một `AppScreen` (scene `.tscn` riêng, dựng giao diện bằng code C# trong `Build()`). `GameSession` giữ trạng thái dùng chung (draft từng màn, kết quả gần nhất, replay gần nhất). `BattleScreen` phục vụ cả trận trực tiếp lẫn xem lại. `BoardView` phục vụ cả phòng chuẩn bị lẫn giao chiến, vẽ hoàn toàn bằng vector.
- **Hệ quả**: thêm màn mới = thêm scene + lớp kế thừa `AppScreen` + một route; không có global state ẩn ngoài `Main`/`GameSession`; không cần node cho từng ô, đổi lại mọi thao tác chuột trên bảng đi qua `BoardView`.

### D11 — Đồ hoạ thủ tục, font nhúng, bảng màu xanh – vàng – bạc hà

- **Bối cảnh**: dự án cần chạy độc lập, không phụ thuộc bộ sprite ngoài; giao diện tiếng Việt hiện đại, dễ đọc.
- **Quyết định**: mọi hình ảnh (cây, zombie, icon, cảnh minh hoạ, nền) vẽ bằng `CanvasItem` API trong `Art.cs`/`BackgroundLayer.cs`; font Be Vietnam Pro (5 weight, giấy phép SIL OFL, kèm `Assets/Fonts/OFL.txt`) nhúng trong project; nền xanh rừng đậm, thẻ xanh kem, vàng cho tiền/kỷ lục, bạc hà cho hợp lệ, đỏ cam cho nguy hiểm/vượt ngân sách. Không có âm thanh.
- **Hệ quả**: không có asset ảnh raster nào phải quản lý (ngoài `icon.svg` của ứng dụng); kích thước nhân vật co giãn theo ô lưới; muốn đổi phong cách chỉ cần sửa `Art.cs`/`UiTheme.cs`.

### D12 — Hợp đồng biến đổi của `Art` (ràng buộc kiến trúc)

- **Bối cảnh**: trong lúc phát triển phát hiện lỗi hình ảnh: một số hoạt ảnh (zombie, Cherry Bomb) vẽ lệch về gốc toạ độ hoặc sai tỉ lệ khi nằm trong badge hoặc trên board. Nguyên nhân: các hàm vẽ nhân vật gọi `DrawSetTransform` với offset tuyệt đối, ghi đè transform gốc do `DrawPlantAt`/`DrawZombieAt` thiết lập.
- **Quyết định**: `DrawPlantAt`/`DrawZombieAt` là cửa duy nhất để vẽ thực thể, tự đặt transform gốc và khôi phục danh tính trong `finally`; mọi hoạt ảnh cục bộ bên trong phải gọi `SetLocalOffset(g, localOffset, localRotation?)`; các hàm `DrawPlant`/`DrawZombie` trở thành private. Biến transform gốc là `[ThreadStatic]`.
- **Hệ quả**: không thể tái phát lỗi transform khi vẽ trong badge, trong ô lưới hay trong bất kỳ control nào bị scale/xoay; muốn thêm hoạt ảnh mới phải tuân theo hợp đồng này (ghi rõ trong `ARCHITECTURE.md` §5.5).

### D13 — QA là một chế độ chạy của ứng dụng thật

- **Bối cảnh**: cần kiểm chứng UI thật (điều hướng, khoá ngân sách, kết quả, xem lại, lưu trữ) và sinh ảnh chụp tài liệu, nhưng không được dùng API giả hay mock scene.
- **Quyết định**: tham số dòng lệnh `--qa=<thư mục>` đưa `Main` vào chế độ QA: dùng file lưu cô lập, xoá sạch, gắn `QaRunner` (một node con) điều khiển các màn hình thật qua các hook nhỏ công khai. `QaRunner` gieo dữ liệu bằng cách chạy lời giải tham chiếu qua `Simulation` + `GameSession.CommitBattle` (đường ghi nhận thật), rồi thao tác từng màn, kiểm tra trạng thái, chụp PNG bằng viewport thật, ghi `qa-report.txt`, thoát với mã 0 chỉ khi toàn bộ check đạt.
- **Hệ quả**: QA chạy có cửa sổ (cần viewport thật để chụp ảnh), mất khoảng 30–40 giây một lần; mã thoát và báo cáo cho phép dùng trong script; chạy lại QA luôn làm mới 12 ảnh chụp và báo cáo. Các hook QA là một phần nhỏ, có tài liệu, của mã sản phẩm (không bọc bởi `#if DEBUG`).

### D14 — Ngôn ngữ và định dạng

- **Quyết định**: giao diện, thông báo sự kiện, tài liệu đều bằng tiếng Việt; định danh trong mã (enum, tên file, khoá JSON) dùng tiếng Anh không dấu. Số trong UI định dạng theo `CultureInfo` hiện hành của Godot (dấu phẩy thập phân trong ảnh chụp: "1,25 ô"), còn chữ ký trạng thái và log dùng `InvariantCulture`.
- **Hệ quả**: tên hiển thị lấy từ JSON (`name`, `role`, `description`, `ability`), nên sửa chữ nghĩa không cần đụng code.

### D15 — Những gì cố tình không làm

- Không có export template trong máy → không đóng gói `.exe`; không tải template về để tránh phụ thuộc mạng ngoài phạm vi dự án.
- Không có âm thanh/nhạc, không hỗ trợ tay cầm, không có màn hình cài đặt âm lượng/độ phân giải, không có bản dịch tiếng Anh.
- Không có bảng xếp hạng trực tuyến, không có đồng bộ đám mây, không có tài khoản.
- Không lưu replay của mọi lượt (chỉ trận gần nhất), không có tính năng đặt tên/đánh dấu đội hình.
- Không có AI tìm đội hình tối ưu; lời giải tham chiếu được tìm thủ công qua `SimProbe` và chỉ chứng minh "tồn tại lời giải trong ngân sách".

## 3. Điểm mơ hồ của đề bài và cách diễn giải

| # | Chủ đề | Điểm mơ hồ | Cách chọn (nguồn kiểm chứng) |
| --- | --- | --- | --- |
| 1 | Pha chuẩn bị | Có giới hạn thời gian / tiền chuẩn bị không? | Không giới hạn cả hai. Chuẩn bị là chỉnh đội hình tự do (đặt/dời/xoá miễn phí); "tiền chuẩn bị" chính là tổng chi phí đội hình, chỉ bị so với ngân sách màn. Trận bắt đầu khi người chơi bấm nút. |
| 2 | Vượt ngân sách | "Chặn bắt đầu, trừ chế độ thử nghiệm" hoạt động thế nào? | UI khoá nút + Core từ chối khởi tạo `Simulation`. Chế độ thử nghiệm là checkbox trong phòng chuẩn bị, có cảnh báo, không lưu đĩa. Trận thử vẫn đánh bình thường, kết quả là `OverBudget` ("Không tính kỷ lục"). |
| 3 | Thắng hợp lệ | Khi nào một trận được tính kỷ lục? | `Outcome == Victory` **và** `TotalCost ≤ Budget`; chi phí phải nhỏ hơn kỷ lục cũ (nghiêm ngặt) để lập kỷ lục mới. |
| 4 | Điều kiện kết thúc | Zombie vào nhà và zombie cuối cùng chết cùng tick thì sao? | Kiểm tra vào nhà trước: còn bất kỳ zombie nào sống với `X ≤ −0.5` → `Defeat`. Chỉ khi không còn zombie sống nào mới xét `Victory`. Zombie đã chết bị loại ở bước dọn xác trước khi kiểm tra. |
| 5 | Số phận khi vào nhà | Zombie đi quá `X = 0` hay tới `X < 0`? | Nhà ở `X = −0.5` (mép trái cột 0). Chạm/vượt `−0.5` là thua ngay (`ZombieBreached`). Jumper nhảy qua cây ở cột 0 sẽ đáp tại `−0.65` → thua ngay khi tiếp đất. |
| 6 | Ngẫu nhiên | Có yếu tố may rủi nào không? | Không. Không có random, không có critical, không có sai số thời gian từ frame thật. |
| 7 | Khoai Tây Nổ | Nổ tức thời hay có trễ? Có nổ ở tick 0 không? | Kích hoạt tức thời (độ trễ 0) sau khi đã arm 5 s; không nổ ở tick 0 dù zombie có đứng gần, vì phải chờ arm. Vùng kích hoạt 0,55 ô; vùng nổ 0,6 ô cùng hàng (rộng hơn vùng kích hoạt một chút để luôn trúng mục tiêu đã kích hoạt). |
| 8 | Khoai Tây Nổ & Jumper | Mìn có nổ khi Jumper bay qua không? Jumper có bị nổ sau khi đáp không? | Không nổ khi Jumper đang `Jumping` (mìn bỏ qua trạng thái này). Jumper đáp tại `Col − 0.65`, cách mìn 0,65 ô > ngưỡng 0,55 nên cũng không kích hoạt mìn đó. Mìn vẫn nằm đó và có thể nổ vào zombie đi bộ phía sau. |
| 9 | Cây không chặn | Khoai Tây Nổ/Quạt/Ớt/Cherry có bị zombie cắn không? Vì sao có HP? | Không bị zombie tấn công vì `blocksZombies = false` (zombie đi xuyên qua ô). Chúng vẫn có HP vì có thể là "cây thứ hai" trong va chạm hất của Shoveler (nhận 40 sát thương), hoặc là mục tiêu bị hất nếu chúng chặn (không xảy ra). HP không ảnh hưởng gì khác. |
| 10 | Jumper | Nhảy qua cây nào, khi nào, tối đa mấy lần? | Trong lúc `Moving`, nếu còn lượt, tìm cây còn sống cùng hàng **bất kể loại** (kể cả cây không chặn) có `X − Col ∈ [−0.05, 0.75]`, chọn cây có `Col` lớn nhất (cây gần nhất phía trước). Nhảy 0,75 s tới `Col − 0,65`; tối đa 1 lần. Miễn nhiễm mọi nguồn sát thương cây khi `Jumping` trừ `BloverWind`; đạn Đậu Hà Lan bay xuyên qua và Peashooter không nhắm vào nó. |
| 11 | Jumper & gió | Quạt có thổi bay Jumper giữa không trung không? | Có. Jumper là `windVulnerable` + `windKilled`; `BloverWind` là ngoại lệ duy nhất xuyên qua miễn nhiễm trên không, gây sát thương 99999 (chết ngay) với nguồn `BloverWind`. Jumper cũng là mục tiêu hợp lệ để Quạt kích hoạt khi đang `Jumping` (trong khoảng cột). |
| 12 | Quạt | Kích hoạt và ảnh hưởng những ai? Đẩy bao xa? | Kích hoạt khi Normal/Imp/Jumper trong `[Col − 0,5, Col + 2,5]`; sau 0,25 s gió tác động lên các zombie gió-nhạy cảm trong `[Col − 0,5, Col + 3,25]` (rộng hơn vùng kích hoạt về phía trước). Normal/Imp bị đẩy `+3` ô nhưng không vượt `Columns − 0,25`; nếu đang `AttackingPlant` thì chuyển về `Moving`, xoá mục tiêu và reset nhịp đánh. Giant/Shoveler bị bỏ qua hoàn toàn (không kích hoạt, không ảnh hưởng). Quạt tự tiêu hao sau một lần. |
| 13 | Quạt & đẩy lùi | Zombie bị đẩy lùi có bị kẹt trong cây khác không? | Không xử lý va chạm giữa zombie với cây khi đẩy lùi: `X` được cộng thẳng. Ở tick sau zombie đi bộ lại theo luật thường (nếu gặp cây chặn thì tấn công, gặp cây không chặn thì đi qua). Nếu đẩy tới sát mép phải, zombie tiếp tục đi vào từ đó. |
| 14 | Shoveler — trồi lên | Trong 1,25 s đầu zombie ở trạng thái gì? | `Emerging`: không di chuyển, không tấn công, không thể nhận **bất kỳ** sát thương cây nào (kể cả Ớt Lửa/Cherry/Quạt) và không kích hoạt mìn. Hết 1,25 s phát `ZombieEmerged` rồi `Moving`. |
| 15 | Shoveler — hất | Hất cây đi đâu, ai bị hất, chuyện gì xảy ra khi ô đích có cây? | Chỉ khi đang `Moving` và chạm cây **chặn đường** (`blocksZombies`) ở cột ≥ 1, còn lượt, hết hồi chiêu: windup 0,45 s rồi hất nguyên tử sang ô `Col − 1`. Ô trống: cây dời sang trái, nhận 25 sát thương (`FlingImpact`); nếu cây chết vì đòn này thì ô đích trống. Ô có cây: không ai di chuyển, không ghi đè, cả hai nhận 40 sát thương (`PlantCollision`). Trong cả hai trường hợp Shoveler tiêu 1 lượt, vào hồi chiêu 6 s, `Recovering` 0,65 s rồi `Moving`. Cây ở cột 0 không bị hất → Shoveler tấn công thường (25 sát thương mỗi 0,85 s). Cây không chặn không bị hất. Nếu mục tiêu biến mất / bị dời khỏi tầm trong lúc windup: huỷ đòn, không mất lượt, hồi tối thiểu 1 s. Tối đa 2 lần hất. |
| 16 | Shoveler — va chạm | Hai cây va chạm có bị dời không? | Không. Cả hai đứng yên, mỗi cây mất 40 HP; cây nào hết HP thì bị phá huỷ (`PlantDestroyed` với nguồn `PlantCollision`). Cây không chặn nằm ở ô đích cũng nhận 40 sát thương như bình thường. |
| 17 | Giant — ném Imp | Ném khi nào, Imp xuất hiện ở đâu? | Giant chỉ ném khi đang `Moving`, còn Imp, hết hồi chiêu ném, và `X ≤ ThrowTriggerXs[ThrowsDone]` (lần lượt 6,0 rồi 3,5). Windup 0,9 s (đứng yên); hết windup Imp xuất hiện trong hàng chờ và vào bản đồ ở cuối tick, cách Giant 2,6 ô về phía nhà, kẹp `≥ 0,25`. Nếu ô đáp (làm tròn) có cây sống: Imp xuất hiện ngay bên phải cây (`col + 0,55 + 0,05`) nhưng không vượt quá `Giant.X − 0,25`. Hồi chiêu ném 0,8 s. Nếu Giant bị chặn bởi cây trước khi tới mốc kế tiếp, nó đánh cây và chưa ném. Giant chết → số Imp chưa ném không bao giờ xuất hiện. |
| 18 | Imp | Imp có phải zombie không? Có bị gió thổi không? | Là một `ZombieKind.Imp` thực thụ: HP 50, tốc độ 0,9 ô/s, 15 sát thương mỗi 0,5 s; bị gió đẩy lùi 3 ô nhưng không bị gió giết; tính vào điều kiện thắng (phải chết hết); hiển thị trong `Zombies` và trong số zombie còn lại. Imp không tự nhân bản, không xuất hiện ngoài Giant. |
| 19 | Ớt Lửa / Cherry Bomb | Có trúng zombie đang bay/trồi không? Có phá cây của mình không? | Không trúng `Jumping`/`Emerging` (bị `CanBeDamagedBy` chặn theo nguồn). Không gây sát thương lên cây của người chơi. Kích hoạt một lần; sau khi đã kích hoạt thì đến giờ là nổ theo vùng, bất kể mục tiêu đã đi ra hay chưa. 300 sát thương: giết Normal, Jumper, Shoveler, Imp; không giết Giant (còn 100 HP). |
| 20 | Ớt Lửa — phạm vi | "Cả hàng" nghĩa là gì? | Toàn bộ zombie trong cùng hàng, không giới hạn tầm xa. Vùng kích hoạt chỉ là `[Col − 0,35, Col + 1,25]`. |
| 21 | Cherry Bomb — phạm vi | Hai hàng kề tính thế nào? | Kích hoạt khi có zombie ở hàng của nó hoặc hàng kề (`abs(Δhàng) ≤ 1`) trong `[Col − 0,5, Col + 1,25]`. Nổ sau 0,55 s: mọi zombie có `abs(Δhàng) ≤ 1` và `abs(X − Col) ≤ 1,35`. Ở hàng 0 và hàng 2 chỉ có 2 hàng bị ảnh hưởng (không có hàng "bên kia" biên). |
| 22 | Đậu Hà Lan | Bắn khi nào, đạn đi thế nào? | Giảm hồi chiêu mỗi tick; khi hồi chiêu hết và có zombie cùng hàng trong `[Col − 0,15, Col + 12,0]` nhận được sát thương `Pea`, bắn đạn tại `Col + 0,38`, đặt hồi chiêu 1,4 s (phát đầu sau 0,2 s). Đạn bay 7,5 ô/s, biến mất khi vượt `Col + 12,5`. Mỗi đạn trúng tối đa một zombie: zombie nhận sát thương `Pea` có `X` nhỏ nhất (gần nhà nhất) mà khoảng va chạm giao với quãng đường đạn trong tick; hoà `X` thì Id nhỏ hơn. Đạn không trúng zombie `Jumping`/`Emerging`. |
| 23 | Sát thương & HP | Vì sao chọn các con số này? | HP Normal 100, Jumper 120, Shoveler 180, Giant 400, Imp 50, cây 60/120/500. Pea 20 → 5 phát giết Normal nhưng cần 6 phát cho Jumper (120) và 9 phát cho Shoveler (180), 20 phát cho Giant. Khoai Tây Nổ 120 một-shot Văn Phòng/Imp/Jumper nhưng còn 60 HP cho Xẻng sau một quả và cần hai quả; bốn quả còn lại 40 HP cho Khổng Lồ (không giết Khổng Lồ). Ớt/Cherry 300 giết mọi thứ trừ Giant. Mìn giá 25 = 6 dmg/vàng (120/25), thấp hơn Ớt/Cherry (2 dmg/vàng). Nhờ vậy mỗi loại cây/zombie có vai trò riêng và bài toán chi phí có nhiều lời giải. |
| 24 | Replay | Có được xem lại trận thua / trận vượt ngân sách không? | Có. Mọi trận kết thúc đều tạo `ReplayRecord` và có thể xem lại từ màn kết quả hoặc "Xem lại trận gần nhất" ở menu chính (nếu trận gần nhất là thua/vượt ngân sách, replay vẫn phát bình thường với `allowOverBudget: true`). |
| 25 | Replay — thao tác | Kéo thanh trượt có tua liên tục không? Bấm phát ở cuối thì sao? | Kéo thanh trượt chỉ cập nhật nhãn xem trước; thả ra mới `Seek` đúng tick. Ở cuối bản ghi bấm phát → tua về 0 rồi phát lại. Phát tự động chạm cuối thì dừng. Tua không vượt quá `TotalTicks`. Tua lùi luôn dựng lại từ tick 0 nên trạng thái và sự kiện khớp tuyệt đối. |
| 26 | Thử lại | Thử lại có giữ đội hình không? | Có. "Thử lại" quay về phòng chuẩn bị của cùng màn với draft hiện tại (đội hình vừa đấu), không đụng kỷ lục/lịch sử. |
| 27 | Màn kế tiếp | Khi nào hiện nút "Màn tiếp theo"? | Chỉ khi `AttemptOutcome.Victory` (thắng hợp lệ) **và** màn hiện tại không phải màn cuối. Thắng vượt ngân sách hoặc thua đều không có nút này. Màn kế được mở với đội hình trống (hoặc draft cũ của màn đó nếu đã từng chơi trong phiên). |
| 28 | Lịch sử & bộ đếm | Lịch sử có bị giới hạn không? | 30 lượt gần nhất mỗi màn. Vượt quá thì bỏ lượt cũ nhất; `PlayCount`, `WinCount`… không bị cắt. |
| 29 | Chọn màn | "Đội hình" khác "Vào phòng thủ" thế nào? | "Đội hình" (chỉ có khi màn đã có kỷ lục) mở phòng chuẩn bị với đội hình tốt nhất đã lưu; "Vào phòng thủ" mở phòng chuẩn bị với draft hiện tại của phiên (trống nếu chưa chơi). Cả hai đều là phòng chuẩn bị bình thường, người chơi sửa được tự do. |
| 30 | Lưu tiến trình | Khi nào dữ liệu được ghi? | Ghi ngay khi một trận kết thúc (`CommitBattle`): cả `progress.json` và `last_replay.json`. Không lưu draft đội hình giữa các lần chạy game. |

## 4. Tham số khởi điểm

Toàn bộ số liệu dưới đây nằm trong `Data/*.json` (trừ các hằng hành vi ghi rõ là "trong mã"); sửa JSON là thay đổi cân bằng mà không cần sửa code.

### 4.1 Cây (`Data/plants.json`)

| Trường | Đậu Hà Lan | Khoai Tây Nổ | Hạt Óc Chó | Quạt | Ớt Lửa | Cherry Bomb |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| `kind` | Peashooter | PotatoMine | WallNut | Blover | Jalapeno | CherryBomb |
| `id` | peashooter | potato-mine | wall-nut | blover | jalapeno | cherry-bomb |
| `cost` | 100 | 25 | 50 | 50 | 125 | 150 |
| `maxHp` | 120 | 60 | 500 | 60 | 60 | 60 |
| `blocksZombies` | true | false | true | false | false | false |
| `attackDamage` | 20 | — | — | — | — | — |
| `attackInterval` | 1.4 | — | — | — | — | — |
| `firstShotDelay` | 0.2 | — | — | — | — | — |
| `projectileSpeed` | 7.5 | — | — | — | — | — |
| `attackRange` | 12.0 | — | — | — | — | — |
| `armTime` | — | 5.0 | — | — | — | — |
| `triggerRange` | — | 0.55 | — | 2.5 | 1.25 | 1.25 |
| `activationDelay` | — | 0.0 | — | 0.25 | 0.35 | 0.55 |
| `damage` | — | 120 | — | — | 300 | 300 |
| `effectRadius` | — | 0.6 | — | — | — | 1.35 |
| `knockback` | — | — | — | 3.0 | — | — |
| `effectBackward` | — | — | — | 0.5 | 0.35 | 0.5 |
| `effectForward` | — | — | — | 3.25 | — | — |

Ghi chú: `—` = trường không có trong JSON (mặc định 0/false) và không được loại cây đó sử dụng. `name`, `role`, `description`, `ability` là chữ hiển thị tiếng Việt trong `plants.json`.

### 4.2 Zombie (`Data/zombies.json`)

| Trường | Văn Phòng (Normal) | Nhảy (Jumper) | Xẻng (Shoveler) | Khổng Lồ (Giant) | Imp |
| --- | ---: | ---: | ---: | ---: | ---: |
| `id` | normal | jumper | shoveler | giant | imp |
| `maxHp` | 100 | 120 | 180 | 400 | 50 |
| `moveSpeed` (ô/s) | 0.42 | 0.48 | 0.36 | 0.22 | 0.9 |
| `attackDamage` | 20 | 20 | 25 | 80 | 15 |
| `attackInterval` | 0.8 | 0.75 | 0.85 | 1.6 | 0.5 |
| `windVulnerable` | true | true | false | false | true |
| `windKilled` | false | true | false | false | false |
| Cấu hình riêng | — | `jump`: maxJumps 1, duration 0.75, triggerRange 0.75, landingBack 0.65 | `shovel`: emergeTime 1.25, maxUses 2, cooldown 6.0, windup 0.45, recover 0.65, flingDamage 25, collisionDamage 40 | `giant`: throwTriggerXs [6.0, 3.5], windup 0.9, throwDistance 2.6, throwCooldown 0.8, minLandingX 0.25 | — |

### 4.3 Hằng số mô phỏng (`SimConstants.cs`)

| Hằng | Giá trị | Ý nghĩa |
| --- | ---: | --- |
| `FixedDt` / `TicksPerSecond` | 1/60 / 60 | Bước thời gian cố định |
| `SpawnOffset` | 0.35 | `X` spawn = `Col + 0.35 + OffsetX` |
| `ContactRange` | 0.55 | Khoảng cách ngang để zombie chạm cây chặn |
| `HomeX` | −0.5 | Mép trái cột 0; `X ≤ −0.5` là vào nhà |
| `PeaHitRadius` | 0.22 | Nửa bán kính va chạm của đạn |

Hằng hành vi nằm trong mã (không nằm trong JSON):

| Hằng | Giá trị | Nơi dùng |
| --- | ---: | --- |
| Dung sai tiếp xúc cây | `gap ∈ [−0.05, ContactRange + 0.02]` | `IsBlockingContact` |
| Tầm thấp nhất Peashooter nhắm | `Col − 0.15` | `HasPeashooterTarget` |
| Vị trí đầu nòng đạn | `Col + 0.38` | `FirePea` |
| Đạn biến mất | `Col + AttackRange + 0.5` | `FirePea` |
| Tầm thấp nhất Jumper nhắm cây | `X − Col ∈ [−0.05, triggerRange]` | `FindJumpTarget` |
| Trần đẩy lùi của gió | `Columns − 0.25` | `ResolveBlover` |
| Sát thương gió lên Jumper | 99999 | `ResolveBlover` |
| Imp đặt bên phải cây bị chiếm | `col + ContactRange + 0.05`, trần `Giant.X − 0.25` | `ResolveThrow` |
| Huỷ đòn xẻng giữa chừng | hồi tối thiểu 1.0 s | `UpdateDigging` |
| Bị gió đẩy khi đang tấn công | chuyển về `Moving`, xoá mục tiêu và đặt `AttackTimer = 0` | `ResolveBlover` |
| Làm tròn ô đáp của Imp | `floor(landingX + 0.5)` kẹp `[0, Columns−1]` | `ResolveThrow` |

### 4.4 Màn chơi (`Data/levels.json`)

Tất cả màn dùng bảng 3×9.

| # | id | Tên | Ngân sách | Zombie (kind @ row:col) | Gợi ý trong game |
| ---: | --- | --- | ---: | --- | --- |
| 1 | `suburb-01` | Vườn Sau Nhà | 100 | Normal @ 1:8 | Khoai Tây Nổ chỉ tốn 25 nhưng cần 5 giây để kích hoạt. Hãy đặt nó đủ xa để zombie kịp bước vào vùng nổ. |
| 2 | `two-lanes` | Hai Lối Mòn | 75 | Normal @ 0:8; Normal @ 2:8 | Một cây đậu Hà Lan tốn 100 và không vừa ngân sách. Hai Khoai Tây Nổ thì vừa. |
| 3 | `leap-frog` | Kẻ Nhảy Qua | 100 | Normal @ 0:8; Jumper @ 1:8 | Zombie Nhảy bỏ qua cây đầu tiên gặp trên đường và miễn nhiễm sát thương cây khi đang bay. Quạt là khắc tinh của nó. |
| 4 | `shovel-crew` | Cú Hất Xẻng | 150 | Normal @ 0:8; Shoveler @ 1:8; Normal @ 2:8 | Zombie Xẻng mất 1,25 giây để trồi lên. Cây tiêu hao không chặn đường nên nó không thể hất chúng. |
| 5 | `giant-step` | Bước Chân Khổng Lồ | 250 | Normal @ 0:8; Giant @ 1:8; Jumper @ 2:8 | Khổng Lồ ném Imp ở cột 6,0 và 3,5. Hãy chặn đứng hắn trước khi hắn kịp ném Imp thứ hai, hoặc chuẩn bị đón Imp. |
| 6 | `rush-hour` | Giờ Cao Điểm | 300 | Normal @ 0:8; Jumper @ 0:6; Shoveler @ 1:8; Normal @ 1:5; Giant @ 2:8; Normal @ 2:5 | Zombie Xẻng có thể hất cây chặn đường sang trái. Đừng để nó hất Hạt Óc Chó vào giữa đội hình đang cần chỗ. |

Lời giải tham chiếu (đều đã được test + QA kiểm chứng là `Victory` hợp lệ; **không chứng minh tối ưu tuyệt đối**):

| Màn | Đội hình tham chiếu | Chi phí / Ngân sách | Kết thúc |
| --- | --- | ---: | --- |
| `suburb-01` | `PotatoMine:1:4` | 25 / 100 | Victory (cũng thắng được bằng `Peashooter:1:4`, 100 vàng) |
| `two-lanes` | `PotatoMine:0:4,PotatoMine:2:4` | 50 / 75 | Victory |
| `leap-frog` | `PotatoMine:0:4,Blover:1:6` | 75 / 100 | Victory |
| `shovel-crew` | `PotatoMine:0:6,PotatoMine:1:6,PotatoMine:1:7,PotatoMine:2:6` | 100 / 150 | Victory |
| `giant-step` | `PotatoMine:0:4,PotatoMine:1:7,PotatoMine:1:6,PotatoMine:1:5,PotatoMine:1:4,PotatoMine:1:2,Blover:2:6` | 200 / 250 | Victory tick 1093 (18,22 s), 49 sự kiện |
| `rush-hour` | `PotatoMine:0:2,PotatoMine:0:6,PotatoMine:1:2,PotatoMine:1:6,PotatoMine:1:7,Jalapeno:2:2,PotatoMine:2:7` | 275 / 300 | Victory |
| `rush-hour` (đối chứng) | đội hình trống | 0 / 300 | Defeat tick 836 (13,93 s) — zombie vào nhà |

Kịch bản QA dùng thêm đội hình thử nghiệm vượt ngân sách ở `suburb-01`: `Peashooter:1:2,Peashooter:1:1,WallNut:1:5` (250/100, vượt 150) → Victory trên chiến trường nhưng phân loại `OverBudget`, kết thúc ở tick 215 (đã kiểm chứng khi phát triển; QA chạy lại trận này trực tiếp và kiểm tra kết quả, bộ đếm và kỷ lục không đổi).

## 5. Kế hoạch milestone và trạng thái

| Mốc | Nội dung | Trạng thái | Bằng chứng |
| --- | --- | --- | --- |
| M0 | Phân tích đề, chốt kiến trúc, quyết định & tham số khởi điểm | Hoàn thành | Tài liệu này + `ARCHITECTURE.md` |
| M1 | Mô hình dữ liệu, `CoreJson`, `GameDatabase` nạp & kiểm tra hợp lệ, quy tắc đội hình | Hoàn thành | `src/BudgetDefense.Core/{Models,Data,Serialization}` |
| M2 | Mô phỏng tất định: 6 cây, 5 zombie, vòng tick, sự kiện, kiểm tra thắng/thua | Hoàn thành | `Simulation*.cs`; 21 test cơ chế |
| M3 | Replay (`ReplayRecord`, `ReplayPlayer`), lưu trữ & kỷ lục (`ProgressService`, `SaveData`) | Hoàn thành | `Replay/`, `Save/`; 7 test replay/save |
| M4 | 6 màn chơi + lời giải tham chiếu, bộ test xUnit, công cụ `SimProbe` | Hoàn thành | 6 test nội dung; `dotnet test` 34/34 |
| M5 | Ứng dụng Godot: `Main` + router, 5 màn hình, phòng chuẩn bị (đặt/dời/xoá, vùng ảnh hưởng, cổng ngân sách, chế độ thử nghiệm), trận trực tiếp, kết quả 3 trạng thái | Hoàn thành | `Scripts/`, `Scenes/`, `project.godot` |
| M6 | Xem lại tất định trong UI: phát/tạm dừng/tốc độ/tua/lùi/tua về đầu, thanh trượt xem trước, replay từ kết quả và từ menu | Hoàn thành | QA bước 7 (chữ ký trạng thái + so khớp sự kiện) |
| M7 | QA harness (`--qa=`), 164 check, 12 ảnh 1440×900, tinh chỉnh hình ảnh (cảnh chính, hàng rào, hộp gợi ý thẻ màn, sửa lỗi Giant, câu chữ kết quả) | Hoàn thành | `docs/screenshots/` (12 PNG + `qa-report.txt`) |
| M8 | Tài liệu (`README`, `ARCHITECTURE`, `DECISIONS`), solution 4 project, rà soát cuối (build 0 warning, test 34/34, QA PASS, không còn mã chẩn đoán) | Hoàn thành | Lệnh và kết quả ở mục 6 |
| M9 (tuỳ chọn) | Đóng gói Windows `.exe` | **Chưa làm** | Máy không có export template Godot 4.8 (`%APPDATA%\Godot\export_templates` trống) |

## 6. Kiểm chứng và bằng chứng

Chạy trên Windows, Godot 4.8 stable mono, .NET SDK 10.0.301, ngày 28/12/2026:

| Kiểm tra | Lệnh | Kết quả |
| --- | --- | --- |
| Build toàn solution | `dotnet build BudgetDefense.sln -v minimal --nologo` | Build succeeded — 0 Warning(s), 0 Error(s) |
| Unit test Core | `dotnet test tests\BudgetDefense.Core.Tests\BudgetDefense.Core.Tests.csproj -v minimal --nologo` | Failed 0, Passed 35, Skipped 0, Total 35 |
| QA giao diện thật | `Godot…_console.exe --path C:\learn\BudgetDefense --resolution 1440x900 -- --qa=C:\learn\BudgetDefense\docs\screenshots` | Mã thoát 0; `Checks: 164   Screenshots: 12   Failures: 0`; `QA PASS`; `QA RESULT: PASS`; chỉ có cảnh báo vô hại `2D MSAA is not yet supported for GLES3` |
| Ảnh chụp & báo cáo | — | 12 PNG 1440×900 + `qa-report.txt` (lần chạy sau khi cân bằng lại Khoai Tây Nổ, 2026-12-28) trong `docs/screenshots/` |
| Probe màn 5 | `SimProbe --level giant-step --formation "PotatoMine:0:4,PotatoMine:1:7,PotatoMine:1:6,PotatoMine:1:5,PotatoMine:1:4,PotatoMine:1:2,Blover:2:6" --verbose` | Victory, 18,22 s, 1093 tick, 49 sự kiện |
| Probe màn 6 đội hình trống | `SimProbe --level rush-hour` | Defeat, 836 tick (13,93 s) |
| Rà mã chẩn đoán | tìm `BD_QA_DIAG`, `QaDumpFx`, `QA FX@712` trong `*.cs` | Không còn kết quả nào |

12 ảnh chụp tương ứng với các mốc trong kịch bản QA: `01-main-menu`, `02-rules`, `03-level-select`, `04-preparation`, `05-preparation-over-budget`, `06-preparation-testmode`, `07-battle-live` (tick 112), `08-result-over-budget`, `09-battle-giant-step` (tick 712, Giant đã ném Imp), `10-result-victory`, `11-replay` (tick 700), `12-result-defeat`.

## 7. Rủi ro còn lại và việc chưa làm

- **Đóng gói**: chưa có `.exe`; cần cài export template Godot 4.8 (`Editor → Manage Export Templates` hoặc tải gói template tương ứng) rồi thêm preset Windows Desktop và export. Không có gì trong mã chặn export.
- **Tất định khác nền tảng**: tất định được kiểm chứng trên cùng runtime .NET/Windows. Nếu chạy trên kiến trúc/runtime khác, các phép `double` vẫn theo IEEE-754 nhưng chưa có test đối chiếu xuyên nền tảng; replay lưu trong máy được khuyến nghị dùng đúng phiên bản game đã ghi.
- **Sửa luật chơi làm thay đổi replay cũ**: `ReplayRecord.Version` hiện là 1 và chưa có cơ chế migration; thay đổi luật sẽ khiến replay cũ có thể cho kết quả khác.
- **Thay đổi tham số JSON**: `GameDatabase.Validate` chỉ kiểm tra cấu trúc ở mức cơ bản (đủ mọi loại cây/zombie, HP/tốc độ/thời gian tấn công dương, có object cấu hình `jump`/`shovel`/`giant` cho zombie đặc biệt, toạ độ spawn trong bản đồ, mã màn không trùng, mỗi màn có ít nhất một zombie); các giá trị chi tiết bên trong như `throwTriggerXs`, `maxUses`, `cooldown`, `armTime` không được kiểm tra sâu. Các bất biến cân bằng như "màn phải có lời giải trong ngân sách" chỉ được bảo đảm bởi bộ test với 6 màn hiện tại. Thêm màn mới cần thêm test/lời giải tham chiếu.
- **UI cố định cho 1440×900**: cửa sổ nhỏ hơn nhiều có thể khiến chữ bị cắt; chưa có layout responsive cho màn hình nhỏ.
- **Không có accessibility**: chưa có điều hướng bàn phím đầy đủ trong phòng chuẩn bị (chỉ có phím tắt xoá/bỏ chọn) hay chế độ tương phản cao.
- **Chưa có CI**: các lệnh ở mục 6 chạy thủ công; có thể đưa vào pipeline bằng cách gọi `dotnet test` và lệnh Godot QA (QA cần môi trường có đồ hoạ hoặc virtual display).
