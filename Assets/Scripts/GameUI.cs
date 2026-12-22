using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class GameUI : MonoBehaviour
{
    [Header("Lives")]
    [SerializeField] private Image[] lifeImages;

    [SerializeField] private Sprite fullLifeSprite;
    [SerializeField] private Sprite emptyLifeSprite;


    [Header("Game Over")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private RectTransform gameOverPopup;

    [Header("Level")]
    [SerializeField] private TMP_Text levelText;


    [Header("Mistake Feedback")]
    [SerializeField] private float pulseScale = 1.3f;
    [SerializeField] private float pulseDuration = 0.15f;

    [Header("Level Complete")]
    [SerializeField] private GameObject levelCompletePanel;
   // [SerializeField] private RectTransform levelCompletePopup;

    private Coroutine levelCompleteCoroutine;

    [SerializeField] private VictoryGoldenRays victoryGoldenRays;
    [SerializeField]
    private VictoryBannerAnimation victoryBannerAnimation;

    [SerializeField] private ParticleSystem levelCompleteSparkles;


    private Coroutine feedbackCoroutine;

    [SerializeField] private Button continueButton;
    private TMP_Text continueLabel;
    private string continueAdLabel;
    private bool freeContinueLabel;

    private Coroutine gameOverCoroutine;
    private RectTransform gameOverRect;
    private CanvasGroup gameOverCanvasGroup;
    private Vector2 gameOverOriginalPosition;
    private Vector3 gameOverOriginalScale;

    // ==========================================
    // LIVES
    // ==========================================


    private void Awake()
    {
        if (gameOverPanel == null || gameOverPopup == null)
        {
            Debug.LogError(
                "Game Over references are not assigned!"
            );
            return;
        }

        if (continueButton)
        {
            continueLabel = continueButton.GetComponentInChildren<TMP_Text>(true);
            if (continueLabel) continueAdLabel = continueLabel.text;
        }

        // Only animate the popup.
        gameOverRect = gameOverPopup;

        gameOverCanvasGroup =
            gameOverPopup.GetComponent<CanvasGroup>();

        if (gameOverCanvasGroup == null)
        {
            gameOverCanvasGroup =
                gameOverPopup.gameObject.AddComponent<CanvasGroup>();
        }

        gameOverOriginalPosition =
            gameOverRect.anchoredPosition;

        gameOverOriginalScale =
            gameOverRect.localScale;
    }


    private void Update()
    {
        if (continueButton && gameOverPanel && gameOverPanel.activeInHierarchy && GameManager.Instance)
            UpdateContinueButton(!GameManager.Instance.ContinueUsed);
#if UNITY_EDITOR
        if (Keyboard.current == null)
            return;

        if (Keyboard.current.f8Key.wasPressedThisFrame)
            PreviewCompletion();
        if (Keyboard.current.f9Key.wasPressedThisFrame)
            ClosePreview();
#endif
    }

#if UNITY_EDITOR
    DominoMenu previewMenu;
    void PreviewCompletion()
    {
        var gm=GameManager.Instance;
        if (!gm || gm.IsGameOver || gm.IsLevelCompleted || previewMenu) return;
        var menu=FindFirstObjectByType<DominoMenu>();
        if (!menu || !menu.CanPreview) return;
        previewMenu=menu;
        StartCoroutine(PreviewSequence(menu));
    }

    IEnumerator PreviewSequence(DominoMenu menu)
    {
        yield return menu.PreviewChest();
        previewMenu=null;
    }

    void ClosePreview()
    {
        if (previewMenu) previewMenu.EndPreview();
        else HideLevelComplete();
    }
#endif





    public Sprite CompletionBannerArt => victoryBannerAnimation
        ? victoryBannerAnimation.GetComponent<Image>()?.sprite : null;

    public Sprite NextLevelArt
    {
        get
        {
            var button = levelCompletePanel ? levelCompletePanel.GetComponentInChildren<Button>(true) : null;
            return button ? (button.targetGraphic as Image)?.sprite ?? button.GetComponent<Image>()?.sprite : null;
        }
    }

    public void ShowLevelComplete()
    {
        if (levelCompletePanel == null)
        {
            Debug.LogError("Level Complete Panel is missing!");
            return;
        }

        if (levelCompleteCoroutine != null)
        {
            StopCoroutine(levelCompleteCoroutine);
            levelCompleteCoroutine = null;
        }

        levelCompletePanel.SetActive(true);

        Debug.Log("LEVEL COMPLETE PANEL ENABLED");

        if (victoryBannerAnimation != null)
        {
            victoryBannerAnimation.Play();
            Debug.Log("VICTORY BANNER PLAY CALLED");
        }
        else
        {
            Debug.LogError("Victory Banner Animation not assigned!");
        }

        StartCoroutine(PlayLevelCompleteParticles());
    }





    private IEnumerator PlayLevelCompleteParticles()
    {
        // Wait for the popup to expand.
        yield return new WaitForSecondsRealtime(0.15f);

        if (levelCompleteSparkles == null)
        {
            Debug.LogError("LevelCompleteSparkles not assigned!");
            yield break;
        }

        levelCompleteSparkles.Stop(
            true,
            ParticleSystemStopBehavior.StopEmittingAndClear
        );

        levelCompleteSparkles.Play(true);

        Debug.Log("LEVEL COMPLETE PARTICLES TRIGGERED!");
    }


    public void HideLevelComplete()
    {
        if (levelCompleteCoroutine != null)
        {
            StopCoroutine(levelCompleteCoroutine);
            levelCompleteCoroutine = null;
        }

        if (victoryBannerAnimation != null)
            victoryBannerAnimation.ResetAnimation();

        if (levelCompletePanel != null)
            levelCompletePanel.SetActive(false);
    }



    public void SetLives(int currentLives)
    {
        for (int i = 0; i < lifeImages.Length; i++)
        {
            if (lifeImages[i] == null)
                continue;

            lifeImages[i].sprite =
                i < currentLives
                    ? fullLifeSprite
                    : emptyLifeSprite;
        }
    }

    // ==========================================
    // LEVEL
    // ==========================================

    public void SetLevel(int level)
    {
        if (levelText == null)
            return;

        levelText.text = $"LEVEL {level}";
    }

    public void PlayMistakeFeedback(int lostLifeIndex)
    {
        if (lostLifeIndex < 0 ||
            lostLifeIndex >= lifeImages.Length)
        {
            return;
        }

        Image target =
            lifeImages[lostLifeIndex];

        if (target == null)
            return;


        if (feedbackCoroutine != null)
        {
            StopCoroutine(
                feedbackCoroutine
            );
        }


        feedbackCoroutine =
            StartCoroutine(
                PulseLife(
                    target.rectTransform
                )
            );
    }


    // ==========================================
    // GAME OVER
    // ==========================================

    public void HideGameOver()
    {
        if (gameOverCoroutine != null)
        {
            StopCoroutine(gameOverCoroutine);
            gameOverCoroutine = null;
        }

        if (gameOverPanel == null)
            return;

        if (gameOverRect != null)
        {
            gameOverRect.anchoredPosition =
                gameOverOriginalPosition;

            gameOverRect.localScale =
                gameOverOriginalScale;
        }

        if (gameOverCanvasGroup != null)
        {
            gameOverCanvasGroup.alpha = 1f;
            gameOverCanvasGroup.interactable = true;
            gameOverCanvasGroup.blocksRaycasts = true;
        }

        gameOverPanel.SetActive(false);
    }


    // ==========================================
    // BUTTONS
    // ==========================================

    public void OnContinuePressed()
    {
        if (GameManager.Instance == null)
            return;

        FindFirstObjectByType<DominoMenu>()?.PlayClick();
        GameManager.Instance.WatchToContinue();
    }


    public void OnRestartPressed()
    {
        if (GameManager.Instance == null)
            return;

        FindFirstObjectByType<DominoMenu>()?.PlayClick();
        GameManager.Instance.RestartLevel();
    }

    public void ShowGameOver(bool canContinue)
    {
        if (gameOverPanel == null)
            return;

        if (gameOverCoroutine != null)
        {
            StopCoroutine(gameOverCoroutine);
            gameOverCoroutine = null;
        }

        gameOverPanel.SetActive(true);

        UpdateContinueButton(canContinue);

        gameOverCoroutine =
            StartCoroutine(AnimateGameOver());
    }

    private void UpdateContinueButton(bool canContinue)
    {
        if (!continueButton) return;
        continueButton.interactable = canContinue && DominoAds.LifeAvailable;

        bool freeContinue = DominoNoAds.Owned;
        if (continueLabel && freeContinue != freeContinueLabel)
        {
            freeContinueLabel = freeContinue;
            continueLabel.text = freeContinue ? "CONTINUE" : continueAdLabel;
        }
    }

    private AudioSource gameOverChime;
    private Image gameOverShade;
    private RectTransform[] glints;

    private void PrepareGameOverEffect()
    {
        gameOverShade = gameOverPanel.GetComponent<Image>();
        gameOverChime = gameOverPanel.AddComponent<AudioSource>();
        gameOverChime.playOnAwake = false;
        gameOverChime.spatialBlend = 0f;
        gameOverChime.volume = .36f;
        gameOverChime.clip = DominoSoundManager.LoadSound("gameover");

        // Place the highlights relative to the card so they follow canvas scaling.
        var card = continueButton ? continueButton.transform.parent as RectTransform : null;
        if (!card) return;
        glints = new RectTransform[8];
        for (int i = 0; i < glints.Length; i++)
        {
            var star = new GameObject("Gold glint", typeof(RectTransform)).GetComponent<RectTransform>();
            star.SetParent(card, false);
            star.anchorMin = star.anchorMax = new Vector2(i % 2, .20f + .18f * (i / 2));
            star.localScale = Vector3.zero;
            glints[i] = star;
            for (int ray = 0; ray < 3; ray++)
            {
                var light = new GameObject("Ray", typeof(Image)).GetComponent<Image>();
                light.transform.SetParent(star, false);
                light.raycastTarget = false;
                light.rectTransform.sizeDelta = ray == 0 ? new Vector2(4, 43) : new Vector2(31, 4);
                if (ray == 2)
                {
                    light.rectTransform.sizeDelta = new Vector2(14, 14);
                    light.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                }
                light.color = ray == 2 ? new Color(1f, .97f, .76f) : new Color(1f, .81f, .33f);
            }
        }
    }

    private IEnumerator AnimateGameOver()
    {
        if (!gameOverChime) PrepareGameOverEffect();
        if (gameOverChime.clip) gameOverChime.Play();
        gameOverCanvasGroup.interactable = false;
        gameOverCanvasGroup.blocksRaycasts = false;

        for (float elapsed = 0; elapsed < 1.15f; elapsed += Time.unscaledDeltaTime)
        {
            float settle = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / .48f), 3f);
            gameOverRect.anchoredPosition = gameOverOriginalPosition + Vector2.down * (32f * (1f - settle));
            gameOverRect.localScale = gameOverOriginalScale * Mathf.Lerp(.91f, 1f, settle);
            gameOverCanvasGroup.alpha = Mathf.SmoothStep(0f, 1f, elapsed / .32f);
            if (gameOverShade)
                gameOverShade.color = new Color(.015f, .085f, .075f, Mathf.SmoothStep(0f, .68f, elapsed / .38f));
            if (elapsed >= .32f)
            {
                gameOverCanvasGroup.interactable = true;
                gameOverCanvasGroup.blocksRaycasts = true;
            }

            if (glints != null)
            {
                for (int i = 0; i < glints.Length; i++)
                {
                    float t = Mathf.Clamp01((elapsed - .14f - i * .047f) / .65f);
                    float side = i % 2 == 0 ? -1f : 1f;
                    glints[i].anchoredPosition = new Vector2(side * (14f + 46f * t), 75f * t);
                    glints[i].localRotation = Quaternion.Euler(0, 0, side * (35f * t - 15f));
                    glints[i].localScale = Vector3.one * (Mathf.Sin(Mathf.PI * t) * (.65f + .2f * (i % 3)));
                }
            }
            yield return null;
        }

        if (glints != null)
            foreach (var star in glints) star.localScale = Vector3.zero;
        gameOverRect.anchoredPosition = gameOverOriginalPosition;
        gameOverRect.localScale = gameOverOriginalScale;
        gameOverCanvasGroup.alpha = 1f;
        gameOverCanvasGroup.interactable = true;
        gameOverCanvasGroup.blocksRaycasts = true;
        gameOverCoroutine = null;
    }

    // ==========================================
    // HEART ANIMATION
    // ==========================================

    private IEnumerator PulseLife(
        RectTransform target
    )
    {
        Vector3 originalScale =
            Vector3.one;

        Vector3 enlargedScale =
            Vector3.one * pulseScale;


        float halfDuration =
            pulseDuration * 0.5f;


        float timer = 0f;


        while (timer < halfDuration)
        {
            timer +=
                Time.unscaledDeltaTime;


            float t =
                Mathf.Clamp01(
                    timer / halfDuration
                );


            target.localScale =
                Vector3.Lerp(
                    originalScale,
                    enlargedScale,
                    t
                );


            yield return null;
        }


        timer = 0f;


        while (timer < halfDuration)
        {
            timer +=
                Time.unscaledDeltaTime;


            float t =
                Mathf.Clamp01(
                    timer / halfDuration
                );


            target.localScale =
                Vector3.Lerp(
                    enlargedScale,
                    originalScale,
                    t
                );


            yield return null;
        }


        target.localScale =
            originalScale;

        feedbackCoroutine = null;
    }
}