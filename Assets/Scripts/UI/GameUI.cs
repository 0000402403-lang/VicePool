using UnityEngine;
using UnityEngine.UI;

/// <summary>HUD, pausa, configurações, aviso de fase e tela de Fim de Jogo. Só escuta os eventos do jogo.</summary>
public class GameUI : MonoBehaviour
{
    GameStateMachine gsm;
    BallRegistry reg;

    Image[][] dots = new Image[2][];
    Outline[] panelOutline = new Outline[2];
    Text[] names = new Text[2];
    Text phaseText, scoreText, ruleText, msgText, hintText, chosenText, bannerText, bannerSub, endWinner, endScore;
    Image powerFill;
    GameObject pausePanel, pauseBox, settingsPanel, endPanel, bannerPanel;
    float power, powerShown, msgTimer, bannerTimer;
    Outline bannerOutline;
    float[][] dotScale = new float[2][];
    bool[][] dotOn = new bool[2][];
    Text powerPct;
    GameObject phaseSelPanel;
    static Sprite _ballSprite, _glossSprite;
    Color msgColor = Color.white;

    void Awake()
    {
        UIKit.EnsureEventSystem();
        BuildHud();
        BuildPause();
        BuildEnd();
        BuildBanner();
    }

    void OnEnable()
    {
        GameEvents.OnHudDirty += Refresh;
        GameEvents.OnStateChanged += OnState;
        GameEvents.OnMessage += ShowMsg;
        GameEvents.OnFoul += ShowFoul;
        GameEvents.OnPowerChanged += OnPower;
        GameEvents.OnPauseChanged += OnPause;
        GameEvents.OnPhaseEnded += OnPhaseEnded;
        GameEvents.OnPhaseStarted += OnPhaseStarted;
        GameEvents.OnMatchEnded += OnMatchEnded;
    }

    void OnDisable()
    {
        GameEvents.OnHudDirty -= Refresh;
        GameEvents.OnStateChanged -= OnState;
        GameEvents.OnMessage -= ShowMsg;
        GameEvents.OnFoul -= ShowFoul;
        GameEvents.OnPowerChanged -= OnPower;
        GameEvents.OnPauseChanged -= OnPause;
        GameEvents.OnPhaseEnded -= OnPhaseEnded;
        GameEvents.OnPhaseStarted -= OnPhaseStarted;
        GameEvents.OnMatchEnded -= OnMatchEnded;
    }

    // ---------------- construção ----------------
    // esfera sombreada em tons de cinza (o Image.color pinta a bola)
    static Sprite BallSprite()
    {
        if (_ballSprite != null) return _ballSprite;
        const int S = 96;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, true);
        var px = new Color32[S * S];
        Vector3 L = new Vector3(-0.45f, 0.55f, 0.70f).normalized;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = ((x + 0.5f) / S - 0.5f) * 2f, dy = ((y + 0.5f) / S - 0.5f) * 2f;
                float r2 = dx * dx + dy * dy;
                float r = Mathf.Sqrt(r2);
                if (r >= 1f) { px[y * S + x] = new Color32(255, 255, 255, 0); continue; }
                float z = Mathf.Sqrt(1f - r2);
                float diff = Mathf.Clamp01(Vector3.Dot(new Vector3(dx, dy, z), L));
                float v = 0.38f + 0.72f * diff;
                float edge = 1f - Mathf.SmoothStep(0.93f, 1f, r);
                byte g = (byte)(Mathf.Clamp01(v) * 255f);
                px[y * S + x] = new Color32(g, g, g, (byte)(edge * 255f));
            }
        t.SetPixels32(px);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        t.Apply(true);
        _ballSprite = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
        return _ballSprite;
    }

    static Sprite GlossSprite()
    {
        if (_glossSprite != null) return _glossSprite;
        var t = Tex.Radial(32, Color.white, 2.2f);
        t.filterMode = FilterMode.Bilinear;
        _glossSprite = Sprite.Create(t, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), 100f);
        return _glossSprite;
    }

    // encaixe escuro + bola brilhante (aparece com animação quando a bola sai da mesa)
    void MakeDot(Transform panel, int p, int i, bool left)
    {
        float size = i == 6 ? 42f : 35f;
        float x = (left ? 128f : -128f) + (left ? 1f : -1f) * i * 47f;
        Color ring = i == 6 ? Palette.Dourado : GameRules.PlayerColor(p);

        var sock = UIKit.NewImage(panel, "Encaixe" + i, Tex.Circle(), new Color(0.02f, 0.008f, 0.06f, 0.95f));
        UIKit.Place(sock.rectTransform, new Vector2(left ? 0f : 1f, 0f), new Vector2(x, 18f), new Vector2(size, size));
        sock.rectTransform.pivot = new Vector2(left ? 0f : 1f, 0f);
        var ol = sock.gameObject.AddComponent<Outline>();
        ol.effectColor = Palette.A(ring, i == 6 ? 0.7f : 0.45f);
        ol.effectDistance = new Vector2(2f, -2f);

        var ball = UIKit.NewImage(sock.transform, "Bola", BallSprite(), Color.white);
        UIKit.Stretch(ball.rectTransform);
        ball.rectTransform.offsetMin = new Vector2(2f, 2f);
        ball.rectTransform.offsetMax = new Vector2(-2f, -2f);
        ball.rectTransform.localScale = Vector3.zero;

        var gl = UIKit.NewImage(ball.transform, "Brilho", GlossSprite(), new Color(1f, 1f, 1f, 0.9f));
        UIKit.Place(gl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-size * 0.15f, size * 0.17f), new Vector2(size * 0.36f, size * 0.24f));
        gl.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        gl.rectTransform.anchoredPosition = new Vector2(-size * 0.15f, size * 0.17f);

        dots[p][i] = ball;
    }

    void BuildHud()
    {
        var canvas = UIKit.CreateCanvas("Canvas", 10);
        canvas.transform.SetParent(transform, false);
        var hud = new GameObject("HUD", typeof(RectTransform));
        hud.transform.SetParent(canvas.transform, false);
        UIKit.Stretch(hud.GetComponent<RectTransform>());

        for (int p = 0; p < 2; p++)
        {
            bool left = p == 0;
            Color pc = GameRules.PlayerColor(p);
            var panel = UIKit.Panel(hud.transform, "Jogador" + (p + 1), Palette.A(Palette.Painel, 0.88f));
            UIKit.Place(panel.rectTransform, new Vector2(left ? 0f : 1f, 1f), new Vector2(left ? 30f : -30f, -30f), new Vector2(480f, 140f));
            panelOutline[p] = panel.gameObject.AddComponent<Outline>();
            panelOutline[p].effectColor = Palette.A(pc, 0.4f);
            panelOutline[p].effectDistance = new Vector2(3f, -3f);

            var av = UIKit.NewImage(panel.transform, "Avatar", Tex.Circle(), pc);
            UIKit.Place(av.rectTransform, new Vector2(left ? 0f : 1f, 0.5f), new Vector2(left ? 16f : -16f, 0f), new Vector2(96f, 96f));
            var num = UIKit.Label(av.transform, "Num", (p + 1).ToString(), 62, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            UIKit.Stretch(num.rectTransform);

            names[p] = UIKit.Label(panel.transform, "Nome", GameRules.PlayerName(p), 40, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            UIKit.Place(names[p].rectTransform, new Vector2(0.5f, 1f), new Vector2(left ? 65f : -65f, -14f), new Vector2(300f, 54f));
            names[p].fontSize = 38;

            dots[p] = new Image[7];
            dotScale[p] = new float[7];
            dotOn[p] = new bool[7];
            for (int i = 0; i < 7; i++) MakeDot(panel.transform, p, i, left);
        }

        phaseText = UIKit.Label(hud.transform, "Fase", "", 48, Palette.HotPink, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic, true);
        UIKit.Place(phaseText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(760f, 64f));
        phaseText.rectTransform.pivot = new Vector2(0.5f, 1f);
        scoreText = UIKit.Label(hud.transform, "Serie", "", 30, Palette.Ciano, TextAnchor.MiddleCenter, FontStyle.Bold, true);
        UIKit.Place(scoreText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(760f, 46f));
        scoreText.rectTransform.pivot = new Vector2(0.5f, 1f);
        ruleText = UIKit.Label(hud.transform, "Regra", "", 24, Color.white, TextAnchor.UpperCenter, FontStyle.Italic, true);
        UIKit.Place(ruleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(640f, 70f));
        ruleText.rectTransform.pivot = new Vector2(0.5f, 1f);
        ruleText.horizontalOverflow = HorizontalWrapMode.Wrap;

        // barra de força (vertical)
        var pBox = UIKit.Panel(hud.transform, "BarraForca", Palette.A(Palette.Painel, 0.85f));
        UIKit.Place(pBox.rectTransform, new Vector2(1f, 0.5f), new Vector2(-50f, 0f), new Vector2(84f, 460f));
        pBox.rectTransform.pivot = new Vector2(1f, 0.5f);
        var pOl = pBox.gameObject.AddComponent<Outline>();
        pOl.effectColor = Palette.A(Palette.Ciano, 0.8f); pOl.effectDistance = new Vector2(3f, -3f);
        powerFill = UIKit.NewImage(pBox.transform, "Preenchimento", Tex.VerticalGradient("power", Palette.Ciano, Palette.HotPink), Color.white);
        powerFill.rectTransform.anchorMin = new Vector2(0f, 0f); powerFill.rectTransform.anchorMax = new Vector2(1f, 1f);
        powerFill.rectTransform.offsetMin = new Vector2(14f, 14f); powerFill.rectTransform.offsetMax = new Vector2(-14f, -14f);
        powerFill.type = Image.Type.Filled;
        powerFill.fillMethod = Image.FillMethod.Vertical;
        powerFill.fillOrigin = (int)Image.OriginVertical.Bottom;
        powerFill.fillAmount = 0f;

        // "FORÇA" centralizada exatamente sobre a barra (centro da barra = 92 px da borda direita)
        var pl = UIKit.Label(hud.transform, "ForcaTxt", "FORÇA", 28, Palette.Ciano, TextAnchor.MiddleCenter, FontStyle.Bold, true);
        UIKit.Place(pl.rectTransform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(160f, 40f));
        pl.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        pl.rectTransform.anchoredPosition = new Vector2(-92f, 262f);
        powerPct = UIKit.Label(hud.transform, "ForcaPct", "0%", 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true);
        UIKit.Place(powerPct.rectTransform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(160f, 40f));
        powerPct.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        powerPct.rectTransform.anchoredPosition = new Vector2(-92f, -262f);

        // mensagem central
        msgText = UIKit.Label(hud.transform, "Mensagem", "", 46, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true);
        UIKit.Place(msgText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 240f), new Vector2(1500f, 80f));
        msgText.rectTransform.pivot = new Vector2(0.5f, 0f);
        msgText.color = new Color(1f, 1f, 1f, 0f);

        hintText = UIKit.Label(hud.transform, "Dica", "", 34, Palette.Dourado, TextAnchor.MiddleCenter, FontStyle.Bold, true);
        UIKit.Place(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1500f, 60f));
        hintText.rectTransform.pivot = new Vector2(0.5f, 0f);
        chosenText = UIKit.Label(hud.transform, "Escolhida", "", 30, Palette.Ciano, TextAnchor.MiddleCenter, FontStyle.Bold, true);
        UIKit.Place(chosenText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(900f, 50f));
        chosenText.rectTransform.pivot = new Vector2(0.5f, 0f);
        // (sem legenda de controles dentro do jogo)
    }

    // ---------------- escolha da fase (melhor de 3 na mesma fase) ----------------
    void BuildPhaseSelect()
    {
        if (phaseSelPanel != null) return;
        var g = GameStateMachine.Instance;
        if (g == null || g.phases == null) return;

        Image box;
        phaseSelPanel = Overlay("EscolhaFase", "Escolha a fase", Palette.HotPink, out box);
        box.rectTransform.sizeDelta = new Vector2(1000f, 820f);

        var sub = UIKit.Label(box.transform, "Sub", "Melhor de 3 partidas na fase escolhida", 32, Palette.Ciano, TextAnchor.MiddleCenter, FontStyle.Bold, true);
        UIKit.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(900f, 46f));
        sub.rectTransform.pivot = new Vector2(0.5f, 1f);

        float[] ys = { 100f, -70f, -240f };
        for (int i = 0; i < g.phases.Length && i < 3; i++)
        {
            int idx = i;
            var cfg = g.phases[i];
            UIKit.NeonButton(box.transform, cfg.displayName + " - " + cfg.difficulty, new Vector2(0f, ys[i]), new Vector2(820f, 100f), cfg.neonColor,
                () => { var gm = GameStateMachine.Instance; if (gm != null) gm.SelectPhase(idx); }, 44);
            var rule = UIKit.Label(box.transform, "Regra" + i, cfg.ruleText, 22, Color.white, TextAnchor.UpperCenter, FontStyle.Italic, true);
            UIKit.Place(rule.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, ys[i] - 50f), new Vector2(880f, 56f));
            rule.rectTransform.pivot = new Vector2(0.5f, 1f);
            rule.rectTransform.anchoredPosition = new Vector2(0f, ys[i] - 54f);
            rule.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        UIKit.NeonButton(box.transform, "Menu Principal", new Vector2(0f, -360f), new Vector2(380f, 64f), Palette.Violeta, () => { var gm = GameStateMachine.Instance; if (gm != null) gm.GoToMenu(); }, 30);

        // fica por baixo da pausa (ESC continua funcionando)
        phaseSelPanel.transform.SetSiblingIndex(pausePanel.transform.GetSiblingIndex());
        phaseSelPanel.SetActive(false);
    }

    void OnState(GameStateId id)
    {
        if (id == GameStateId.PhaseSelect)
        {
            BuildPhaseSelect();
            if (phaseSelPanel != null) phaseSelPanel.SetActive(true);
            bannerPanel.SetActive(false);
        }
        else if (phaseSelPanel != null) phaseSelPanel.SetActive(false);
    }

    GameObject Overlay(string name, string title, Color titleColor, out Image box)
    {
        var root = new GameObject(name, typeof(RectTransform));
        root.transform.SetParent(transform.GetChild(0), false);
        UIKit.Stretch(root.GetComponent<RectTransform>());
        var dim = UIKit.Panel(root.transform, "Escurecer", new Color(0.02f, 0f, 0.06f, 0.78f), false);
        UIKit.Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        box = UIKit.Panel(root.transform, "Caixa", Palette.A(Palette.Painel, 0.96f));
        UIKit.Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 700f));
        var ol = box.gameObject.AddComponent<Outline>();
        ol.effectColor = Palette.A(titleColor, 0.9f); ol.effectDistance = new Vector2(3f, -3f);
        var t = UIKit.Label(box.transform, "Titulo", title, 92, titleColor, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic, true);
        UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(720f, 120f));
        t.rectTransform.pivot = new Vector2(0.5f, 1f);
        return root;
    }

    void BuildPause()
    {
        Image box;
        pausePanel = Overlay("Pausa", "Pausado", Palette.HotPink, out box);
        pauseBox = box.gameObject;
        UIKit.NeonButton(box.transform, "Continuar", new Vector2(0f, 80f), new Vector2(520f, 92f), Palette.HotPink, () => gsm.SetPaused(false), 40);
        UIKit.NeonButton(box.transform, "Configurações", new Vector2(0f, -30f), new Vector2(520f, 92f), Palette.Ciano, () => { pauseBox.SetActive(false); settingsPanel.SetActive(true); }, 40);
        UIKit.NeonButton(box.transform, "Menu Principal", new Vector2(0f, -140f), new Vector2(520f, 92f), Palette.Violeta, () => gsm.GoToMenu(), 40);
        UIKit.NeonButton(box.transform, "Sair do Jogo", new Vector2(0f, -250f), new Vector2(520f, 92f), Palette.Laranja, () => gsm.QuitGame(), 40);
        pausePanel.SetActive(false);

        settingsPanel = SettingsPanel.Build(pausePanel.transform, () => { settingsPanel.SetActive(false); pauseBox.SetActive(true); });
    }

    void BuildEnd()
    {
        Image box;
        endPanel = Overlay("FimDeJogo", "Fim de Jogo!", Palette.HotPink, out box);
        endWinner = UIKit.Label(box.transform, "Vencedor", "", 64, Palette.Ciano, TextAnchor.MiddleCenter, FontStyle.Bold, true);
        UIKit.Place(endWinner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(720f, 90f));
        endScore = UIKit.Label(box.transform, "Placar", "", 44, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, false);
        UIKit.Place(endScore.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(720f, 70f));
        UIKit.NeonButton(box.transform, "Jogar Novamente", new Vector2(0f, -110f), new Vector2(520f, 92f), Palette.HotPink, () => { endPanel.SetActive(false); gsm.RestartMatch(); }, 40);
        UIKit.NeonButton(box.transform, "Menu Principal", new Vector2(0f, -230f), new Vector2(520f, 92f), Palette.Ciano, () => gsm.GoToMenu(), 40);
        endPanel.SetActive(false);
    }

    void BuildBanner()
    {
        bannerPanel = new GameObject("AvisoFase", typeof(RectTransform));
        bannerPanel.transform.SetParent(transform.GetChild(0), false);
        var bg = UIKit.Panel(bannerPanel.transform, "Fundo", Palette.A(Palette.Fundo, 0.88f));
        UIKit.Place(bg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1200f, 260f));
        var ol = bg.gameObject.AddComponent<Outline>();
        ol.effectColor = Palette.A(Palette.Dourado, 0.9f); ol.effectDistance = new Vector2(3f, -3f);
        bannerOutline = ol;
        bannerText = UIKit.Label(bg.transform, "Texto", "", 70, Palette.Dourado, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic, true);
        UIKit.Place(bannerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1160f, 110f));
        bannerSub = UIKit.Label(bg.transform, "Sub", "", 38, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, false);
        UIKit.Place(bannerSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(1160f, 60f));
        bannerPanel.SetActive(false);
    }

    // ---------------- eventos ----------------
    void Refresh()
    {
        if (gsm == null) gsm = GameStateMachine.Instance;
        if (reg == null) reg = BallRegistry.Instance;
        if (gsm == null || reg == null) return;
        var cfg = gsm.CurrentPhase;
        bool selecting = gsm.StateId == GameStateId.PhaseSelect;
        phaseText.text = selecting ? "Escolha a fase" : cfg.displayName + " - " + cfg.difficulty;
        phaseText.color = selecting ? Palette.HotPink : cfg.neonColor;
        scoreText.text = selecting ? "Melhor de 3 partidas" : "Melhor de 3  -  Partida " + gsm.GameNumber + "  -  Série: " + gsm.Wins[0] + " x " + gsm.Wins[1];
        ruleText.text = selecting ? "" : cfg.ruleText;

        Color[] ballCol = { Palette.BolaAzul, Palette.BolaVermelha };
        for (int p = 0; p < 2; p++)
        {
            int kept = reg.CountKept(GameRules.OwnType(p));
            for (int i = 0; i < 6; i++)
            {
                dotOn[p][i] = i < kept;
                dots[p][i].color = ballCol[p];
            }
            bool goldKept = reg.goldBall != null && !reg.goldBall.onTable && reg.goldBall.keptPocketed && gsm.CurrentPlayer == p && gsm.StateId == GameStateId.PhaseEnd;
            dotOn[p][6] = goldKept;
            dots[p][6].color = Palette.Dourado;
            bool turn = gsm.CurrentPlayer == p && !selecting;
            panelOutline[p].effectColor = turn ? Palette.A(GameRules.PlayerColor(p), 1f) : Palette.A(GameRules.PlayerColor(p), 0.2f);
            names[p].text = GameRules.PlayerName(p) + (turn ? "  ◄" : "");
            if (p == 1) names[p].text = (turn ? "►  " : "") + GameRules.PlayerName(p);
        }
    }

    void ShowMsg(string s) { msgText.text = s; msgColor = Color.white; msgTimer = 2.4f; }
    void ShowFoul(string s) { msgText.text = s; msgColor = Palette.HotPink; msgTimer = 3f; }
    void OnPower(float v) { power = v; }
    void OnPause(bool p)
    {
        pausePanel.SetActive(p);
        pauseBox.SetActive(true);
        settingsPanel.SetActive(false);
    }
    void OnPhaseEnded(int winner, int idx)
    {
        if (gsm == null) gsm = GameStateMachine.Instance;
        bannerTimer = 0f;
        bannerText.color = Palette.Dourado;
        if (bannerOutline != null) bannerOutline.effectColor = Palette.A(Palette.Dourado, 0.9f);
        int played = gsm.Wins[0] + gsm.Wins[1];
        bannerText.text = GameRules.PlayerName(winner) + " venceu a partida " + played + "!";
        string next;
        if (gsm.Wins[winner] >= 2) next = "Vitória na série!";
        else if (gsm.Wins[0] == gsm.Wins[1]) next = "Empate! A partida " + (played + 1) + " decide a série";
        else next = "Próxima: partida " + (played + 1) + " na " + gsm.phases[idx].displayName + " (" + gsm.phases[idx].difficulty + ")";
        bannerSub.text = "Série: " + gsm.Wins[0] + " x " + gsm.Wins[1] + "   -   " + next;
        bannerPanel.SetActive(true);
        Refresh();
    }
    void OnPhaseStarted(int idx)
    {
        endPanel.SetActive(false);
        var g = GameStateMachine.Instance;
        if (g == null || g.phases == null || g.phases.Length == 0) { bannerPanel.SetActive(false); Refresh(); return; }
        var cfg = g.phases[Mathf.Clamp(idx, 0, g.phases.Length - 1)];
        bannerText.text = cfg.displayName.ToUpper() + " - " + cfg.difficulty.ToUpper();
        bannerText.color = cfg.neonColor;
        if (bannerOutline != null) bannerOutline.effectColor = Palette.A(cfg.neonColor, 0.9f);
        bannerSub.text = "Partida " + g.GameNumber + " de 3   -   " + GameRules.PlayerName(g.CurrentPlayer) + " começa";
        bannerPanel.SetActive(true);
        bannerTimer = 2.2f;
        Refresh();
    }
    void OnMatchEnded(int winner)
    {
        bannerPanel.SetActive(false);
        endWinner.text = GameRules.PlayerName(winner) + " venceu!";
        endScore.text = "Placar da série: " + gsm.Wins[0] + " x " + gsm.Wins[1];
        endPanel.SetActive(true);
    }

    void Update()
    {
        if (gsm == null) gsm = GameStateMachine.Instance;
        if (gsm == null) return;

        powerShown = Mathf.Lerp(powerShown, power, 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime));
        powerFill.fillAmount = powerShown;
        if (powerPct != null) powerPct.text = Mathf.RoundToInt(powerShown * 100f) + "%";

        // bolas eliminadas "saltam" para dentro do encaixe e somem suavemente
        for (int p = 0; p < 2; p++)
            for (int i = 0; i < 7; i++)
            {
                if (dots[p] == null || dots[p][i] == null) continue;
                float target = dotOn[p][i] ? 1f : 0f;
                float cur = Mathf.MoveTowards(dotScale[p][i], target, Time.unscaledDeltaTime * 4.5f);
                dotScale[p][i] = cur;
                float s = cur;
                if (target > 0f && cur < 1f) { float x = cur - 1f; s = 1f + 2.70158f * x * x * x + 1.70158f * x * x; }
                dots[p][i].rectTransform.localScale = Vector3.one * Mathf.Max(0f, s);
            }

        if (bannerTimer > 0f)
        {
            bannerTimer -= Time.unscaledDeltaTime;
            if (bannerTimer <= 0f) bannerPanel.SetActive(false);
        }

        if (msgTimer > 0f)
        {
            msgTimer -= Time.unscaledDeltaTime;
            float a = Mathf.Clamp01(msgTimer / 0.5f);
            msgText.color = new Color(msgColor.r, msgColor.g, msgColor.b, a);
        }

        var st = gsm.StateId;
        bool choosing = (st == GameStateId.Aiming || st == GameStateId.Charging) && gsm.NeedsPocketChoice;
        hintText.text = choosing && gsm.ChosenPocket == 0 ? "Escolha a caçapa" :
                        (st == GameStateId.Placing ? "Mova o mouse e clique para posicionar a bola branca" : "");
        chosenText.text = choosing && gsm.ChosenPocket > 0 ? "Caçapa escolhida: " + gsm.ChosenPocket : "";
    }
}
