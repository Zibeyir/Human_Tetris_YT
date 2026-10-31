using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[System.Serializable]
public class WordEntry
{
    public string text = "Nice!";
    [Tooltip("Bu söz çıxanda çalınacaq səs. Boş qalsa, Default Word Sound çalınır.")]
    public AudioClip sound;
}

[RequireComponent(typeof(AudioSource))]
public class HumanTetrisSequencer : MonoBehaviour
{
    [Header("Scene")]
    public Camera targetCamera;
    public Texture2D comingSoonImage;
    public AudioSource music;

    [Header("Shader")]
    public Shader cutoutShader;
    [Range(0.02f, 0.6f)] public float cutoutThreshold = 0.2f;
    [Range(0f, 1f)] public float silhouetteOpacity = 0.6f;

    [Header("Gate")]
    public float hitDistance = 1.6f;
    [Range(0.4f, 0.95f)] public float panelFraction = 0.72f;
    public float imageAspect = 16f / 9f;

    [Header("Uzaq spawn və yaxınlaşma")]
    [Tooltip("Silüet və Coming Soon bu məsafədə yaranır (metr). Böyük = daha uzaq, daha kiçik görünür.")]
    public float spawnDistance = 40f;
    [Tooltip("Yaxınlaşma əyrisi. Ease-in-out: yavaş başlayır, yavaş bitir.")]
    public AnimationCurve approachCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Yanıb-sönən Quad (sizin obyekt)")]
    //public GameObject blinkObject;
    //public bool blinkFitToPanel = true;
    //public Vector3 blinkLocalPosition = new Vector3(0f, 0f, -0.03f);
    //public int blinkCount = 3;
    //public float blinkInterval = 0.15f;

    [Header("Geri sayım (Canvas TMP mətni)")]
    public TextMeshProUGUI countdownText;
    public float countdownStartScale = 1.4f;

    [Header("Timing (saniyə)")]
    public float fadeInTime = 0.6f;
    public float emptyGateTime = 0.8f;
    public float dropTime = 0.9f;
    public float preCoverWait = 0.8f;
    public float comingSoonHold = 0.6f;
    public float riseTime = 0.8f;
    public float zoomTime = 2.8f;
    [Range(0f, 1f)] public float fadeStart = 0.75f;
    public float fadeOutTime = 1.2f;
    public float wordTime = 1.2f;
    public float bonusTime = 1.5f;

    [Header("Geri sayım rəqəmi")]
    public int baseCountdown = 3;
    public int extraPerLevel = 1;

    [Header("Silüetlər (siyahı sırası = oynanma sırası)")]
    public List<Texture2D> images = new List<Texture2D>();
    public List<WallEntry> walls = new List<WallEntry>();
    [Range(1, 5)] public int defaultDifficulty = 1;

    [Header("Söz tezliyi")]
    [Tooltip("Söz neçə dövrdən bir çıxsın. Min 4, Max 5 = hər dəfə 4 və ya 5 dövrdən bir təsadüfi.")]
    [Min(1)] public int wordEveryMin = 4;
    [Min(1)] public int wordEveryMax = 5;

    [Header("İngilis sözləri (hər sözün öz səsi)")]
    public List<WordEntry> wordEntries = new List<WordEntry>
    {
        new WordEntry { text = "Nice!" },
        new WordEntry { text = "Great!" },
        new WordEntry { text = "Awesome!" },
        new WordEntry { text = "Well Done!" },
        new WordEntry { text = "Superb!" },
        new WordEntry { text = "Keep Going!" },
        new WordEntry { text = "Perfect!" },
        new WordEntry { text = "Amazing!" },
        new WordEntry { text = "Good Job!" },
        new WordEntry { text = "Fantastic!" },
        new WordEntry { text = "You Got This!" },
        new WordEntry { text = "Epic!" },
        new WordEntry { text = "Brilliant!" },
        new WordEntry { text = "Unstoppable!" },
        new WordEntry { text = "On Fire!" },
        new WordEntry { text = "Champion!" },
    };
    [Tooltip("Sözün öz səsi boş qalanda çalınan ehtiyat səs.")]
    public AudioClip defaultWordSound;

    [Header("Bonus şəkil (qapıda)")]
    public List<Texture2D> bonusImages = new List<Texture2D>();
    public int bonusEvery = 4;
    public bool bonusIsCutout = true;

    [Header("Səslər")]
    public AudioClip dropSfx;
    public AudioClip signalSfx;
    public AudioClip countdownSfx;
    public AudioClip whooshSfx;
    [Range(0f, 1f)] public float sfxVolume = 1f;

    [Header("Debug (yazıya bax)")]
    [Tooltip("Aşağıda dövr və silüet nömrəsini göstərir. Videonu çəkməzdən əvvəl söndürün.")]
    public bool showAttemptLabel = true;

    [Header("Control")]
    public bool autoStart = true;

    private WallRig rig;
    private HumanTetrisHUD hud;
    private AudioSource sfx;
    private Shader unlitShader;
    private Coroutine loopRoutine;
    private Queue<int> wordBag = new Queue<int>();
    private int lastWordIndex = -1;
    private int bonusIndex = 0;
    private bool screenIsBlack = true;

    // Render queue: silüet (3000) < Coming Soon (3001) < yanıb-sönən Quad (3002)
    const int SilhouetteQueue = 3000;
    const int ComingSoonQueue = 3001;
    const int BlinkQueue = 3002;

    // ---------- LIFECYCLE ----------

    void Awake()
    {
        sfx = GetComponent<AudioSource>();
        if (targetCamera == null) targetCamera = Camera.main;

        if (cutoutShader == null) cutoutShader = Shader.Find("Custom/PoseCutout");
        unlitShader = Shader.Find("Unlit/Texture");

        if (cutoutShader == null || unlitShader == null)
        {
            Debug.LogError("Shader tapılmadı: Custom/PoseCutout və ya Unlit/Texture.");
            enabled = false;
            return;
        }

        rig = gameObject.AddComponent<WallRig>();
        rig.Init(targetCamera, hitDistance, panelFraction, imageAspect);

        SetupBlinkObject();

        hud = gameObject.AddComponent<HumanTetrisHUD>();
        hud.Build(showAttemptLabel);

        if (countdownText != null) countdownText.gameObject.SetActive(false);
    }

    void Start()
    {
        if (autoStart) StartLoop();
    }

    void SetupBlinkObject()
    {
        //if (blinkObject == null) return;

        //Transform t = blinkObject.transform;
        //t.SetParent(rig.Root, false);
        //t.localPosition = blinkLocalPosition;
        //t.localRotation = Quaternion.identity;
        //if (blinkFitToPanel) t.localScale = new Vector3(rig.PanelW, rig.PanelH, 1f);

        //foreach (var r in blinkObject.GetComponentsInChildren<Renderer>())
        //    r.material.renderQueue = BlinkQueue;

        //blinkObject.SetActive(false);
    }

    [ContextMenu("Restart")]
    public void StartLoop()
    {
        if (loopRoutine != null) StopCoroutine(loopRoutine);
        hud.SetFade(1f);
        screenIsBlack = true;
        loopRoutine = StartCoroutine(MainLoop());
    }

    [ContextMenu("Build Walls From Images")]
    public void BuildWallsFromImages()
    {
        walls.Clear();
        foreach (var tex in images)
        {
            if (tex == null) continue;
            walls.Add(new WallEntry
            {
                image = tex,
                difficulty = defaultDifficulty,
                manualHoldSeconds = 0f,
                poseName = tex.name
            });
        }
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log($"{walls.Count} silüet yaradıldı.");
    }

    // ---------- MAIN LOOP ----------

    IEnumerator MainLoop()
    {
        if (music != null && music.clip != null && !music.isPlaying) music.Play();

        if (walls.Count == 0)
        {
            Debug.LogWarning("Walls boşdur. Əvvəl 'Build Walls From Images' edin.");
            yield break;
        }

        int cycle = 0;
        int untilWord = RollWordGap();

        while (true)
        {
            untilWord--;
            bool showWord = untilWord <= 0;

            yield return PlayCycle(cycle, showWord, untilWord);

            if (showWord) untilWord = RollWordGap();
            cycle++;
        }
    }

    int RollWordGap()
    {
        int min = Mathf.Max(1, wordEveryMin);
        int max = Mathf.Max(min, wordEveryMax);
        return Random.Range(min, max + 1);
    }

    IEnumerator PlayCycle(int cycle, bool showWord, int cyclesToWord)
    {
        int idx = cycle % walls.Count;
        WallEntry pose = walls[idx];

        string wordInfo = showWord ? "söz BU dövrdə" : $"söz {cyclesToWord} dövrdən sonra";
        hud.SetAttempt($"Dövr {cycle + 1}   |   Silüet {idx + 1}/{walls.Count}   |   {wordInfo}");

        if (pose.image == null) yield break;

        float startY = DropStartAt(spawnDistance);

        // A) Boş qapı, uzaqda
        rig.SetDistance(spawnDistance);
        rig.HideFront();
        rig.HideSilhouette();
        //SetBlink(false);
        if (screenIsBlack) yield return Fade(1f, 0f, fadeInTime);
        yield return Wait(emptyGateTime);

        // Bonus (istəyə görə)
        if (bonusImages.Count > 0 && bonusEvery > 0 && cycle % bonusEvery == bonusEvery - 1)
            yield return PlayBonus();

        // B) Silüet arxada yuxarıdan düşür və qapıda qalır
        Material silMat = MakeSilhouetteMat(pose.image);
        rig.ShowSilhouette(silMat);
        rig.SetSilhouetteY(startY);
        yield return Slide(rig.SetSilhouetteY, startY, 0f, dropTime, dropSfx);
        yield return Wait(preCoverWait);

        // C) Coming Soon önə düşür, silüeti örtür, dayanır, yuxarı qalxır
        if (comingSoonImage != null)
        {
            Material csMat = new Material(unlitShader)
            {
                mainTexture = comingSoonImage,
                renderQueue = ComingSoonQueue
            };
            rig.SetFrontY(startY);
            rig.ShowFront(csMat);
            yield return Slide(rig.SetFrontY, startY, 0f, dropTime, dropSfx);
            yield return Wait(comingSoonHold);
            yield return Slide(rig.SetFrontY, 0f, startY, riseTime, null);
            rig.HideFront();
            Destroy(csMat);
        }

        // D) Sizin Quad yanıb-sönür (silüet yanmır)
        //yield return Blink();

        // E) Geri sayım
        yield return Countdown(CountdownFor(pose));

        // F) Silüet uzaqdan yaxınlaşır və gec şəffaflaşır
        yield return Zoom(showWord);
        Destroy(silMat);

        // G) Yalnız söz dövründə
        if (showWord) yield return ShowWord();
    }

    // ---------- ADDIMLAR ----------

    //IEnumerator Blink()
    //{
    //    for (int i = 0; i < blinkCount; i++)
    //    {
    //        SetBlink(true);
    //        PlaySfx(signalSfx);
    //        yield return Wait(blinkInterval);
    //        SetBlink(false);
    //        yield return Wait(blinkInterval);
    //    }
    //}

    //void SetBlink(bool on)
    //{
    //    if (blinkObject != null) blinkObject.SetActive(on);
    //}

    IEnumerator Countdown(int steps)
    {
        if (countdownText != null) countdownText.gameObject.SetActive(true);

        for (int n = steps; n >= 1; n--)
        {
            if (countdownText != null) countdownText.text = n.ToString();
            PlaySfx(countdownSfx);
            yield return Pulse(1f);
        }

        if (countdownText != null) countdownText.gameObject.SetActive(false);
    }

    IEnumerator Pulse(float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            float s = Mathf.Lerp(countdownStartScale, 1f, k);
            if (countdownText != null) countdownText.transform.localScale = Vector3.one * s;
            yield return null;
        }
        if (countdownText != null) countdownText.transform.localScale = Vector3.one;
    }

    IEnumerator Slide(System.Action<float> setY, float from, float to, float dur, AudioClip sound)
    {
        PlaySfx(sound);
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / dur);
            float e = 1f - (1f - u) * (1f - u) * (1f - u);
            setY(Mathf.Lerp(from, to, e));
            yield return null;
        }
        setY(to);
    }

    IEnumerator Zoom(bool toBlack)
    {
        float near = targetCamera.nearClipPlane + 0.05f;
        float invFar = 1f / spawnDistance;
        float invNear = 1f / near;
        PlaySfx(whooshSfx);

        float t = 0f;
        while (t < zoomTime)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / zoomTime);

            // Tərs məsafə üzrə interpolyasiya: ekrandakı ölçü bərabər artır
            float k = approachCurve.Evaluate(u);
            float inv = Mathf.Lerp(invFar, invNear, k);
            rig.SetDistance(1f / inv);

            // Gec və yumşaq şəffaflaşma
            float fadeT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeStart, 1f, u));
            rig.SetSilhouetteAlpha(1f - fadeT);

            yield return null;
        }

        rig.HideSilhouette();

        if (toBlack)
            yield return Fade(0f, 1f, fadeOutTime);
    }

    IEnumerator Fade(float from, float to, float dur)
    {
        if (dur <= 0f)
        {
            hud.SetFade(to);
            screenIsBlack = to >= 1f;
            yield break;
        }

        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            hud.SetFade(Mathf.Lerp(from, to, Mathf.Clamp01(t / dur)));
            yield return null;
        }
        hud.SetFade(to);
        screenIsBlack = to >= 1f;
    }

    IEnumerator ShowWord()
    {
        WordEntry w = NextWord();
        if (w == null || string.IsNullOrEmpty(w.text))
        {
            yield return Wait(0.3f);
            yield break;
        }

        hud.ShowWord(w.text);
        PlaySfx(w.sound != null ? w.sound : defaultWordSound);
        yield return Wait(wordTime);
        hud.HideWord();
    }

    IEnumerator PlayBonus()
    {
        Texture2D tex = bonusImages[bonusIndex % bonusImages.Count];
        bonusIndex++;

        float startY = DropStartAt(spawnDistance);
        Material m = MakeMat(tex, bonusIsCutout);
        rig.SetFrontY(startY);
        rig.ShowFront(m);
        yield return Slide(rig.SetFrontY, startY, 0f, dropTime, dropSfx);
        yield return Wait(bonusTime);
        rig.HideFront();
        Destroy(m);
    }

    // ---------- MƏSAFƏ YARDIMÇILARI ----------

    // Verilmiş məsafədə kameranın yarı görüş hündürlüyü (dünya vahidi)
    float HalfViewAt(float d)
    {
        return d * Mathf.Tan(targetCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
    }

    // Verilmiş məsafədə, qapının tamamilə ekranın yuxarısından kənarda başladığı Y
    float DropStartAt(float d)
    {
        return HalfViewAt(d) + rig.PanelH * 0.75f;
    }

    // ---------- YARDIMÇILAR ----------

    Material MakeSilhouetteMat(Texture2D tex)
    {
        var m = new Material(cutoutShader)
        {
            mainTexture = tex,
            renderQueue = SilhouetteQueue
        };
        m.SetFloat("_Threshold", cutoutThreshold);
        m.SetFloat("_SilhouetteOpacity", silhouetteOpacity);
        m.SetFloat("_Alpha", 1f);
        return m;
    }

    Material MakeMat(Texture2D tex, bool cutout)
    {
        if (cutout)
        {
            var m = new Material(cutoutShader) { mainTexture = tex, renderQueue = SilhouetteQueue };
            m.SetFloat("_Threshold", cutoutThreshold);
            m.SetFloat("_SilhouetteOpacity", silhouetteOpacity);
            m.SetFloat("_Alpha", 1f);
            return m;
        }
        return new Material(unlitShader) { mainTexture = tex };
    }

    int CountdownFor(WallEntry e)
    {
        if (e.manualHoldSeconds > 0f)
            return Mathf.Clamp(Mathf.RoundToInt(e.manualHoldSeconds), 1, 15);
        return Mathf.Clamp(baseCountdown + (e.difficulty - 1) * extraPerLevel, 1, 15);
    }

    WordEntry NextWord()
    {
        if (wordEntries.Count == 0) return null;

        if (wordBag.Count == 0)
        {
            var order = new List<int>();
            for (int i = 0; i < wordEntries.Count; i++) order.Add(i);
            Shuffle(order);

            // Bir sözdən sonra eyni söz dərhal təkrar gəlməsin
            if (order.Count > 1 && order[0] == lastWordIndex)
                (order[0], order[1]) = (order[1], order[0]);

            foreach (int i in order) wordBag.Enqueue(i);
        }

        lastWordIndex = wordBag.Dequeue();
        return wordEntries[lastWordIndex];
    }

    void Shuffle(List<int> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    IEnumerator Wait(float seconds)
    {
        yield return new WaitForSeconds(seconds);
    }

    void PlaySfx(AudioClip clip)
    {
        if (clip != null && sfx != null) sfx.PlayOneShot(clip, sfxVolume);
    }
}