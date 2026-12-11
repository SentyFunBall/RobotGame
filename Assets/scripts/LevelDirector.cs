using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelDirector : MonoBehaviour
{
    private sealed class PlayerProgress
    {
        public readonly List<ShopItem> Weapons;
        public readonly ShopItem EquippedWeapon;
        public readonly List<PowerUpType> ActivePowerUps;

        public PlayerProgress(
            List<ShopItem> weapons,
            ShopItem equippedWeapon,
            List<PowerUpType> activePowerUps
        )
        {
            Weapons = weapons;
            EquippedWeapon = equippedWeapon;
            ActivePowerUps = activePowerUps;
        }
    }

    private enum LevelState
    {
        Stage1,
        Shop1,
        Stage2,
        Shop2,
        Stage3,
        Shop3,
    }
    
    private static int currentSceneIndex = 0;
    private static LevelState currentLevelState = LevelState.Stage1;
    private static GameObject player;
    private static DungeonGenerator dungeonGenerator;
    private static PlayerProgress pendingPlayerProgress;

    [SerializeField]
    private AudioClip bossStart;

    private DungeonRoom startedBossRoom;

    [SerializeField]
    private GameObject levelLoadScreen;

    private CanvasGroup loadingScreenGroup;
    private Coroutine loadingScreenFade;
    private bool isLoadingStage;

    void Start()
    {
        currentSceneIndex = SceneManager.GetActiveScene().buildIndex;
        currentLevelState = LevelState.Stage1;
        PickupLoot.lootCount = 0;
        ShowLoadingScreen();
        player = GameObject.FindWithTag("Player");

        dungeonGenerator = FindAnyObjectByType<DungeonGenerator>();
        if (dungeonGenerator == null)
            Debug.LogError("DungeonGenerator not found in the scene.");

        if (player == null)
            Debug.LogError("Player not found in the scene.");
        else if (pendingPlayerProgress != null)
            StartCoroutine(RestorePlayerProgress());

        if (dungeonGenerator != null)
        {
            dungeonGenerator.Reset();
            dungeonGenerator.GenerateDungeon(currentLevelState == LevelState.Stage3);
            MovePlayerAndFadeLoadingScreen();
        }

        MusicManager musicManager = FindAnyObjectByType<MusicManager>();
        if (musicManager != null)
        {
            musicManager.ChangeVolume(0.2f);
        }
    }

    private static PlayerProgress CapturePlayerProgress()
    {
        if (player == null)
        {
            Debug.LogError("Cannot preserve player progress because the player was not found.");
            return null;
        }

        WeaponManager weaponManager = player.GetComponent<WeaponManager>();
        PowerUpManager powerUpManager = player.GetComponent<PowerUpManager>();
        if (weaponManager == null || powerUpManager == null)
        {
            Debug.LogError("Cannot preserve player progress without weapon and power-up managers.");
            return null;
        }

        List<PowerUpType> activePowerUps = new();
        foreach (PowerUpType powerUp in System.Enum.GetValues(typeof(PowerUpType)))
        {
            if (powerUpManager.IsPowerUpActive(powerUp))
                activePowerUps.Add(powerUp);
        }

        return new PlayerProgress(
            new List<ShopItem>(weaponManager.Weapons),
            weaponManager.EquippedWeapon,
            activePowerUps
        );
    }

    private IEnumerator RestorePlayerProgress()
    {
        yield return null;

        if (player == null)
        {
            Debug.LogError("Cannot restore player progress because the player was not found.", this);
            pendingPlayerProgress = null;
            yield break;
        }

        WeaponManager weaponManager = player.GetComponent<WeaponManager>();
        PowerUpManager powerUpManager = player.GetComponent<PowerUpManager>();
        PlayerHealth playerHealth = player.GetComponent<PlayerHealth>();
        if (weaponManager == null || powerUpManager == null || playerHealth == null)
        {
            Debug.LogError(
                "Cannot restore player progress without weapon, power-up, and health components.",
                this
            );
            pendingPlayerProgress = null;
            yield break;
        }

        foreach (ShopItem weapon in pendingPlayerProgress.Weapons)
        {
            if (!weaponManager.HasWeapon(weapon))
                weaponManager.AddWeapon(weapon);
        }

        if (
            pendingPlayerProgress.EquippedWeapon != null
            && !weaponManager.EquipWeapon(pendingPlayerProgress.EquippedWeapon)
        )
        {
            Debug.LogError("Could not restore the equipped weapon.", this);
        }

        foreach (PowerUpType powerUp in pendingPlayerProgress.ActivePowerUps)
            powerUpManager.ActivatePowerUp(powerUp);

        playerHealth.RestoreFullHealth();
        pendingPlayerProgress = null;
    }

    private void ShowLoadingScreen()
    {
        isLoadingStage = true;
        if (levelLoadScreen == null)
        {
            Debug.LogError("Level loading screen is not assigned.", this);
            return;
        }

        if (loadingScreenFade != null)
        {
            StopCoroutine(loadingScreenFade);
            loadingScreenFade = null;
        }

        loadingScreenGroup = levelLoadScreen.GetComponent<CanvasGroup>();
        if (loadingScreenGroup == null)
            loadingScreenGroup = levelLoadScreen.AddComponent<CanvasGroup>();

        loadingScreenGroup.alpha = 1f;
        levelLoadScreen.SetActive(true);
        levelLoadScreen.transform.SetAsLastSibling();
    }

    private void MovePlayerAndFadeLoadingScreen()
    {
        if (player == null || DungeonGenerator.StartRoom == null)
        {
            Debug.LogError("Cannot place player at the start of the dungeon.", this);
            return;
        }

        dungeonGenerator.MovePlayerToStart();
        isLoadingStage = false;
        if (loadingScreenGroup != null)
            loadingScreenFade = StartCoroutine(FadeLoadingScreen());
    }

    private IEnumerator FadeLoadingScreen()
    {
        yield return new WaitForSeconds(0.7f);

        const float fadeDuration = 0.7f;
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            loadingScreenGroup.alpha = 1f - Mathf.Clamp01(elapsed / fadeDuration);
            yield return null;
        }

        levelLoadScreen.SetActive(false);
        loadingScreenFade = null;
    }

    private IEnumerator LoadNextStage()
    {
        ShowLoadingScreen();
        yield return null;

        dungeonGenerator.Reset();
        dungeonGenerator.GenerateDungeon(currentLevelState == LevelState.Stage3);
        MovePlayerAndFadeLoadingScreen();
    }

    // Update is called once per frame
    void Update()
    {
        if (player == null || isLoadingStage)
            return;

        // When player gets close to end room of stage 1 or 2, show menu screen
        if (
            DungeonGenerator.EndRoom != null
            && Vector3.Distance(
                player.transform.position,
                new Vector3(
                    DungeonGenerator.EndRoom.GridPosition.x,
                    1f,
                    DungeonGenerator.EndRoom.GridPosition.z
                )
            ) < 3f
            && (currentLevelState == LevelState.Stage1 || currentLevelState == LevelState.Stage2)
        )
        {
            AdvanceToShop();
        }

        // Show boss UI when player enters the boss room in stage 3 only
        if (
            DungeonGenerator.EndRoom != null
            && Vector3.Distance(
                player.transform.position,
                new Vector3(
                    DungeonGenerator.EndRoom.GridPosition.x,
                    1f,
                    DungeonGenerator.EndRoom.GridPosition.z
                )
            ) < 15f
            && currentLevelState == LevelState.Stage3
        )
        {
            GameMenusController menus = FindAnyObjectByType<GameMenusController>();
            if (menus != null)
            {
                if (!menus.IsBossUIActive())
                {
                    menus.ShowBossUI();
                }
            }
        }

        if (
            currentLevelState == LevelState.Stage3
            && DungeonGenerator.EndRoom != null
            && DungeonGenerator.EndRoom != startedBossRoom
            && IsPlayerInsideBossRoom()
        )
        {
            startedBossRoom = DungeonGenerator.EndRoom;
            StartCoroutine(StartBossFight(startedBossRoom));
        }
    }

    private static bool IsPlayerInsideBossRoom()
    {
        if (player == null || dungeonGenerator == null || DungeonGenerator.EndRoom == null)
            return false;

        float halfSize = dungeonGenerator.Difficulty.Size * 0.5f - 1f;
        Vector3 position = player.transform.position;
        Vector3 center = DungeonGenerator.EndRoom.BossFloor.transform.position;
        return Mathf.Abs(position.x - center.x) < halfSize
            && Mathf.Abs(position.z - center.z) < halfSize;
    }

    private IEnumerator StartBossFight(DungeonRoom room)
    {
        if (bossStart != null)
            AudioSource.PlayClipAtPoint(bossStart, player.transform.position, 2.0f);
        else
            Debug.LogError("Boss start sound is not assigned.", this);

        yield return new WaitForSeconds(1.5f);
        yield return new WaitUntil(() => room == null || IsPlayerInsideBossRoom());

        if (room == null || room != DungeonGenerator.EndRoom)
            yield break;

        if (room.BossFloor != null)
            Destroy(room.BossFloor);
        else
            Debug.LogError("Boss room floor is not assigned.", room);

        if (room.BossLock != null)
            room.BossLock.SetActive(true);
        else
            Debug.LogError("Boss room lock is not assigned.", room);

        RobotBossAI boss = room.GetComponentInChildren<RobotBossAI>();
        if (boss != null) {
            boss.Drop();
        }
        else
            Debug.LogError("Boss room has no boss to drop.", room);
    }

    // Called by the shop to advance to the next level
    public void AdvanceLevel()
    {
        if (currentLevelState == LevelState.Shop1)
            currentLevelState = LevelState.Stage2;
        else if (currentLevelState == LevelState.Shop2)
            currentLevelState = LevelState.Stage3;
        else if (currentLevelState != LevelState.Shop3)
            return;

        GameMenusController menus = FindAnyObjectByType<GameMenusController>();
        if (menus != null)
        {
            menus.Resume();
        }

        Time.timeScale = 1f;

        if (currentLevelState == LevelState.Stage2 || currentLevelState == LevelState.Stage3)
        {
            if (dungeonGenerator != null)
            {
                StartCoroutine(LoadNextStage());
            }
        }
        else if (currentLevelState == LevelState.Shop3)
        {
            if (dungeonGenerator.lastLevel) {
                if (menus != null)
                    menus.ShowWinMenu();
            } else
            {
                pendingPlayerProgress = CapturePlayerProgress();
                SceneManager.LoadScene(currentSceneIndex+1);
            }
        }
    }

    public static void AdvanceToShop()
    {
        if (currentLevelState == LevelState.Stage1)
            currentLevelState = LevelState.Shop1;
        else if (currentLevelState == LevelState.Stage2)
            currentLevelState = LevelState.Shop2;
        else if (currentLevelState == LevelState.Stage3)
            currentLevelState = LevelState.Shop3;
        else
            return;

        GameMenusController menus = FindAnyObjectByType<GameMenusController>();
        if (menus != null)
        {
            if (currentLevelState == LevelState.Shop3 && dungeonGenerator != null)
            {
                menus.SetContinueLevelButtonLabel(
                    dungeonGenerator.lastLevel ? "Finish Game" : "Go to Level 2"
                );
            }

            menus.ShowShopMenu();
        }
    }

    public static void ShowWeaponSelect()
    {
        GameMenusController menus = FindAnyObjectByType<GameMenusController>();
        if (menus != null)
        {
            menus.ShowWeaponSelectMenu();
        }
    }
}
