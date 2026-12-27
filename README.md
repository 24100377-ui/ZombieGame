# Budget Defense

**Puzzle phòng thủ 2D trên lưới 3×9 — thắng bằng đội hình rẻ nhất.**

Bạn không điều khiển cây trong lúc đánh. Bạn chỉ có một khoảng thời gian chuẩn bị để đặt / di chuyển / xóa cây, rồi bấm bắt đầu. Trận đấu diễn ra hoàn toàn tự động, tất định (deterministic), và mục tiêu của mỗi màn là tìm ra đội hình tiêu diệt hết zombie (kể cả Imp do Khổng Lồ ném ra) mà không để zombie vào nhà, với **tổng chi phí thấp nhất có thể trong ngân sách**.

Dự án viết bằng **Godot 4.8 .NET + C#**, toàn bộ luật chơi nằm trong thư viện C# thuần `BudgetDefense.Core` (không phụ thuộc Godot), UI và phần vẽ nằm ở lớp Godot. Giao diện tiếng Việt, đồ họa vector vẽ hoàn toàn bằng code (không dùng sprite ngoài).

![Main menu](docs/screenshots/01-main-menu.png)

## Tính năng

- **6 màn chơi** có ngân sách riêng, mỗi màn là một bài toán tối ưu chi phí.
- **6 loại cây**: Đậu Hà Lan, Khoai Tây Nổ, Hạt Óc Chó, Quạt, Ớt Lửa, Cherry Bomb.
- **4 loại zombie + Imp**: Văn Phòng, Nhảy, Xẻng, Khổng Lồ và Imp (chỉ xuất hiện khi Khổng Lồ ném).
- **Pha chuẩn bị**: đặt cây bằng cọ vẽ, nhấp cây đã đặt rồi nhấp ô trống để dời, chuột phải / Delete để xóa; hiển thị chi phí, ngân sách, vùng ảnh hưởng, gợi ý chiến thuật, kỷ lục và lịch sử.
- **Chặn vượt ngân sách**: nút bắt đầu bị khóa khi tổng chi phí vượt ngân sách, trừ khi bật **Chế độ thử nghiệm** (có cảnh báo rõ).
- **Pha giao chiến**: đội hình khóa cứng, mô phỏng 60 tick/giây, có tạm dừng (phím cách) và đổi tốc độ 0,5× / 1× / 2× / 4×.
- **Kết quả 3 trạng thái**: Thắng hợp lệ, Thắng nhưng vượt ngân sách (không tính kỷ lục), Thất bại.
- **Kỷ lục & lịch sử**: `BestCost`, đội hình tốt nhất, `PlayCount`, `WinCount`, `CombatWinCount`, lịch sử 30 lượt gần nhất; lưu tự động ra đĩa.
- **Xem lại trận đấu tất định**: phát / tạm dừng, tốc độ, Thanh thời gian kéo tới bất kỳ mốc nào, lùi / tiến 1 giây, tua về đầu / cuối; lia thanh trượt chỉ xem trước, thả ra mới tua.
- **Kiểm thử tự động**: 34 unit test cho Core và 164 check QA giao diện kèm 12 ảnh chụp 1440×900.

## Ảnh chụp

Tất cả ảnh trong `docs/screenshots/` được sinh lại mỗi lần chạy QA (`--qa=<thư mục>`):

| Ảnh | Nội dung |
| --- | --- |
| `01-main-menu.png` | Màn hình chính, sân vườn minh họa |
| `02-rules.png` | Lớp luật chơi |
| `03-level-select.png` | Chọn màn chơi (6 thẻ, gợi ý từng màn) |
| `04-preparation.png` | Phòng chuẩn bị |
| `05-preparation-over-budget.png` | Vượt ngân sách — nút bắt đầu bị khóa |
| `06-preparation-testmode.png` | Bật chế độ thử nghiệm |
| `07-battle-live.png` | Giao chiến trực tiếp (tạm dừng) |
| `08-result-over-budget.png` | Kết quả thắng vượt ngân sách — không tính kỷ lục |
| `09-battle-giant-step.png` | Màn 5, Khổng Lồ đã ném Imp (tick 712) |
| `10-result-victory.png` | Kết quả thắng hợp lệ, kỷ lục mới |
| `11-replay.png` | Xem lại trận đấu (tua tới tick 700) |
| `12-result-defeat.png` | Kết quả thất bại (đội hình trống) |

`docs/screenshots/qa-report.txt` là nhật ký đầy đủ của lần chạy QA gần nhất.

## Yêu cầu

- **Godot 4.8 stable — bản .NET (mono)**: `Godot_v4.8-stable_mono_win64`
- **.NET SDK 10** (bản cài đặt đã dùng: 10.0.301). Godot.NET.Sdk 4.8 yêu cầu `net10.0`.
- Windows (các lệnh dưới đây viết cho PowerShell). Không cần cài thêm gói nào khác; các gói NuGet (`Godot.NET.Sdk`, `xunit`) sẽ được restore tự động.

## Cách chạy

```powershell
# 1. Build (tùy chọn — Godot cũng tự build khi chạy)
dotnet build BudgetDefense.sln -v minimal --nologo

# 2. Import lần đầu (tạo .godot/, lớp C#, v.v.)
$g = 'C:\Users\yhci2\Downloads\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe'
& $g --headless --path 'C:\learn\BudgetDefense' --import

# 3. Chạy game
& $g --path 'C:\learn\BudgetDefense' --resolution 1440x900
```

Hoặc mở thư mục `C:\learn\BudgetDefense` bằng Godot 4.8 .NET editor rồi bấm **F5** (scene chính: `res://Scenes/Main.tscn`).

## Điều khiển

**Phòng chuẩn bị**

- Chọn cây trong thanh công cụ phía dưới, sau đó nhấp ô trống trên sân để đặt.
- Nhấp chuột trái vào cây đã đặt để chọn, rồi nhấp ô trống khác để **dời** cây (không tốn thêm vàng).
- Nhấp chuột phải vào cây để **xóa**; hoặc chọn cây rồi bấm `Delete` / `Backspace`.
- `Esc`: bỏ chọn cây / bỏ cọ vẽ.
- Rê chuột lên một cây để xem chi tiết và vùng ảnh hưởng; bật **Chế độ thử nghiệm** để cho phép bắt đầu khi vượt ngân sách (trận đó không bao giờ tính kỷ lục).

**Giao chiến trực tiếp**

- `Space`: tạm dừng / tiếp tục.
- `Esc`: mở hộp thoại xác nhận rời trận (hoặc đóng hộp thoại nếu đang mở).
- Nút tốc độ: 0,5× / 1× / 2× / 4×.

**Xem lại**

- `Space`: phát / tạm dừng. `←` / `→`: lùi / tiến 1 giây. `Home`: về đầu. `Esc`: quay lại.
- Kéo con trượt thời gian để xem trước mốc; thả ra để tua chính xác tới tick đó.

## Sáu màn chơi và lời giải tham chiếu

Cú pháp đội hình: `Kind:row:col,...` — `row` 0 là hàng trên cùng, `col` 0 là cột sát nhà. Tất cả lời giải dưới đây đều được unit test và QA kiểm chứng (thắng hợp lệ, chi phí ≤ ngân sách), nhưng **không phải là kỷ lục tuyệt đối** — người chơi có thể tìm ra đội hình rẻ hơn.

| # | Màn | id | Ngân sách | Lời giải tham chiếu | Chi phí | Kết thúc |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Vườn Sau Nhà | `suburb-01` | 100 | `PotatoMine:1:4` | 25 | Victory |
| 2 | Hai Lối Mòn | `two-lanes` | 75 | `PotatoMine:0:4,PotatoMine:2:4` | 50 | Victory |
| 3 | Kẻ Nhảy Qua | `leap-frog` | 100 | `PotatoMine:0:4,Blover:1:6` | 75 | Victory |
| 4 | Cú Hất Xẻng | `shovel-crew` | 150 | `PotatoMine:0:6,PotatoMine:1:6,PotatoMine:1:7,PotatoMine:2:6` | 100 | Victory |
| 5 | Bước Chân Khổng Lồ | `giant-step` | 250 | `PotatoMine:0:4,PotatoMine:1:7,PotatoMine:1:6,PotatoMine:1:5,PotatoMine:1:4,PotatoMine:1:2,Blover:2:6` | 200 | Victory tick 1093 (18,22 s), 49 sự kiện |
| 6 | Giờ Cao Điểm | `rush-hour` | 300 | `PotatoMine:0:2,PotatoMine:0:6,PotatoMine:1:2,PotatoMine:1:6,PotatoMine:1:7,Jalapeno:2:2,PotatoMine:2:7` | 275 | Victory |

Đội hình trống ở màn 6 thua ở tick 836 (13,93 s): zombie vào nhà. Màn 1 cũng thắng được bằng một Đậu Hà Lan (100 vàng). Khoai Tây Nổ sau như này một-shot Văn Phòng/Nhảy/Imp, cần hai quả cho Xẻng (60 còn lại) và bốn quả cho Khổng Lồ (40 còn lại), vì vậy màn 5 và 6 lời giải tham chiếu đã được điều chỉnh phù hợp.

## Tham số gameplay (rút gọn)

Toàn bộ số liệu nằm trong `Data/plants.json`, `Data/zombies.json`, `Data/levels.json` — sửa JSON là đổi cân bằng, không cần sửa code.

| Cây | Giá | HP | Chặn zombie | Hiệu ứng chính |
| --- | --- | --- | --- | --- |
| Đậu Hà Lan | 100 | 120 | Có | 20 sát thương/viên, bắn mỗi 1,4 s (phát đầu sau 0,2 s), đạn bay 7,5 ô/s |
| Khoai Tây Nổ | 25 | 60 | Không | Kích hoạt sau 5 s; zombie vào trong 0,55 ô thì nổ ngay: 120 sát thương cùng hàng trong bán kính 0,6 ô; dùng 1 lần; không kích hoạt lúc t = 0; bỏ qua zombie đang nhảy/đang trồi; một-shot Văn Phòng/Nhảy/Imp, cần hai quả cho Xẻng và bốn quả cho Khổng Lồ |
| Hạt Óc Chó | 50 | 500 | Có | Không tấn công; vẫn có thể bị hất hoặc trúng đòn diện rộng |
| Quạt | 50 | 60 | Không | Kích hoạt khi zombie nhẹ (Văn Phòng, Imp) hoặc zombie Nhảy trong 2,5 ô phía trước; sau 0,25 s tạo gió từ sau 0,5 ô tới trước 3,25 ô: đẩy Văn Phòng/Imp lùi 3 ô (chặn ở `Columns − 0,25`), thổi bay zombie Nhảy ngay cả khi đang bay; bỏ qua Khổng Lồ/Xẻng; dùng 1 lần |
| Ớt Lửa | 125 | 60 | Không | Kích hoạt khi zombie cùng hàng trong `[cột − 0,35; cột + 1,25]`; sau 0,35 s gây 300 sát thương cả hàng; bỏ qua zombie đang nhảy/đang trồi; dùng 1 lần |
| Cherry Bomb | 150 | 60 | Không | Kích hoạt khi zombie ở hàng của nó hoặc hàng kề trong `[cột − 0,5; cột + 1,25]`; sau 0,55 s nổ: 300 sát thương cho các hàng có `abs(Δhàng) ≤ 1` trong `abs(X − cột) ≤ 1,35`; bỏ qua zombie đang nhảy/đang trồi; dùng 1 lần |

| Zombie | HP | Tốc độ (ô/s) | Đòn đánh | Điểm đặc biệt |
| --- | --- | --- | --- | --- |
| Văn Phòng | 100 | 0,42 | 20 mỗi 0,8 s | Bị gió đẩy lùi |
| Nhảy | 120 | 0,48 | 20 mỗi 0,75 s | Nhảy 1 lần qua cây đầu tiên gặp trên đường (bất kể loại cây) trong 0,75 s, tiếp đất cách cây 0,65 ô về phía nhà; miễn nhiễm mọi sát thương cây khi đang bay, trừ gió của Quạt (bị thổi bay ngay lập tức) |
| Xẻng | 180 | 0,36 | 25 mỗi 0,85 s | Trồi lên trong 1,25 s đầu (không thể bị cây đánh trúng); gặp cây chặn đường (cột ≥ 1, còn lượt, hết hồi): chuẩn bị 0,45 s rồi hất cây sang ô ngay bên trái và gây 25 sát thương; nếu ô đó đã có cây thì không ai di chuyển và cả hai cây nhận 40 sát thương; tối đa 2 lần, hồi 6 s; cây ở cột 0 không bị hất (nó tấn công như bình thường) |
| Khổng Lồ | 400 | 0,22 | 80 mỗi 1,6 s | Ném tối đa 2 Imp khi đi qua cột 6,0 rồi 3,5 (dừng 0,9 s mỗi lần); Imp đáp cách Khổng Lồ 2,6 ô về phía nhà; nếu ô đáp có cây thì Imp xuất hiện ngay bên phải cây đó; Khổng Lồ chết trước khi ném thì Imp không xuất hiện |
| Imp | 50 | 0,9 | 15 mỗi 0,5 s | Chỉ xuất hiện khi được Khổng Lồ ném; được tính là zombie còn sống cho tới khi bị tiêu diệt; bị gió đẩy lùi |

Chi tiết đầy đủ và các quyết định khi làm rõ đề bài nằm ở [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) và [`docs/DECISIONS.md`](docs/DECISIONS.md).

## Cấu trúc thư mục

```
BudgetDefense/
├─ BudgetDefense.sln              # Solution gồm 4 project
├─ BudgetDefense.csproj           # Project Godot .NET 4.8 (assembly chính BudgetDefense)
├─ project.godot                  # Cấu hình Godot (1440×900, GL Compatibility)
├─ Data/                          # plants.json, zombies.json, levels.json
├─ Assets/Fonts/                  # Be Vietnam Pro (OFL) — 5 weight
├─ Scenes/                        # Main, MainMenu, LevelSelect, Preparation, Battle, Result
├─ Scripts/
│  ├─ App/                        # Main (router), GameSession, SaveService, AppScreen, QaRunner
│  └─ UI/                         # Các màn hình, BoardView, Art (vector art), Widgets, UiTheme, BackgroundLayer
├─ src/BudgetDefense.Core/        # Thư viện C# thuần: Models, Data, Simulation, Replay, Save, Serialization
├─ tests/BudgetDefense.Core.Tests # 34 unit test xUnit
├─ tools/SimProbe/                # Công cụ dòng lệnh chạy thử một đội hình
├─ docs/
│  ├─ ARCHITECTURE.md
│  ├─ DECISIONS.md
│  └─ screenshots/                # 12 ảnh QA + qa-report.txt
└─ README.md
```

### Kiến trúc một câu

`Data/*.json` → `GameDatabase` → `Simulation` (C# thuần, tick cố định 60 Hz, không đọc thời gian thực, không dùng random) → `ReplayRecord` (đội hình + nhật ký sự kiện) → `ProgressService` (kỷ lục / lịch sử) và `ReplayPlayer` (dựng lại mô phỏng từ tick 0 rồi tua nhanh tới mốc cần xem). Lớp Godot chỉ hiển thị trạng thái mô phỏng, phát VFX từ sự kiện và định tuyến màn hình.

## Kiểm thử & QA

```powershell
# Unit test Core (34 test)
dotnet test tests\BudgetDefense.Core.Tests\BudgetDefense.Core.Tests.csproj -v minimal --nologo

# Build toàn solution (Core, Tests, SimProbe, Godot project) — 0 warning
dotnet build BudgetDefense.sln -v minimal --nologo

# Chạy QA có cửa sổ: 164 check + 12 ảnh chụp 1440×900 + qa-report.txt
$g = 'C:\Users\yhci2\Downloads\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe'
$out = Join-Path $env:TEMP 'bd_qa_run.txt'
& $g --path 'C:\learn\BudgetDefense' --resolution 1440x900 -- --qa=C:\learn\BudgetDefense\docs\screenshots *> $out
Select-String -Path $out -Pattern 'Checks:|QA PASS|ERROR'
```

QA dùng tệp lưu riêng (`user://qa_progress.json`, `user://qa_replay.json`), xóa sạch trước mỗi lần chạy nên không đụng tới tiến trình thật của người chơi. Mã thoát bằng 0 chỉ khi mọi check đều đạt.

```powershell
# Chạy thử một đội hình bất kỳ (không cần mở Godot)
dotnet run --project tools\SimProbe\SimProbe.csproj -v q -- --level giant-step `
  --formation "PotatoMine:0:4,PotatoMine:1:7,PotatoMine:1:6,PotatoMine:1:5,PotatoMine:1:2,Blover:2:6" --verbose
```

Kết quả kiểm chứng gần nhất (28/12/2026): `dotnet build` 0 warning / 0 error; `dotnet test` 34/34 đạt; QA `Checks: 164   Screenshots: 12   Failures: 0`, `QA PASS`, không có dòng `ERROR` nào từ Godot (chỉ còn cảnh báo `2D MSAA is not yet supported for GLES3`, vô hại).

## Lưu trữ

- `user://progress.json` — tiến trình: kỷ lục từng màn, đội hình tốt nhất, bộ đếm, lịch sử 30 lượt gần nhất. JSON hỏng sẽ được coi như chưa có dữ liệu thay vì làm sập game.
- `user://last_replay.json` — bản ghi trận gần nhất (đội hình + toàn bộ sự kiện) để "Xem lại trận gần nhất" hoạt động sau khi tắt game.
- Trên Windows, thư mục `user://` nằm ở `%APPDATA%\Godot\app_userdata\Budget Defense\`.

## Giới hạn đã biết

- **Chưa có bản đóng gói (export)**: máy phát triển không cài export template của Godot 4.8 nên chưa xuất `.exe`. Chạy trực tiếp từ source bằng Godot 4.8 .NET như hướng dẫn ở trên.
- Godot in cảnh báo `2D MSAA is not yet supported for GLES3` do `project.godot` bật `msaa_2d=1` với renderer GL Compatibility; không ảnh hưởng hiển thị hay kiểm thử.
- UI chỉ có tiếng Việt, không có âm thanh, không hỗ trợ tay cầm; thao tác chuột + vài phím tắt.
- Đồ họa là vector vẽ bằng code (`Scripts/UI/Art.cs`), không có sprite/asset hình ảnh bên ngoài; font Be Vietnam Pro đi kèm theo giấy phép SIL OFL (`Assets/Fonts/OFL.txt`).
- Chưa có bảng xếp hạng trực tuyến hay đồng bộ đám mây; mọi dữ liệu nằm cục bộ.
- Lời giải tham chiếu trong tài liệu giúp chứng minh màn chơi giải được trong ngân sách, không phải chứng minh chi phí tối ưu tuyệt đối — đó là phần thú vị dành cho người chơi.
