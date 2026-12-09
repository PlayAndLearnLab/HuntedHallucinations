using UnityEngine;

public enum WrongPathConsequence
{
    Nothing,        // player can freely backtrack
    ReturnToStart,  // player is teleported to cell [0,0]
    MazeCollapse    // current behaviour — maze is destroyed and rebuilt
}

/// <summary>
/// Per-level settings for the ambient (corridor) hallucinations, zombies and the AI-vs-you bar.
/// Only used when the level's "Override Ambient" box is ticked; otherwise the scene's own
/// Inspector values stay in charge (the behaviour before levels existed).
/// Right-click the asset header (or the ⋮ menu) > "Ambient: fill suggested Easy/Medium/Hard values" to start from tested defaults.
/// </summary>
[System.Serializable]
public class AmbientLevelSettings
{
    [Header("How subtle the fakes are (corridor items + zombie behaviour pairs)")]
    [Tooltip("Share of fakes picked from items rated Easy in Maze > Rate Hallucinations (obvious once you look at the page).")]
    [Range(0f, 1f)] public float fakeEasyShare   = 0.3f;
    [Tooltip("Share of fakes rated Medium (one clear difference from the page).")]
    [Range(0f, 1f)] public float fakeMediumShare = 0.5f;
    [Tooltip("Share of fakes rated Hard (one small detail differs; only a careful look at the page settles it).")]
    [Range(0f, 1f)] public float fakeHardShare   = 0.2f;

    [Header("Corridor items")]
    [Tooltip("Chance a puzzle-based corridor item is fake (the rest are genuine). Lower = more genuine items = 'flag everything' costs more.")]
    [Range(0f, 1f)] public float fakeChance = 0.6f;
    [Tooltip("The same chance once the verification phase starts.")]
    [Range(0f, 1f)] public float verifyPhaseFakeChance = 0.5f;
    [Tooltip("Finished junctions before the verification phase (more items, more genuine ones).")]
    public int verifyPhaseAfterJunctions = 3;
    public int minItemsPerJunction = 1;
    public int maxItemsPerJunction = 3;
    [Tooltip("Unseen items kept waiting ahead of the player between junctions.")]
    public int itemsAhead = 3;
    [Tooltip("Cap on unresolved items alive at once.")]
    public int maxActive = 8;
    [Tooltip("Share of genuine items taken from the spawner's Real Prefabs list instead of a puzzle's correct asset.")]
    [Range(0f, 1f)] public float realPrefabShare = 0.4f;

    [Header("Obvious fakes (assets from another game)")]
    public int obviousFakeCount = 2;
    [Tooltip("Obvious fakes only appear before this many junctions are finished. 0 = never.")]
    public int obviousStopAfterJunctions = 2;

    [Header("Genuine decoys and phantom prompts")]
    public float decoyIntervalMin = 20f;
    public float decoyIntervalMax = 40f;
    [Tooltip("Fake F prompts on empty corridor spots.")]
    public bool phantomEnabled = true;
    public float phantomIntervalMin = 18f;
    public float phantomIntervalMax = 35f;

    [Header("Zombies and monsters")]
    [Range(0f, 1f)] public float zombieFakeChance = 0.5f;
    public int zombieMaxAlive = 3;
    [Range(0f, 1f)] public float monsterChance = 0.2f;

    [Header("AI vs. you (Sense-making bar)")]
    public float aiDrainPerSecond = 0.002f;
    public float strikeIntervalMin = 15f;
    public float strikeIntervalMax = 25f;
    public float strikeDamage = 0.03f;
    [Tooltip("How much a good flag record weakens the AI (0..1).")]
    [Range(0f, 1f)] public float recordShield = 0.5f;
    [Tooltip("Seconds after viewing a page during which a flag counts as 'checked the manual'.")]
    public float checkWindow = 60f;

    [Header("Time (seconds)")]
    public float correctFlagBonus = 5f;
    public float wrongFlagPenalty = 10f;

    [Header("Blurry vision from a low bar")]
    [Range(0f, 1f)] public float barEffectStartsBelow = 0.5f;
    [Range(0f, 1f)] public float barMaxStrength = 1f;

    public PuzzleDifficulty PickFakeTier()
    {
        float e = Mathf.Max(0f, fakeEasyShare), m = Mathf.Max(0f, fakeMediumShare), h = Mathf.Max(0f, fakeHardShare);
        float total = e + m + h;
        if (total <= 0f) return PuzzleDifficulty.Medium;
        float roll = Random.value * total;
        if (roll < e)     return PuzzleDifficulty.Easy;
        if (roll < e + m) return PuzzleDifficulty.Medium;
        return PuzzleDifficulty.Hard;
    }
}

[CreateAssetMenu(fileName = "DifficultySettings", menuName = "Maze/Difficulty Settings")]
public class MazeDifficultySettings : ScriptableObject
{
    [Header("Puzzle Difficulty Mix")]
    [Range(0f, 1f)] public float easyProportion   = 0.5f;
    [Range(0f, 1f)] public float mediumProportion = 0.3f;
    [Range(0f, 1f)] public float hardProportion   = 0.2f;

    [Range(0f, 1f)]
    [Tooltip("Chance any given intersection uses a visual puzzle vs text")]
    public float visualPuzzleChance = 0.5f;

    [Header("Wrong Path Consequence")]
    [Tooltip("What happens when the player commits to a wrong path")]
    public WrongPathConsequence wrongPathConsequence = WrongPathConsequence.MazeCollapse;

    [Header("Ambient hallucinations for this level")]
    [Tooltip("Tick to let this level control the corridor hallucinations, zombies and the bar. " +
             "Unticked = the values on the scene's AmbientHallucinationSpawner / AuditScoreManager / etc. are used.")]
    public bool overrideAmbient = false;
    public AmbientLevelSettings ambient = new AmbientLevelSettings();

    public PuzzleDifficulty PickDifficulty()
    {
        float total = easyProportion + mediumProportion + hardProportion;
        float roll  = Random.value * total;

        if (roll < easyProportion)                    return PuzzleDifficulty.Easy;
        if (roll < easyProportion + mediumProportion) return PuzzleDifficulty.Medium;
        return PuzzleDifficulty.Hard;
    }

    // ---------- the level in play ----------

    /// <summary>
    /// The level being played: the one picked in the Difficulty scene, or (when MazeTest is opened
    /// directly in the editor) the asset assigned on the scene's PenaltyMazeManager / PuzzleManager.
    /// </summary>
    public static MazeDifficultySettings Current
    {
        get
        {
            if (GameSession.SelectedDifficulty != null) return GameSession.SelectedDifficulty;
            PenaltyMazeManager penalty = Object.FindAnyObjectByType<PenaltyMazeManager>();
            if (penalty != null && penalty.DifficultySettings != null) return penalty.DifficultySettings;
            PuzzleManager puzzles = Object.FindAnyObjectByType<PuzzleManager>();
            return puzzles != null ? puzzles.DifficultySettings : null;
        }
    }

    /// <summary>This level's ambient settings, or null when the scene's own values should be used.</summary>
    public static AmbientLevelSettings CurrentAmbient
    {
        get
        {
            MazeDifficultySettings level = Current;
            return level != null && level.overrideAmbient ? level.ambient : null;
        }
    }

    // ---------- suggested starting values (right-click the asset) ----------

    [ContextMenu("Ambient: fill suggested Easy values")]
    private void FillEasy()
    {
        overrideAmbient = true;
        ambient = new AmbientLevelSettings
        {
            fakeEasyShare = 0.7f, fakeMediumShare = 0.25f, fakeHardShare = 0.05f,
            fakeChance = 0.7f, verifyPhaseFakeChance = 0.6f, verifyPhaseAfterJunctions = 4,
            minItemsPerJunction = 1, maxItemsPerJunction = 2, itemsAhead = 2, maxActive = 6, realPrefabShare = 0.3f,
            obviousFakeCount = 3, obviousStopAfterJunctions = 3,
            decoyIntervalMin = 30f, decoyIntervalMax = 50f,
            phantomEnabled = false, phantomIntervalMin = 25f, phantomIntervalMax = 45f,
            zombieFakeChance = 0.6f, zombieMaxAlive = 2, monsterChance = 0.3f,
            aiDrainPerSecond = 0.0015f, strikeIntervalMin = 20f, strikeIntervalMax = 30f, strikeDamage = 0.02f,
            recordShield = 0.6f, checkWindow = 90f,
            correctFlagBonus = 6f, wrongFlagPenalty = 6f,
            barEffectStartsBelow = 0.4f, barMaxStrength = 0.6f,
        };
        MarkDirty();
    }

    [ContextMenu("Ambient: fill suggested Medium values")]
    private void FillMedium()
    {
        overrideAmbient = true;
        ambient = new AmbientLevelSettings(); // the defaults above = the game as it was tuned before levels
        MarkDirty();
    }

    [ContextMenu("Ambient: fill suggested Hard values")]
    private void FillHard()
    {
        overrideAmbient = true;
        ambient = new AmbientLevelSettings
        {
            fakeEasyShare = 0.1f, fakeMediumShare = 0.4f, fakeHardShare = 0.5f,
            fakeChance = 0.5f, verifyPhaseFakeChance = 0.45f, verifyPhaseAfterJunctions = 2,
            minItemsPerJunction = 2, maxItemsPerJunction = 3, itemsAhead = 4, maxActive = 10, realPrefabShare = 0.5f,
            obviousFakeCount = 1, obviousStopAfterJunctions = 1,
            decoyIntervalMin = 15f, decoyIntervalMax = 30f,
            phantomEnabled = true, phantomIntervalMin = 12f, phantomIntervalMax = 25f,
            zombieFakeChance = 0.5f, zombieMaxAlive = 3, monsterChance = 0.1f,
            aiDrainPerSecond = 0.003f, strikeIntervalMin = 12f, strikeIntervalMax = 20f, strikeDamage = 0.04f,
            recordShield = 0.4f, checkWindow = 45f,
            correctFlagBonus = 4f, wrongFlagPenalty = 12f,
            barEffectStartsBelow = 0.5f, barMaxStrength = 1f,
        };
        MarkDirty();
    }

    private void MarkDirty()
    {
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }
}
