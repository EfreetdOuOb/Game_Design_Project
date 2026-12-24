# 全遊戲按鈕統一＋淘汰黑金框

狀態：使用者 12/24 定案。文字按鈕分三種顏色；**紙條只用在紙張頁面，跟紙張不搭的頁面用框款按鈕**；圖示按鈕不動；黑金色的按鈕（`dadadadada.png`）和大框（`DAdasdad.png`）都不再使用。
樣子看 `按鈕方案.png`；圖在 `圖層/`，匯入到 `Assets/Resource/UI/UI更新/按鈕/`（`未採用_紙條/` 不要匯入）。接在寶箱丙版和事件頁之後做。

## 一、按鈕
框款每張 760×248（按鈕本體約 336×84 設計單位，四周留白給陰影），各狀態畫布相同；紙條每張 840×300。
- 用 Button 的 Sprite Swap：平常／滑過（Highlighted）／按下（Pressed）／不能按（Disabled，三色共用）。Selected 用平常圖，點完不能卡在金邊。
- 圖設 Sliced，只橫向拉長，左右尖角不能變形；可點範圍跟看到的按鈕差不多，不要沿用黑金圖 500×281 的大片留白。
- 保留現有 `ButtonMotion` 的縮放和聲音，不另外加。
- 字色 #F7E6CC，框鈕不能按 #8B8172；紙條_亮的字 #2A1D0E，紙條_不能按 #5A5247。字放在按鈕本體中央（畫布中心略偏左上）。按下時字往右下移一點，沒有現成做法就省略。
- 做成共用預製物或樣式資產，之後新按鈕直接拿來用，不必改清單或程式。

| 樣式 | 按鈕（`Canvas/` 底下） |
|---|---|
| 框鈕_主要 | `TreasureEncounterPanel/.../Button (Legacy)` 收下、`ShopEncounterPanel/PurchaseBtn`、`RestEncounterPanel/RestBtn`、`RestEncounterPanel/MeditateBtn`、`CompleteNodePanel/nextBtn`（Next 改「下一步」）、`GameOverPanel/RESBtn` |
| 框鈕_次要 | `ShopEncounterPanel/CloseBtn`（Close 改「關閉」）、`SkillListScreen/CloseButton`、`SettingsScreen/Card/CloseButton`、`SkillRewardScreen/ContinueButton`、`MeditateScreen/ReturnButton`、`RestEncounterPanel/CloseBtn`、`BossVictoryPanel/DialoguePanel/SkipButton` |
| 框鈕_離開 | `GameOverPanel/EndGame`、`BossVictoryPanel/ReturnToTitlePanel/ReturnButton` |
| 紙條_暗 | 只有 `EventEncounterPanel/CloseBtn` |
| 紙條_亮 | 只有 `RelicShopSlot` 預製物的購買；買不起、已售出用 紙條_不能按 |
| 不動 | 地圖／技能書／設定／`?` 等圖示按鈕、教學書的書籤和目錄、全螢幕透明點擊區、`CompleteNodePanel/EndGameButton`（沒有圖，先確認有沒有在用，回報即可） |

購買鈕原本買不起、已售出時的行為和文字不變，只是改用不能按的圖。字是程式設定的要改程式裡的字，不要只改場景。

## 二、淘汰黑金大框
| 位置 | 換成 |
|---|---|
| `EventEncounterPanel` | 事件紙張（另一份規格） |
| `SkillRewardScreen`、`MeditateScreen`、`SkillListScreen`（預製物和場景） | `圖層/大框_丙.png`（1920×1080，全螢幕，直接替換） |
| `RestEncounterPanel` | 休息區已改 3D，先看這張圖是否還顯示：沒顯示就把引用清掉；有顯示就換 大框_丙 |

換底色後，這三頁原本配黑底的字和技能列要看得清楚；只在看不清楚時調字色，排版不動。

## 三、商店商品卡面（使用者 12/24 選甲：紙張款）
樣子看 `商品卡面兩款.png` 左半邊（甲）。只動 `RelicShopSlot` 的外觀，購買、買不起、已售出、懸浮說明的行為不變。
- 底圖換 `圖層/商品卡_紙張.png`（780×1236，直接拉滿，不用 Sliced）。以卡片 240×390 為準，圖片範圍是 x −8～252、y −8～404（往下為正），含右下錯位陰影；三張卡的陰影不能被切掉或蓋到隔壁卡。
- 位置（卡片座標，中心點）：商品圖 (124, 124)、約 140 見方，沿用現有依輪廓面積縮放；名稱 (118, 232)、字級 23 粗、#2A1D0E；價格 (118, 294)、字級 24 粗、#741A1A；購買鈕本體中心 (118, 338)、寬 156×高 40（使用者 12/24 說原本貼紙邊太近：現在鈕底到紙的下緣約 26，左右各約 38；價格和鈕之間仍要有空隙，視覺上左右置中）。
- 折扣價：買到折扣遺物後，其他還沒賣出的卡片要立刻顯示新價格，跟實際扣款一樣。原因是 `RelicShopSlotUI` 的價格只在 `Setup` 寫一次；`RefreshAffordable` 已經有算現價，在那裡一併更新文字（價格有變才寫）。已售出的維持「已售出」。
- 名稱維持最多兩行，長名稱往上長，不能壓到內框線、商品圖或價格。

## 驗收
- 商品卡：三張一般商品、長名稱、買不起、已售出各看一次，懸浮說明照常出現。
- `Assets/Scenes`、`Assets/Prefab`、`Assets/Scripts` 裡搜不到這兩張黑金圖的 GUID（`f2c9f27dcedf1624cb9ac22d9267e984`、`65ab87ffae376f749bc08272ac321940`）。圖檔本身先留著，不刪；`Assets/_Recovery` 不管。
- Play 模式逐頁截圖存 `Captures/按鈕統一/`：寶箱、事件、商店（買得起、買不起）、休息、冥想、技能獎勵、技能列、設定、勝利、失敗、打贏王。
- 每顆按鈕的四種狀態主要、次要、離開各看過一顆；所有換過的按鈕點下去功能照舊；圖示按鈕沒變。
- Console 沒有新錯誤。真滑鼠和聲音由使用者試。
