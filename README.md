# Luchi Desktop Pet（露希桌寵）

Windows 桌面寵物「露希」，以 C#、WPF 和 .NET 10 開發。她會待在桌面最上層，自己四處走動，對點擊、拖曳有反應，久沒人理就會看書、難過、最後睡著。

## 建置與執行

需求：Windows 10/11、.NET 10 SDK（含 Windows Desktop 工作負載）。

```powershell
dotnet build Luchi.DesktopPet -c Release
dotnet run --project Luchi.DesktopPet -c Release
```

也可以用 Visual Studio 開啟 `Luchi-Desktop-Pet.slnx` 直接執行。執行檔在 `Luchi.DesktopPet\bin\Release\net10.0-windows\Luchi.DesktopPet.exe`，圖片已內嵌在執行檔內，不需要另外複製素材。

## 打包成單一 exe

要在沒有安裝 .NET 的電腦上執行時，打包成自帶執行階段的單一檔案：

```powershell
dotnet publish Luchi.DesktopPet -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o <輸出資料夾>
```

- 輸出資料夾裡的 `Luchi.DesktopPet.exe`（約 200 MB，內含 .NET 與所有圖片）複製過去就能執行，`.pdb` 是除錯用，不用帶。
- 輸出資料夾請放在專案外面，不要放進 repo。
- 想要小一點的檔案，可以把 `--self-contained true` 改成 `false`，但目標電腦要安裝 .NET 10 桌面執行階段。
- 第一次啟動會先解壓縮，稍微慢一點。沒有簽章，從網路下載的 exe 可能會被 SmartScreen 攔下，點「其他資訊 → 仍要執行」即可。
- 設定檔在每台電腦各自的 `%AppData%\Luchi\settings.json`，不會跟著 exe 走。

## 測試

```powershell
dotnet test Luchi.DesktopPet.Tests
```

xUnit 單元測試，涵蓋不需要開視窗的邏輯：`PetSettings` 的讀寫、預設值與損毀檔案處理，`PetSizing` 的倍率與放不放得下規則，`RoamingGeometry` 的邊界與路線選擇，`GroundGeometry` 的地面與自由落體，`PetDialogue` 的台詞挑選、`NoRepeat` 的不連續重複挑選、`PetTouch` 的頭與身體判定，`IdleLadder` 的久未互動階梯、`ClickReactionPolicy` 的連點生氣規則，`HourlyWavePolicy` 的整點揮手規則，以及 `PetStateMachine` 的狀態轉換（按下、點擊、拖曳、叫回、睡意階梯、整點揮手、邊緣反應、落地）。畫面、動畫與視窗行為沒有自動化測試，仍以 Windows Release 手動驗收為主。

## 操作方式

| 操作 | 反應 |
| --- | --- |
| 左鍵點擊身體 | 露希變開心，隨機說一句話（例如「主人，怎麼了？」）約 3 秒 |
| 左鍵點擊頭 | 圖片上方約 47%（臉和上半部頭髮）。閉上眼睛享受，隨機說一句摸頭的話（例如「嘿嘿，好舒服～」）約 3 秒 |
| 3 秒內連點 5 次 | 生氣，隨機說一句生氣的話（例如「不要一直戳啦！」）；生氣期間繼續點會維持生氣 |
| 按住拖曳 | 驚訝；放開時如果在半空中，她會受重力掉回工作列上，落地瞬間身體壓扁再彈回（約 0.3 秒），之後回到待機。掉落途中再按住可以把她接住 |
| 右鍵 | 設定、隱藏露希、離開 |
| 系統匣圖示 | 右鍵選單：顯示／隱藏、設定、離開；左鍵雙擊顯示露希 |

隱藏或最小化時所有動作都會暫停，叫回後從待機重新開始。

## 行為

- **站在工作列上**：啟動時出現在主螢幕底部中央，腳底踩在工作列上緣；漫遊只在水平方向移動，高度不變。
- **待機小動作**：待機時每隔 14～32 秒，她會自己做一個小動作：打哈欠、伸懶腰或東張西望（不會連續做同一個），約 2～3 秒。正在按著滑鼠、走路或其他狀態時不會做。
- **揮手**：啟動後第一次顯示、每次從隱藏或最小化叫回、每個整點（整點後 5 分鐘內，且她正在待機時）都會揮手一次。叫醒時不揮手。
- **漫遊**：待機一小段時間後，往左或往右走 120～220 px；約 1/4 的機率改走很遠的一段（工作區寬度的 35%～70%），慢慢逛遍整個螢幕。約 30% 的機率會在路上停下來站 1～2 秒。走路時按下滑鼠會立即停步。
- **邊緣反應**：漫遊走到螢幕左右邊緣時，她會停下來往螢幕外張望約 1.8 秒再回到待機（用東張西望的圖，靠左邊緣時左右鏡像）。走去休息角落不會觸發。
- **轉身**：連續兩次走路方向相反時，她會先轉成正面站約 0.22 秒，再往新方向走（沒有專用轉身圖，用正面待機圖當中間格）。只比較「上一次走路的方向」，中間待機或被拖曳不影響；啟動後第一趟不會轉身。
- **久未互動**：從最後一次點擊或拖曳算起。滑鼠移動和漫遊不算互動。要開始看書之前，她會先走到離她比較近的那一側的螢幕底部角落，再坐下來看書、難過、睡覺，不會睡在螢幕中央。關閉漫遊時不走，就地休息。被叫醒後留在原地繼續待機。

  | 時間 | 狀態 |
  | --- | --- |
  | 1 分鐘 | 看書（Reading） |
  | 3 分鐘 | 難過，顯示「主人…不理我嗎？」 |
  | 5 分鐘 | 睡著（Sleepy）；點擊叫醒，顯示揉眼睛的睏倦表情與「唔…主人？」 |

## 設定

右鍵或系統匣選單的「設定」可以調整：

| 項目 | 選項 | 生效時機 |
| --- | --- | --- |
| 啟用漫遊 | 開／關 | 下一次漫遊倒數 |
| 漫遊頻率 | 少（16～40 秒）、中（8～20 秒，預設）、多（4～10 秒） | 下一次漫遊倒數 |
| 走路速度 | 慢 60、中 90（預設）、快 130 px/s | 下一次走路 |
| 說話頻率 | 關、少（8～15 分鐘）、中（4～8 分鐘，預設）、多（1.5～3 分鐘） | 立即重新安排 |
| 角色大小 | 小 75%、中 100%（預設）、大 125%、特大 150%、超大 200% | 立即 |

角色大小會連同對話氣泡一起放大，走路的距離與速度也依比例放大；縮放時腳底位置不變。視窗高度最多占目前螢幕工作區高度的 80%，放不下的檔位不會出現在選單裡（例如 1920×1200 加 150% 的筆電沒有「超大」）。把設定檔帶到較小的螢幕時，會自動退到放得下的最大一檔，不會改掉儲存的設定。

設定存在 `%AppData%\Luchi\settings.json`。刪除這個檔案就會回到預設值；檔案格式錯誤時也會使用預設值。

## 程式結構

`Luchi.DesktopPet` 專案：

| 檔案 | 內容 |
| --- | --- |
| `PetStateMachine.cs`、`SystemPetClock.cs` | 有限狀態機的規則：`Idle`、`Walking`、`Interacting`、`Dragging`、`Falling`、`Reading`、`Sad`、`Sleeping`、`Suspended`。所有狀態切換都經過 `TransitionTo`，依序呼叫執行端的 `ExitState`、`EnterState`。不依賴視窗，時間由 `IPetClock` 提供 |
| `MainWindow.PetState.cs` | 狀態機的執行端：狀態進出時的圖片、氣泡、計時器，以及把滑鼠與計時器事件轉交給狀態機 |
| `MainWindow.Roaming.cs` | 漫遊：路線選擇、Win32 移動視窗、DPI 與工作區邊界處理、途中停頓 |
| `MainWindow.WalkAnimation.cs` | 走路影格（向右、向左各 6 格循環，左右腳輪流抬起，向左是專用影格） |
| `MainWindow.IdleBlink.cs` | 待機眨眼 |
| `MainWindow.Settings.cs`、`PetSettings.cs` | 設定選單與 JSON 設定檔 |
| `MainWindow.EdgePeek.cs` | 邊緣反應：走到邊緣的判定、張望的圖與鏡像 |
| `MainWindow.IdleActions.cs`、`NoRepeat.cs` | 待機小動作：挑動作與依序播放影格（視窗端），以及「隨機挑選但不連續重複」的純函式（台詞也用它） |
| `PetDialogue.cs`、`PetTouch.cs` | 台詞：每種情境一組，隨機挑、不連續重複；點擊位置的頭與身體判定（純函式） |
| `MainWindow.Size.cs`、`PetSizing.cs` | 角色大小：視窗縮放與位置保持（視窗端），倍率與放不放得下的規則（純函式） |
| `MainWindow.xaml(.cs)` | 視窗、系統匣、右鍵選單 |
| `IdleLadder.cs`、`ClickReactionPolicy.cs`、`HourlyWavePolicy.cs` | 不依賴視窗的規則：久未互動的階梯與門檻（預設 1、3、5 分鐘）、連點生氣（3 秒內 5 次）、整點揮手 |
| `MainWindow.Fall.cs`、`GroundGeometry.cs` | 地面與掉落：視窗端的掉落動畫與 Win32 移動，以及地面區域（工作區下緣往下延伸腳底留白）、離地判定與自由落體的純函式 |
| `RoamingGeometry.cs` | 漫遊的路線規則（邊界、目標位置），都是純函式 |
| `PetSpriteFactory.cs` | 把素材統一校準到 280×280 畫布 |

常用調整：睡意階梯在 `IdleLadder.Default`，連點生氣門檻在 `MainWindow.PetState.cs` 的 `_clickPolicy`，停頓機率是 `MainWindow.Roaming.cs` 的 `WalkPauseChance`。

## 新增素材

素材在 `Luchi.DesktopPet\Assets`，以 WPF `Resource` 內嵌，需在 `.csproj` 加 `None Remove` 與 `Resource Include`。

每張圖都要用 `PetSpriteFactory.Create(路徑, 寬, 高, 頭頂 Y, 腳底錨點)` 校準，這樣不同表情切換時角色大小和腳底位置才不會跳動：

1. 量測圖片中不透明像素（alpha > 40）的範圍。
2. 頭頂 Y 取頭髮最高處（排除頭上的特效符號），腳底錨點取最低的鞋底，X 取腳底附近不透明像素的平均位置。
3. 寬高會在執行時驗證，素材版本不對會直接丟出錯誤。

待機小動作的影格（`luchi-yawn-*`、`luchi-stretch-*`、`luchi-look-*`）已對齊到待機圖的比例與腳底位置，統一是 1186×1627（比待機圖多 300 像素的上方空間，讓高舉的雙手不會被裁掉），參數固定為頭頂 Y 321、腳底錨點 (580, 1614)。

已採用的素材與備選素材的取捨紀錄在專案外的角色設定資料夾。與現有素材風格不一致的圖（例如 Happy-1、Idle-1、Idle-3）是刻意不採用的。

## 已知限制

- 角色大小目前固定，沒有設定選項。
- 尚未支援開機自動啟動。
- 畫面、動畫與視窗行為沒有自動化測試，驗收以 Windows Release 手動檢查為主。
