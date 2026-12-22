# 石頭紋理：留裂紋、去髒污

狀態：12/22 已做完，使用者確認可以；圖 `Captures/石紋_對比.png`（量測結果在 `Docs/進度.md`）。預覽圖 `Captures/石紋_預覽.png` 中間那張是截圖合成，不是 Unity 畫面，只當方向參考

## 使用者要的
- 顏色、亮度、燈光照第三版，不要動
- 去掉「髒」，但保留一些紋理，例如地板裂紋；甲、乙（完全沒紋理）太乾淨
- 先不管之前的參考圖

## 髒的來源
舊的 `StoneDetail.png` 把四種東西畫在同一張圖，整個場景用同樣強度（0.8）：
1. 大色塊：0.16，邊緣很硬（×9）→ 牆上像水漬，主要的髒
2. 小斑塊：0.09，邊緣更硬（×14）→ 髒
3. 細雜點：0.07 → 可留
4. 裂痕：0.22 → 地板離鏡頭近，看得出是裂紋；牆離鏡頭約 120，縮成一團黑點，看起來像髒污

地板、柱子、牆、天花板共用 `scene2-2-gate_Material.001`，不能靠換材質分開；要在 shader 用法線分（朝上的面＝地板）。

## 做法
- 貼圖：用下面的產生程式（種子 11，裂紋位置會和第三版一樣），改成兩個通道
  - R＝底紋：大色塊改柔和（×9 → 約 ×2）、拿掉小斑塊、保留細雜點，平均 0.5
  - G＝裂痕遮罩：0＝沒有、1＝裂痕中心
- shader `Detail()`：底紋照舊三面投影；裂痕只乘在朝上的面（`normalWS.y > 0`，三面投影的 w.y）。新增 `_CrackStrength`，預設 0，所以帳篷（`TentCanvas`、`TentRope`）外觀不變
- 石頭材質：`_Tiling` 還原 0.08；底紋 `_DetailStrength` 約 0.35 起；`_CrackStrength` 約 0.35（第三版裂痕的實際深度＝0.22×2×0.8）
- 門洞 `scene2-2-gate_Material.002`：兩個強度都是 0
- 牆面淡底紋若仍看得出重複，再降強度，不要加新花紋
- `StoneDetailGenerator.cs`、`ToonMaterialConverter.cs` 的預設一起改

## 驗收
- 地板裂紋位置和第三版一樣、看得清楚；地板顏色維持約 45,62,127
- 石面 30×30 標準差（左上角 (1070,220)、(830,240)、(140,190)）：介於甲 1.4／2.2／1.4 和第三版 3.7／4.4／2.4 之間
- 門洞看得到漩渦、沒有石紋；帳篷外觀不變
- 對比圖：第三版／這一版，存 `Captures/`

## 拍照和量測
- 進 Play 模式 → `GameFlowController.Instance.StartNode(new MapNodeData(MapNodeType.Enemy, 0, 0, "battle_slime_01"))` → 用 `Camera.main` 渲染到 1205×678 的 RenderTexture（不含 UI、不會拍到教學視窗）。剛進 Play 的第一次 `execute_code` 常會失敗，重送一次即可，先確認畫面上有史萊姆再量
- 休息區（檢查帳篷）：上一步之後叫 `RestNodePanelUI.Show()`，關掉 `MagicPanel`、`InstTutorialPanel`，用 `ScreenCapture`
- 第三版的圖在 `Captures/卡通渲染_對比.png`：戰鬥 y=686 起、休息區 y=1372 起，各 1205×678
- Play 模式裡改的場景物件退出會還原；材質和設定檔不會還原

## 不要動
- 燈光、環境光、後製、`_ShadeColor`、`_Softness`、`_Threshold`、SSAO、陰影距離（現在都是第三版的值）
- 描邊往後推的 0.15；`TentCanvas`、`TentRope` 兩個材質
- 還沒提交的其他變更：不要還原、不要提交
- 某個數值微調 2 次還達不到目標，就停下來問使用者

## 舊貼圖的產生程式（從對話紀錄找回，原圖已被覆蓋）
```csharp
int N = 512; var rnd = new System.Random(11);
System.Func<int,float[,]> lattice = n => { var a = new float[n,n]; for (int i=0;i<n;i++) for (int j=0;j<n;j++) a[i,j]=(float)rnd.NextDouble(); return a; };
System.Func<float[,],float,float,float> noise = (a,u,v) => { int n = a.GetLength(0); float x=u*n, y=v*n; int x0=(int)Mathf.Floor(x), y0=(int)Mathf.Floor(y); float fx=x-x0, fy=y-y0; fx=fx*fx*(3-2*fx); fy=fy*fy*(3-2*fy); int a0=((x0%n)+n)%n, b0=((y0%n)+n)%n, a1=(a0+1)%n, b1=(b0+1)%n; return Mathf.Lerp(Mathf.Lerp(a[a0,b0],a[a1,b0],fx), Mathf.Lerp(a[a0,b1],a[a1,b1],fx), fy); };
var big = lattice(4); var mid = lattice(11); var warp = lattice(24); var fine = lattice(96);
var pts = new Vector2[22]; for (int i=0;i<pts.Length;i++) pts[i] = new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble());
var t = new Texture2D(N,N,TextureFormat.RGB24,false);
for (int x=0;x<N;x++) for (int y=0;y<N;y++) { float u=x/(float)N, v=y/(float)N;
  float m = noise(big,u,v)*0.65f + noise(mid,u,v)*0.35f;
  float g = 0.5f + (Mathf.SmoothStep(0,1,(m-0.44f)*9f) - 0.5f)*0.16f + (Mathf.SmoothStep(0,1,(noise(mid,v+0.37f,u)-0.66f)*14f))*0.09f + (noise(fine,u,v)-0.5f)*0.07f;
  float wu = u + (noise(warp,u,v)-0.5f)*0.07f, wv = v + (noise(warp,v+0.5f,u)-0.5f)*0.07f;
  float d1=9, d2=9; foreach (var p in pts) { float dx = Mathf.Abs(wu-p.x); dx -= Mathf.Floor(dx); dx = Mathf.Min(dx,1-dx); float dy = Mathf.Abs(wv-p.y); dy -= Mathf.Floor(dy); dy = Mathf.Min(dy,1-dy); float d = Mathf.Sqrt(dx*dx+dy*dy); if (d<d1) { d2=d1; d1=d; } else if (d<d2) d2=d; }
  float crack = (1 - Mathf.Clamp01((d2-d1)/0.012f)) * Mathf.SmoothStep(0,1,(noise(mid,u+0.21f,v+0.63f)-0.48f)*8f);
  g -= crack*0.22f;
  g = Mathf.Clamp01(g); t.SetPixel(x,y,new Color(g,g,g)); }
// 匯入設定：sRGB 關、Repeat、anisoLevel 8
```
