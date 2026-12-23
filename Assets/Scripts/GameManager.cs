using UnityEngine;

public class GameManager : MonoBehaviour
{
    public float lostInSpaceDistance = 25f;

    enum GameState { PreLaunch, Flying, LevelComplete, Crashed, LostInSpace }
    GameState state = GameState.PreLaunch;

    public bool IsLevelComplete => state == GameState.LevelComplete;

    RocketController rocket;
    OrbitDetector orbitDetector;
    StateOverlay overlay;
    Vector3 planetCenter;
    int levelTotalCoins;
    bool perfectAchieved;

    public void Initialize(RocketController rocketRef, Vector3 planetPos)
    {
        rocket = rocketRef;
        planetCenter = planetPos;

        orbitDetector = rocket.gameObject.AddComponent<OrbitDetector>();
        orbitDetector.OnOrbitComplete += OnOrbitComplete;

        // Create UI overlay
        var overlayObj = new GameObject("StateOverlay");
        overlay = overlayObj.AddComponent<StateOverlay>();
        overlay.Initialize();
    }

    void Update()
    {
        if (state == GameState.PreLaunch)
        {
            if (rocket.HasLaunched)
                state = GameState.Flying;
            return;
        }

        if (state == GameState.Flying)
        {
            float dist = Vector2.Distance(rocket.transform.position, planetCenter);
            if (dist > lostInSpaceDistance)
            {
                state = GameState.LostInSpace;
                AudioManager.Instance?.PlayLostInSpace();
                // The rocket keeps drifting away while the camera pulls back and follows it
                rocket.DriftLost();
                var trajectory = GameObject.Find("TrajectoryLine");
                if (trajectory != null) Destroy(trajectory);
                LoseCameraFX.ZoomOutAndFollow(gameObject, rocket.transform);
                overlay.ShowLostInSpace();
            }
        }

        // After level complete, keep checking for perfect and updating high score
        if (state == GameState.LevelComplete && !perfectAchieved && levelTotalCoins > 0)
        {
            if (Coin.Collected >= levelTotalCoins)
            {
                perfectAchieved = true;
                AudioManager.Instance?.PlayPerfect();
                LevelRegistry.SetPerfect(LevelRegistry.CurrentChapter, LevelRegistry.CurrentLevel);
                overlay.SetPerfect(true);
            }

            // Update high score as coins are collected
            if (ScoreDisplay.Instance != null)
            {
                int currentScore = ScoreDisplay.Instance.score;
                bool newHigh = LevelRegistry.SetHighScore(LevelRegistry.CurrentChapter, LevelRegistry.CurrentLevel, currentScore);
                if (newHigh)
                    overlay.SetNewHighScore(true);
                overlay.UpdateScore(currentScore);
            }
        }
    }

    void OnOrbitComplete(Moon moon)
    {
        if (state != GameState.Flying) return;

        Debug.Log($"ORBIT COMPLETE: {moon.gameObject.name}");
        // Sparkles take the moon's own color, so spawn them before it turns white
        OrbitSparkleFX.Spawn(moon.transform.position, moon.radius, moon.rimColor);
        moon.MarkCompleted();
        HapticManager.Instance?.OrbitAchieved();
        AudioManager.Instance?.PlayOrbited();

        if (ScoreDisplay.Instance != null)
            ScoreDisplay.Instance.AddScore(50, moon.transform.position);

        Moon[] allMoons = Object.FindObjectsByType<Moon>(FindObjectsSortMode.None);
        foreach (Moon m in allMoons)
        {
            if (!m.Completed) return;
        }

        // All coins bonus
        int totalCoins = 0;
        foreach (Moon m in allMoons) totalCoins += m.coinCount;
        if (Coin.Collected >= totalCoins && totalCoins > 0 && ScoreDisplay.Instance != null)
            ScoreDisplay.Instance.AddScore(100);

        state = GameState.LevelComplete;
        HapticManager.Instance?.LevelComplete();
        AudioManager.Instance?.PlayLevelComplete();
        LevelRegistry.CompleteLevel(LevelRegistry.CurrentChapter, LevelRegistry.CurrentLevel);
        int finalScore = ScoreDisplay.Instance != null ? ScoreDisplay.Instance.score : 0;

        // Perfect is checked live — coins can still be collected after win
        levelTotalCoins = totalCoins;
        perfectAchieved = Coin.Collected >= totalCoins && totalCoins > 0;
        if (perfectAchieved)
        {
            LevelRegistry.SetPerfect(LevelRegistry.CurrentChapter, LevelRegistry.CurrentLevel);
            AudioManager.Instance?.PlayPerfect();
        }

        bool newHighScore = LevelRegistry.SetHighScore(LevelRegistry.CurrentChapter, LevelRegistry.CurrentLevel, finalScore);

        overlay.ShowWin(finalScore, newHighScore, perfectAchieved);
    }

    public void OnCrashed()
    {
        if (state != GameState.Flying) return;
        state = GameState.Crashed;
        LoseCameraFX.ZoomInOn(gameObject, rocket.transform.position);
        overlay.ShowCrash();
    }
}
