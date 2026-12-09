using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How hard a single hallucination is to spot, judged against its manual page.
/// Unrated = nobody has rated it yet: it then counts as the difficulty of its puzzle
/// (or Medium for zombie behaviour pairs), so nothing breaks while rating is in progress.
/// Rate them in Maze > Rate Hallucinations.
/// </summary>
public enum HallucinationDifficulty { Unrated, Easy, Medium, Hard }

/// <summary>A rating for one hallucinated prefab of a VisualPuzzleData (kept by reference, so reordering the lists is safe).</summary>
[System.Serializable]
public class RatedFakePrefab
{
    public GameObject prefab;
    public HallucinationDifficulty difficulty;
}

/// <summary>A rating for one false statement of a TextPuzzleData (kept by text: editing the text resets it to Unrated).</summary>
[System.Serializable]
public class RatedFakeStatement
{
    [TextArea] public string statement;
    public HallucinationDifficulty difficulty;
}

public static class HallucinationRating
{
    public static PuzzleDifficulty ToPuzzleDifficulty(HallucinationDifficulty d, PuzzleDifficulty fallback)
    {
        switch (d)
        {
            case HallucinationDifficulty.Easy:   return PuzzleDifficulty.Easy;
            case HallucinationDifficulty.Medium: return PuzzleDifficulty.Medium;
            case HallucinationDifficulty.Hard:   return PuzzleDifficulty.Hard;
            default:                             return fallback;
        }
    }

    public static HallucinationDifficulty RatingOf(VisualPuzzleData data, GameObject prefab)
    {
        if (data == null || data.fakeRatings == null || prefab == null) return HallucinationDifficulty.Unrated;
        foreach (RatedFakePrefab r in data.fakeRatings)
            if (r != null && r.prefab == prefab) return r.difficulty;
        return HallucinationDifficulty.Unrated;
    }

    public static HallucinationDifficulty RatingOf(TextPuzzleData data, string statement)
    {
        if (data == null || data.fakeRatings == null || string.IsNullOrEmpty(statement)) return HallucinationDifficulty.Unrated;
        foreach (RatedFakeStatement r in data.fakeRatings)
            if (r != null && r.statement == statement) return r.difficulty;
        return HallucinationDifficulty.Unrated;
    }

    /// <summary>Effective tier of a fake prefab: its rating, or the puzzle's difficulty when unrated.</summary>
    public static PuzzleDifficulty TierOf(VisualPuzzleData data, GameObject prefab)
        => ToPuzzleDifficulty(RatingOf(data, prefab), data != null ? data.difficulty : PuzzleDifficulty.Medium);

    public static PuzzleDifficulty TierOf(TextPuzzleData data, string statement)
        => ToPuzzleDifficulty(RatingOf(data, statement), data != null ? data.difficulty : PuzzleDifficulty.Medium);

    /// <summary>
    /// Picks one candidate, preferring the wanted tier; if none has it, the closest tier
    /// (Easy &lt;-&gt; Medium &lt;-&gt; Hard), ties broken at random. Returns default(T) when the list is empty.
    /// </summary>
    public static T PickClosest<T>(List<T> items, List<PuzzleDifficulty> tiers, PuzzleDifficulty wanted)
    {
        if (items == null || items.Count == 0) return default;

        int bestGap = int.MaxValue;
        var best = new List<T>();
        for (int i = 0; i < items.Count; i++)
        {
            int gap = Mathf.Abs((int)tiers[i] - (int)wanted);
            if (gap < bestGap) { bestGap = gap; best.Clear(); }
            if (gap == bestGap) best.Add(items[i]);
        }
        return best[Random.Range(0, best.Count)];
    }
}
