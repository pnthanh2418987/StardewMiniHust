# Project Context: Stardew Valley Mini (MI4090)

## Kiến trúc tổng thể
- **Engine:** Unity 2D (C#).
- **Cấu trúc Assembly:**
  - `Assets/Scripts/Core/` (`StardewMini.Core.asmdef`): **100% Pure C#**, tuyệt đối không `using UnityEngine;` hay phụ thuộc UnityEngine.
  - `Assets/Scripts/Data/` (`StardewMini.Data.asmdef`): Lưu trữ/đọc JSON.
  - `Assets/Scripts/UnityApp/` (`StardewMini.UnityApp.asmdef`): UI, Tilemap, Input, Audio.
  - `Assets/Scripts/Tests/` (`StardewMini.Tests.EditMode.asmdef`): NUnit EditMode Tests.

## Quy tắc bắt buộc
- Không sửa các file `.asmdef` để kéo `UnityEngine` vào `StardewMini.Core`.
- Giữ mã nguồn tương thích với trình biên dịch C# của Unity.
- Luôn kiểm tra `git status` sạch, không commit `Library/`, `Temp/`, `obj/`, `bin/`.

## Tiến độ hiện tại
- [x] Khởi tạo Git, `.gitignore` chuẩn Unity, 4 `.asmdef`.
- [x] Tạo khung `.cs` cho `Domain/`, `Patterns/`, `Systems/` trong `Assets/Scripts/Core/`.
- [x] Điền logic cho `Domain/`: `GameEnumsAndExceptions.cs`, `CropBase.cs`, `FarmGridAndTile.cs`, `FarmerAndInventory.cs`.
- [x] Điền logic `Patterns/ToolStrategyAndCropFactory.cs` (Strategy: `IToolStrategy`; Factory: `ICropFactory`, `JsonCropFactory`) và bổ sung `EquippedTool` / `UseEquippedTool` vào `Farmer`.
- [x] Điền logic `Systems/GameSystems.cs` (`TimeWeatherSystem`, `ShopSystem`, `RuleEngine`, `GameSession`).
- [ ] Tầng `Data/` (JSON Config & Save/Load) và Unit Tests (NUnit).
- [ ] Tầng `UnityApp/` (UI, Tilemap, Audio).