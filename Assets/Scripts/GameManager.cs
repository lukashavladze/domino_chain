using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_ANDROID && !UNITY_EDITOR
using Google.Play.Review;
#endif

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }


    // =========================================================
    // LIVES
    // =========================================================

    [Header("Lives")]
    [SerializeField]
    private int maximumLives = 3;


    [Header("Level Completion Animation")]
    [SerializeField] private Transform boardRoot;

    [SerializeField] private float completionRotationY = 45f;
    [SerializeField] private float completionRotationDuration = 1f;

    private bool completionSequenceStarted;

    private Quaternion originalBoardRotation;


    // =========================================================
    // REFERENCES
    // =========================================================

    [Header("References")]
    [SerializeField]
    private GameUI gameUI;

    [SerializeField]
    private CameraShake cameraShake;


    // =========================================================
    // LEVEL
    // =========================================================

    [Header("Level")]
    [SerializeField]
    private int currentLevel = 1;




    // =========================================================
    // RUNTIME STATE
    // =========================================================

    private int currentLives;

    private bool gameOver;
    private bool continueUsed;
    private int attempt;
    private float activeSeconds;
    private bool trackingLevel, backgrounded;

    private void FlushPlayTime()
    {
        if (!trackingLevel || activeSeconds<=0) return;
        DominoAnalytics.PlayTime(currentLevel,activeSeconds);
        activeSeconds=0;
    }

    private void OnApplicationPause(bool paused)
    {
        backgrounded=paused;
        if (paused) FlushPlayTime();
    }

    private void OnApplicationQuit() => FlushPlayTime();

    private void FinishAttempt(string outcome)
    {
        if (!trackingLevel) return;
        FlushPlayTime();
        trackingLevel=false;
        DominoAnalytics.End(currentLevel,outcome,usedHint,lostLife,continueUsed);
    }
    private bool advancing;

    private bool usedHint, lostLife;
    public int HintsRemaining { get; private set; }
    public bool TutorialActive { get; private set; }

    public bool WaitingForTutorialHint { get; private set; }

    public void RewardHints()
    {
        var checkpoint = TreasureWallet.Load();
        checkpoint.GrantHintPair();
        checkpoint.Save();
        HintsRemaining = checkpoint.HintsRemaining;
    }

    public void RecordHint()
    {
        if (levelCompleted) return;
        usedHint=true;
        DominoAnalytics.LevelEvent("hint_used",currentLevel);
        var checkpoint=TreasureWallet.Load();
        checkpoint.RecordHint();
        WaitingForTutorialHint = false;
        HintsRemaining = checkpoint.HintsRemaining;
        checkpoint.Save();
    }

    private bool levelCompleted;

    private Coroutine completionCoroutine;


    // =========================================================
    // PUBLIC PROPERTIES
    // =========================================================

    public int CurrentLives => currentLives;

    public int MaximumLives => maximumLives;

    public bool IsGameOver => gameOver;

    public bool ContinueUsed => continueUsed;

    public bool IsLevelCompleted => levelCompleted;

    public int CurrentLevel => currentLevel;


    // =========================================================
    // UNITY
    // =========================================================

    private void Awake()
    {
        if (Instance != null &&
            Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (boardRoot != null)
        {
            originalBoardRotation = boardRoot.localRotation;
        }

        LoadSavedLevel();
    }


    private void Start()
    {
        LoadCurrentLevel();
    }


    private void Update()
    {
        if (trackingLevel && !gameOver && !backgrounded)
        {
            if (Time.timeScale > 0) activeSeconds += Time.unscaledDeltaTime;
            if (activeSeconds>=60f) FlushPlayTime();
        }
#if UNITY_EDITOR

        // R = restart current level
        if (Keyboard.current != null &&
            Keyboard.current.rKey.wasPressedThisFrame)
        {
            RestartLevel();
        }


        // P = completely reset progress to Level 1
        if (Keyboard.current != null &&
            Keyboard.current.pKey.wasPressedThisFrame)
        {
            ResetSavedProgress();
        }

#endif
    }


    private IEnumerator RotateBoardForCompletion()
    {
        if (boardRoot == null)
            yield break;

        Quaternion startRotation = boardRoot.localRotation;

        Quaternion targetRotation = Quaternion.Euler(
            boardRoot.localEulerAngles.x,
            completionRotationY,
            boardRoot.localEulerAngles.z
        );

        float elapsed = 0f;

        while (elapsed < completionRotationDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(
                elapsed / Mathf.Max(0.01f, completionRotationDuration)
            );

            // Smoothstep easing.
            t = t * t * (3f - 2f * t);

            boardRoot.localRotation =
                Quaternion.Slerp(startRotation, targetRotation, t);

            yield return null;
        }

        boardRoot.localRotation = targetRotation;
    }


    private IEnumerator WaitForAllDominoesToFade()
    {
        Domino[] dominoes =
            FindObjectsByType<Domino>(
                FindObjectsSortMode.None
            );

        if (dominoes.Length == 0)
        {
            Debug.LogWarning(
                "COMPLETION: No dominoes found.");
            yield break;
        }

        while (true)
        {
            bool allFinished = true;

            foreach (Domino domino in dominoes)
            {
                if (domino == null)
                    continue;

                if (!domino.HasFinishedFading)
                {
                    allFinished = false;
                    break;
                }
            }

            if (allFinished)
            {
                Debug.Log(
                    "COMPLETION: All dominoes faded.");
                yield break;
            }

            yield return null;
        }
    }



    // =========================================================
    // SAVED PROGRESS
    // =========================================================

    private void LoadSavedLevel()
    {
        currentLevel = TreasureWallet.Load().Level;
        if (!Resources.Load<GameObject>($"Levels/Level_{currentLevel:0000}"))
            currentLevel=1;

        Debug.Log(
            $"LOADED SAVED LEVEL: {currentLevel}"
        );
    }


    private void SaveLevel()
    {
        var checkpoint=TreasureWallet.Load();
        if (checkpoint.Level==currentLevel) return;
        checkpoint.SetLevel(currentLevel);
        checkpoint.Save();

        Debug.Log(
            $"SAVED LEVEL: {currentLevel}"
        );
    }


    public void ResetSavedProgress()
    {
        // Reset level selection only. Keep earned coins and purchases.
        currentLevel=1;
        SaveLevel();

        // Reset reveal.
        if (RevealPainter.Instance != null)
        {
            RevealPainter.Instance.ResetMask();
        }


        // Load Level 1 prefab.
        if (LevelLoader.Instance != null)
        {
            bool loaded =
                LevelLoader.Instance.LoadLevel(
                    currentLevel
                );

            if (!loaded)
            {
                Debug.LogError(
                    "FAILED TO LOAD LEVEL 1"
                );

                return;
            }
        }


        // Reset lives / Game Over / UI / etc.
        StartLevel();


        Debug.Log(
            "PROGRESS RESET TO LEVEL 1"
        );
    }


    // =========================================================
    // LOAD CURRENT LEVEL
    // =========================================================

    private void LoadCurrentLevel()
    {
        if (LevelLoader.Instance == null)
        {
            Debug.LogError(
                "LevelLoader.Instance is NULL."
            );

            return;
        }


        // Reset reveal mask before starting
        // the new level.
        if (RevealPainter.Instance != null)
        {
            RevealPainter.Instance.ResetMask();
        }


        bool loaded =
            LevelLoader.Instance.LoadLevel(
                currentLevel
            );


        if (!loaded)
        {
            Debug.LogError(
                $"FAILED TO LOAD LEVEL {currentLevel}"
            );

            return;
        }


        StartLevel();


        Debug.Log(
            $"LEVEL {currentLevel} STARTED"
        );
    }


    // =========================================================
    // START / RESET LEVEL STATE
    // =========================================================


    private void StartLevel()
    {
        FindFirstObjectByType<DominoMenu>()?.ClearCelebration();
        // =====================================================
        // RESET GAME STATE
        // =====================================================

        FinishAttempt(gameOver ? "failed" : "restart");
        trackingLevel=true;
        DominoAnalytics.Start(currentLevel);
        currentLives = maximumLives;

        gameOver = false;
        continueUsed = false;
        attempt++;
        advancing=false;
        usedHint=lostLife=false;
        var progress = TreasureWallet.Load();
        HintsRemaining = progress.HintsRemaining;
        TutorialActive = currentLevel == 1 && progress.NeedsTutorial;
        WaitingForTutorialHint = TutorialActive && progress.NeedsTutorialHint && HintsRemaining > 0;
        levelCompleted = false;

        // =====================================================
        // STOP PREVIOUS COMPLETION ANIMATION
        // =====================================================

        if (completionCoroutine != null)
        {
            StopCoroutine(completionCoroutine);
            completionCoroutine = null;
        }

        completionSequenceStarted = false;

        // =====================================================
        // RESTORE ORIGINAL BOARD ROTATION
        // =====================================================

        if (boardRoot != null)
        {
            boardRoot.localRotation = originalBoardRotation;
        }

        // =====================================================
        // RESET UI
        // =====================================================

        if (gameUI != null)
        {
            gameUI.SetLives(currentLives);

            gameUI.HideGameOver();
            gameUI.HideLevelComplete();

            gameUI.SetLevel(currentLevel);
        }

        Debug.Log($"LEVEL {currentLevel}: State and board rotation reset.");
    }



    // =========================================================
    // LEVEL COMPLETION CHECK
    // =========================================================

    public void CheckLevelCompletion()
    {
        if (gameOver ||
            levelCompleted)
        {
            return;
        }


        DominoLine[] lines =
            FindObjectsByType<DominoLine>(
                FindObjectsSortMode.None
            );


        if (lines == null ||
            lines.Length == 0)
        {
            return;
        }


        foreach (DominoLine line in lines)
        {
            if (line == null)
                continue;


            if (!line.HasStartedLine)
            {
                return;
            }
        }


        // Every line was successfully started.
        levelCompleted = true;
        FinishAttempt("win");


        completionCoroutine =
            StartCoroutine(
                LevelCompleteSequence()
            );
    }


    // =========================================================
    // LEVEL COMPLETE SEQUENCE
    // =========================================================


    private IEnumerator LevelCompleteSequence()
    {
        if (completionSequenceStarted)
            yield break;

        completionSequenceStarted = true;

        // Commit the reward and resume point before the first animation frame.
        var checkpoint=TreasureWallet.Load();
        int next=currentLevel+1;
        checkpoint.SetLevel(Resources.Load<GameObject>($"Levels/Level_{next:0000}") ? next : currentLevel);
        checkpoint.CreditClear(usedHint,lostLife);
        checkpoint.Save();

        Debug.Log($"LEVEL {currentLevel} COMPLETED");

        // 1. Wait for ALL dominoes to disappear.
        Debug.Log("COMPLETION: Waiting for dominoes");

        yield return StartCoroutine(
            WaitForAllDominoesToFade()
        );

        // 2. Rotate board to the final viewing angle.
        Debug.Log("COMPLETION: Rotating board");

        yield return StartCoroutine(
            RotateBoardForCompletion()
        );

        // 3. Play green radial reveal AFTER rotation.
        Debug.Log("COMPLETION: Starting radial reveal");

        if (RevealPainter.Instance != null)
        {
            yield return StartCoroutine(
                RevealPainter.Instance.RevealAllRadial()
            );
        }

        // 4. Let the player enjoy the revealed picture.
        yield return new WaitForSeconds(0.5f);

        var menu = FindFirstObjectByType<DominoMenu>();
        bool advance=false;
        if (menu)
            yield return menu.Celebrate(TreasureWallet.Load().Balance, ()=>advance=true);
        else if (gameUI != null)
            gameUI.ShowLevelComplete();

        completionCoroutine = null;
        if (advance) OnNextLevelPressed();
    }



    public void OnNextLevelPressed()
    {
        if (!levelCompleted || advancing) return;
        advancing=true;
        int token=attempt;
        DominoAds.LevelBreak(currentLevel,()=>{
            if (!this || token != attempt) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            const string reviewRequestedKey = "GooglePlayReviewRequested";
            if (currentLevel >= 5 && !PlayerPrefs.HasKey(reviewRequestedKey))
            {
                StartCoroutine(RequestPlayReviewThenAdvance(token, reviewRequestedKey));
                return;
            }
#endif
            AdvanceAfterAd();
        });
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private IEnumerator RequestPlayReviewThenAdvance(int token, string reviewRequestedKey)
    {
        var manager = new ReviewManager();
        var request = manager.RequestReviewFlow();
        yield return request;

        if (token != attempt) yield break;

        if (request.Error == ReviewErrorCode.NoError)
        {
            PlayerPrefs.SetInt(reviewRequestedKey, 1);
            PlayerPrefs.Save();
            yield return manager.LaunchReviewFlow(request.GetResult());
        }

        if (token == attempt) AdvanceAfterAd();
    }
#endif

    private void AdvanceAfterAd()
    {
        if (!levelCompleted)
            return;

        if (gameUI != null)
            gameUI.HideLevelComplete();

        // The last available board can be replayed for another reward.
        if (!Resources.Load<GameObject>($"Levels/Level_{currentLevel+1:0000}"))
        {
            if (boardRoot) boardRoot.localRotation = originalBoardRotation;
            LoadCurrentLevel();
            return;
        }
        StartNextLevel();
    }


    // =========================================================
    // NEXT LEVEL
    // =========================================================

    private void StartNextLevel()
    {
        int nextLevel =
            currentLevel + 1;


        if (LevelLoader.Instance == null)
        {
            Debug.LogError(
                "LevelLoader.Instance is NULL."
            );

            return;
        }


        Debug.Log(
            $"TRYING TO LOAD LEVEL {nextLevel}"
        );


        // Reset reveal before new level.
        if (RevealPainter.Instance != null)
        {
            RevealPainter.Instance.ResetMask();
        }


        // Try loading next prefab FIRST.
        //
        // We don't save progress until we know
        // the next prefab actually exists.
        // Restore original rotation BEFORE loading next level.
        if (boardRoot != null)
        {
            boardRoot.localRotation = originalBoardRotation;
        }
        bool loaded =
            LevelLoader.Instance.LoadLevel(
                nextLevel
            );


        if (!loaded)
        {
            Debug.LogWarning(
                $"LEVEL {nextLevel} DOES NOT EXIST YET."
            );

            return;
        }


        // Loading succeeded.
        currentLevel =
            nextLevel;


        // Save this as the new level
        // the player should start from.
        SaveLevel();


        // Reset lives / game state.
        StartLevel();


        Debug.Log(
            $"STARTED LEVEL {currentLevel}"
        );
    }


    // =========================================================
    // WRONG MOVE
    // =========================================================

    public void RegisterWrongMove()
    {
        if (gameOver)
            return;


        if (levelCompleted)
            return;


        if (currentLives <= 0)
            return;


        // Index of the heart
        // that is about to disappear.
        int lostLifeIndex =
            currentLives - 1;


        lostLife=true;
        currentLives--;


        // Camera shake.
        if (cameraShake != null)
        {
            cameraShake.Shake();
        }


        Debug.Log(
            $"WRONG MOVE | Lives remaining: {currentLives}"
        );


        if (gameUI != null)
        {
            gameUI.SetLives(
                currentLives
            );

            gameUI.PlayMistakeFeedback(
                lostLifeIndex
            );
        }


        if (currentLives <= 0)
        {
            GameOver();
        }
    }


    // =========================================================
    // GAME OVER
    // =========================================================

    private void GameOver()
    {
        if (gameOver)
            return;


        gameOver = true;
        FlushPlayTime();
        DominoAnalytics.LevelEvent("level_failed",currentLevel);


        Debug.Log(
            "GAME OVER"
        );


        if (gameUI != null)
        {
            gameUI.ShowGameOver(
                !continueUsed
            );
        }
    }


    // =========================================================
    // CONTINUE
    // =========================================================

    public void WatchToContinue()
    {
        if(!gameOver || continueUsed) return;
        int token=attempt;
        DominoAds.Watch(()=>{
            if(this && token==attempt) ContinueGame();
        });
    }

    private void ContinueGame()
    {
        if (!gameOver)
            return;


        if (continueUsed)
            return;


        continueUsed = true;
        DominoAnalytics.LevelEvent("level_continue",currentLevel);


        // Continue with exactly one life.
        currentLives = 1;

        gameOver = false;


        if (gameUI != null)
        {
            gameUI.SetLives(
                currentLives
            );

            gameUI.HideGameOver();
        }


        Debug.Log(
            "CONTINUED | Lives remaining: 1"
        );
    }


    // =========================================================
    // RESTART CURRENT LEVEL
    // =========================================================

    public void RestartLevel()
    {
        // Don't allow restart during
        // level-complete transition.
        if (levelCompleted)
            return;


        DominoLine[] lines =
            FindObjectsByType<DominoLine>(
                FindObjectsSortMode.None
            );


        foreach (DominoLine line in lines)
        {
            if (line != null)
            {
                line.ResetLine();
            }
        }


        if (RevealPainter.Instance != null)
        {
            RevealPainter.Instance.ResetMask();
        }


        StartLevel();


        Debug.Log(
            $"LEVEL {currentLevel} RESTARTED"
        );
    }
}