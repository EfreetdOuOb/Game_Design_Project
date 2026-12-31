using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 事件頁上的三顆骰子動畫：從紙張右邊滾進來、彈兩下、一顆一顆停，顯示總和；
/// 贏了金幣飛到金幣欄，輸了骰子變暗滑出去。點一下畫面直接跳到結果。
/// 點數和輸贏在開始前就決定好了，這裡只負責演，演完（或跳過、被關掉）呼叫一次 done。
/// </summary>
public class EventDiceView : MonoBehaviour
{
    private const float DieSize = 130f;
    private const float FloorY = -70f;
    private const float StartX = 900f;
    private const float FirstStop = 1f;
    private const float StopGap = 0.25f;
    private const float SumDelay = 0.1f;
    private const float FaceInterval = 0.08f;
    private const float BounceHeight = 120f;
    private const int CoinCount = 8;
    private static readonly float[] RestX = { 20f, 190f, 360f };
    private static readonly Vector2 SumPosition = new Vector2(190f, -188f);

    private static readonly Color32 Ink = new Color32(0x1C, 0x12, 0x0B, 0xFF);
    private static readonly Color32 Face = new Color32(0xFF, 0xF6, 0xE4, 0xFF);
    private static readonly Color32 Shade = new Color32(0x9A, 0x6A, 0x4E, 0xFF);
    private static readonly Color32 RedPip = new Color32(0x8A, 0x1E, 0x1A, 0xFF);
    private static readonly Color32 CoinGold = new Color32(0xFF, 0xC2, 0x1A, 0xFF);
    private static readonly Color32 SumColor = new Color32(0xFF, 0xF6, 0xE4, 0xFF);
    private static readonly Color32 SumLost = new Color32(0x5A, 0x46, 0x38, 0xFF);

    // 九宮格上的點位（x, y 各 -1、0、1）
    private static readonly int[][] Pips =
    {
        new[] { 4 }, new[] { 2, 6 }, new[] { 2, 4, 6 }, new[] { 0, 2, 6, 8 }, new[] { 0, 2, 4, 6, 8 },
        new[] { 0, 2, 3, 5, 6, 8 }
    };

    private class Die
    {
        public RectTransform root;
        public RectTransform body;
        public readonly UiShape[] pips = new UiShape[9];
        public CanvasGroup group;
        public int face;
        public bool stopped;
    }

    private Die[] dice;
    private Text sum;
    private RectTransform[] coins;
    private int[] faces;
    private bool win;
    private Vector2 coinTarget;
    private Action done;
    private Coroutine routine;
    private SoundCue stopSound;
    private bool interrupted;

    public bool IsRolling => done != null;

    /// <param name="results">三顆的點數（1～6）</param>
    /// <param name="goldPosition">金幣欄，在這個物件座標系裡的位置</param>
    public void Roll(int[] results, bool won, Vector2 goldPosition, SoundCue sound, Action onDone)
    {
        Build();
        Clear();
        faces = results;
        win = won;
        coinTarget = goldPosition;
        stopSound = sound;
        done = onDone;
        gameObject.SetActive(true);
        routine = StartCoroutine(Play());
    }

    /// <summary>直接跳到結果</summary>
    public void Skip()
    {
        if (done == null)
            return;

        if (routine != null)
            StopCoroutine(routine);

        ShowResult();
        Finish();
    }

    /// <summary>全部收掉（換事件時）</summary>
    public void Clear()
    {
        if (routine != null)
            StopCoroutine(routine);

        routine = null;
        done = null;
        interrupted = false;
        if (dice == null)
            return;

        foreach (Die die in dice)
            die.root.gameObject.SetActive(false);

        foreach (RectTransform coin in coins)
            coin.gameObject.SetActive(false);

        sum.enabled = false;
    }

    // 面板被藏起來時協程會停；關閉途中不能動 UI，下次出現時再結清
    private void OnDisable()
    {
        interrupted = done != null;
    }

    private void Update()
    {
        if (!interrupted)
            return;

        interrupted = false;
        Skip();
    }

    private void ShowResult()
    {
        for (int i = 0; i < dice.Length; i++)
        {
            Die die = dice[i];
            die.stopped = true;
            SetFace(die, faces[i]);
            die.root.anchoredPosition = new Vector2(RestX[i], FloorY);
            die.body.localEulerAngles = Vector3.zero;
            die.body.localScale = Vector3.one;
            die.group.alpha = 1f;
            die.root.gameObject.SetActive(win);
        }

        foreach (RectTransform coin in coins)
            coin.gameObject.SetActive(false);

        ShowSum();
    }

    private void Finish()
    {
        routine = null;
        Action callback = done;
        done = null;
        callback?.Invoke();
    }

    private void ShowSum()
    {
        sum.text = faces[0] + "＋" + faces[1] + "＋" + faces[2] + "＝" + (faces[0] + faces[1] + faces[2]);
        sum.color = win ? (Color)CoinGold : (Color)SumLost;
        sum.enabled = true;
    }

    private IEnumerator Play()
    {
        for (int i = 0; i < dice.Length; i++)
        {
            Die die = dice[i];
            die.stopped = false;
            die.group.alpha = 1f;
            die.root.gameObject.SetActive(true);
            die.root.anchoredPosition = new Vector2(StartX + i * 110f, FloorY);
            SetFace(die, UnityEngine.Random.Range(1, 7));
        }

        float elapsed = 0f;
        float nextFace = 0f;
        float end = FirstStop + StopGap * (dice.Length - 1) + SumDelay;
        while (elapsed < end)
        {
            yield return null;
            if (ClickedToSkip())
            {
                Skip();
                yield break;
            }

            elapsed += Step;
            bool change = elapsed >= nextFace;
            if (change)
                nextFace += FaceInterval;

            for (int i = 0; i < dice.Length; i++)
                Move(dice[i], i, elapsed, change);
        }

        ShowSum();
        yield return Wait(win ? 0.25f : 0.35f);
        if (win)
            yield return FlyCoins();
        else
            yield return SlideOut();

        Skip();
    }

    private void Move(Die die, int index, float elapsed, bool changeFace)
    {
        float stopAt = FirstStop + StopGap * index;
        float p = Mathf.Clamp01(elapsed / stopAt);
        float ease = 1f - (1f - p) * (1f - p);
        float x = Mathf.Lerp(StartX + index * 110f, RestX[index], ease);
        // 前八成的時間彈兩下，一下比一下低
        float hop = Mathf.Clamp01(p / 0.8f);
        float y = FloorY + Mathf.Abs(Mathf.Sin(hop * Mathf.PI * 2f)) * BounceHeight * (hop < 0.5f ? 1f : 0.45f);
        die.root.anchoredPosition = new Vector2(x, y);
        die.body.localEulerAngles = new Vector3(0f, 0f, (1f - ease) * 720f);

        if (p < 1f)
        {
            if (changeFace)
                SetFace(die, die.face % 6 + 1 + UnityEngine.Random.Range(0, 2));
            return;
        }

        if (!die.stopped)
        {
            die.stopped = true;
            SetFace(die, faces[index]);
            GameAudio.Play(stopSound, 1f + 0.12f * index);
        }

        // 停下那一刻壓扁一下
        float since = elapsed - stopAt;
        float squash = since < 0.14f ? Mathf.Sin(since / 0.14f * Mathf.PI) * 0.14f : 0f;
        die.body.localScale = new Vector3(1f + squash, 1f - squash, 1f);
    }

    private IEnumerator FlyCoins()
    {
        const float flight = 0.4f;
        const float stagger = 0.04f;
        for (float t = 0f; t < flight + stagger * CoinCount; t += Step)
        {
            for (int i = 0; i < coins.Length; i++)
            {
                float p = Mathf.Clamp01((t - i * stagger) / flight);
                coins[i].gameObject.SetActive(p > 0f && p < 1f);
                Vector2 from = SumPosition + new Vector2((i % 3 - 1) * 40f, 30f);
                Vector2 position = Vector2.Lerp(from, coinTarget, p * p);
                position.y += Mathf.Sin(p * Mathf.PI) * 90f;
                coins[i].anchoredPosition = position;
            }

            yield return null;
            if (ClickedToSkip())
                yield break;
        }
    }

    private IEnumerator SlideOut()
    {
        const float duration = 0.4f;
        for (float t = 0f; t < duration; t += Step)
        {
            float p = t / duration;
            for (int i = 0; i < dice.Length; i++)
            {
                dice[i].group.alpha = Mathf.Lerp(1f, 0.35f, p * 3f);
                Tint(dice[i], Mathf.Clamp01(p * 3f));
                dice[i].root.anchoredPosition = new Vector2(RestX[i] + p * p * StartX, FloorY);
            }

            yield return null;
            if (ClickedToSkip())
                yield break;
        }
    }

    private IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Step)
        {
            yield return null;
            if (ClickedToSkip())
            {
                Skip();
                yield break;
            }
        }
    }

    // 單幀最多算 0.05 秒，卡頓時才不會整段跳過
    private static float Step => Mathf.Min(Time.unscaledDeltaTime, 0.05f);

    private static bool ClickedToSkip()
    {
        return Pointer.current != null && Pointer.current.press.wasPressedThisFrame;
    }

    private static void Tint(Die die, float amount)
    {
        Color tint = Color.Lerp(Color.white, new Color(0.4f, 0.4f, 0.4f, 1f), amount);
        foreach (UiShape shape in die.body.GetComponentsInChildren<UiShape>(true))
            shape.color = tint;
    }

    private void SetFace(Die die, int face)
    {
        die.face = (face - 1) % 6 + 1;
        Tint(die, 0f);
        for (int i = 0; i < die.pips.Length; i++)
            die.pips[i].enabled = Array.IndexOf(Pips[die.face - 1], i) >= 0;

        // 一點是紅的
        die.pips[4].Paint(new UiShape.Band(die.face == 1 ? RedPip : Ink));
    }

    private void Build()
    {
        if (dice != null)
            return;

        dice = new Die[3];
        for (int i = 0; i < dice.Length; i++)
        {
            Die die = dice[i] = new Die();
            die.root = UiPaint.Node("Die" + i, transform, Vector2.zero, new Vector2(DieSize, DieSize));
            die.group = die.root.gameObject.AddComponent<CanvasGroup>();
            die.body = UiPaint.Node("Body", die.root, Vector2.zero, new Vector2(DieSize, DieSize));

            UiShape shadow = UiShape.Create("Shadow", die.body);
            shadow.Set(Square(new Vector2(9f, -9f)), new UiShape.Band(Shade));
            UiShape face = UiShape.Create("Face", die.body);
            face.Set(Square(Vector2.zero), new UiShape.Band(Ink, 7f), new UiShape.Band(Face));

            for (int p = 0; p < 9; p++)
            {
                die.pips[p] = UiShape.Create("Pip" + p, die.body);
                Vector2 at = new Vector2(p % 3 - 1, 1 - p / 3) * DieSize * 0.25f;
                die.pips[p].Set(UiShape.Circle(p == 4 ? 14f : 12f, at, 24), new UiShape.Band(Ink));
            }
        }

        sum = UiPaint.Label("Sum", transform, SumPosition, 66f, SumColor, Ink);

        coins = new RectTransform[CoinCount];
        for (int i = 0; i < coins.Length; i++)
        {
            coins[i] = UiPaint.Node("Coin" + i, transform, Vector2.zero, new Vector2(44f, 44f));
            UiShape coin = UiShape.Create("Shape", coins[i]);
            coin.Set(UiShape.Circle(22f, default, 32), new UiShape.Band(Ink, 4f),
                new UiShape.Band(new Color32(0xB8, 0x7C, 0x10, 0xFF), 4f), new UiShape.Band(CoinGold));
        }

        Clear();
    }

    private static Vector2[] Square(Vector2 offset)
    {
        float h = DieSize * 0.5f;
        return UiShape.Rounded(new[]
        {
            offset + new Vector2(-h, -h), offset + new Vector2(h, -h), offset + new Vector2(h, h), offset + new Vector2(-h, h)
        }, 24f);
    }
}
