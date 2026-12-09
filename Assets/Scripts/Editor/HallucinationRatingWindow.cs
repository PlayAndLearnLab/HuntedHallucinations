using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Maze > Rate Hallucinations: one place to rate how hard every fake is to spot against its manual page.
/// Lists every VisualPuzzleData / TextPuzzleData asset in the project and the behaviour pairs on the
/// open scene's ZombieManager. Ratings are saved on the puzzle assets (fakeRatings) and on the ZombieManager.
/// </summary>
public class HallucinationRatingWindow : EditorWindow
{
    private const float Thumb = 72f;

    private Vector2 _scroll;
    private bool _onlyUnrated;
    private bool _showVisual = true, _showText = true, _showZombies = true;
    private List<VisualPuzzleData> _visual = new List<VisualPuzzleData>();
    private List<TextPuzzleData> _text = new List<TextPuzzleData>();

    [MenuItem("Maze/Rate Hallucinations")]
    private static void Open()
    {
        var w = GetWindow<HallucinationRatingWindow>("Rate Hallucinations");
        w.minSize = new Vector2(520, 400);
        w.Reload();
    }

    private void OnEnable() => Reload();
    private void OnFocus() => Reload();

    private void Reload()
    {
        _visual = AssetDatabase.FindAssets("t:VisualPuzzleData")
            .Select(g => AssetDatabase.LoadAssetAtPath<VisualPuzzleData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(a => a != null).OrderBy(a => a.name).ToList();
        _text = AssetDatabase.FindAssets("t:TextPuzzleData")
            .Select(g => AssetDatabase.LoadAssetAtPath<TextPuzzleData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(a => a != null).OrderBy(a => a.name).ToList();
    }

    private void OnGUI()
    {
        DrawToolbar();

        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        _showVisual = EditorGUILayout.Foldout(_showVisual, $"Visual puzzles ({_visual.Count})", true, EditorStyles.foldoutHeader);
        if (_showVisual) foreach (VisualPuzzleData v in _visual) DrawVisual(v);

        EditorGUILayout.Space(8);
        _showText = EditorGUILayout.Foldout(_showText, $"Text puzzles ({_text.Count})", true, EditorStyles.foldoutHeader);
        if (_showText) foreach (TextPuzzleData t in _text) DrawText(t);

        EditorGUILayout.Space(8);
        _showZombies = EditorGUILayout.Foldout(_showZombies, "Zombie behaviour pairs (open scene)", true, EditorStyles.foldoutHeader);
        if (_showZombies) DrawZombies();

        EditorGUILayout.EndScrollView();

        if (AssetPreview.IsLoadingAssetPreviews()) Repaint();
    }

    // ---------- toolbar ----------

    private void DrawToolbar()
    {
        Count(out int rated, out int total);
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.Label($"Rated {rated} of {total} fakes", EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();
        _onlyUnrated = GUILayout.Toggle(_onlyUnrated, "Only unrated", EditorStyles.toolbarButton);
        if (GUILayout.Button("Remove old ratings", EditorStyles.toolbarButton)) RemoveStale();
        if (GUILayout.Button("Refresh", EditorStyles.toolbarButton)) Reload();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.HelpBox(
            "Compare each fake with the manual page (left) and rate how hard it is to SPOT WITH THE PAGE OPEN:\n" +
            "Easy = the difference jumps out (other colour, missing part, number far off).\n" +
            "Medium = one clear difference you find in a few seconds.\n" +
            "Hard = one small detail differs; you must compare carefully.\n" +
            "Unrated fakes count as their puzzle's difficulty.", MessageType.Info);
    }

    private void Count(out int rated, out int total)
    {
        rated = 0; total = 0;
        foreach (VisualPuzzleData v in _visual)
            foreach (GameObject g in Fakes(v)) { total++; if (HallucinationRating.RatingOf(v, g) != HallucinationDifficulty.Unrated) rated++; }
        foreach (TextPuzzleData t in _text)
            foreach (string s in Fakes(t)) { total++; if (HallucinationRating.RatingOf(t, s) != HallucinationDifficulty.Unrated) rated++; }
    }

    // ---------- visual ----------

    private static List<GameObject> Fakes(VisualPuzzleData v)
    {
        var list = new List<GameObject>();
        foreach (GameObject[] pool in new[] { v.hallucinatedPrefabs, v.ambientHallucinatedPrefabs })
            if (pool != null) foreach (GameObject g in pool) if (g != null && !list.Contains(g)) list.Add(g);
        return list;
    }

    private void DrawVisual(VisualPuzzleData v)
    {
        List<GameObject> fakes = Fakes(v);
        if (_onlyUnrated && fakes.All(g => HallucinationRating.RatingOf(v, g) != HallucinationDifficulty.Unrated)) return;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        DrawHeader(v, fakes.Select(g => HallucinationRating.TierOf(v, g)).ToList());

        EditorGUILayout.BeginHorizontal();
        DrawThumb(v.pageArt, "Manual page");
        DrawThumb(v.correctPrefab, "Real asset");
        EditorGUILayout.EndHorizontal();

        foreach (GameObject g in fakes)
        {
            HallucinationDifficulty current = HallucinationRating.RatingOf(v, g);
            if (_onlyUnrated && current != HallucinationDifficulty.Unrated) continue;

            EditorGUILayout.BeginHorizontal();
            DrawThumb(g, null);
            EditorGUILayout.BeginVertical();
            GUILayout.Space(Thumb * 0.3f);
            EditorGUILayout.LabelField(g.name, EditorStyles.boldLabel);
            HallucinationDifficulty picked = (HallucinationDifficulty)EditorGUILayout.EnumPopup(current, GUILayout.Width(140));
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();

            if (picked != current) SetRating(v, g, picked);
        }
        EditorGUILayout.EndVertical();
    }

    private static void SetRating(VisualPuzzleData v, GameObject g, HallucinationDifficulty d)
    {
        Undo.RecordObject(v, "Rate hallucination");
        if (v.fakeRatings == null) v.fakeRatings = new List<RatedFakePrefab>();
        RatedFakePrefab entry = v.fakeRatings.FirstOrDefault(r => r != null && r.prefab == g);
        if (entry == null) v.fakeRatings.Add(entry = new RatedFakePrefab { prefab = g });
        entry.difficulty = d;
        EditorUtility.SetDirty(v);
    }

    // ---------- text ----------

    private static List<string> Fakes(TextPuzzleData t)
    {
        var list = new List<string>();
        foreach (string[] pool in new[] { t.falseStatements, t.ambientFalseStatements })
            if (pool != null) foreach (string s in pool) if (!string.IsNullOrEmpty(s) && !list.Contains(s)) list.Add(s);
        return list;
    }

    private void DrawText(TextPuzzleData t)
    {
        List<string> fakes = Fakes(t);
        if (_onlyUnrated && fakes.All(s => HallucinationRating.RatingOf(t, s) != HallucinationDifficulty.Unrated)) return;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        DrawHeader(t, fakes.Select(s => HallucinationRating.TierOf(t, s)).ToList());

        EditorGUILayout.BeginHorizontal();
        DrawThumb(t.pageArt, "Manual page");
        EditorGUILayout.BeginVertical();
        EditorGUILayout.LabelField("Page says:", EditorStyles.miniBoldLabel);
        EditorGUILayout.LabelField(t.groundTruthSummary ?? "", EditorStyles.wordWrappedLabel);
        EditorGUILayout.LabelField("True statement:", EditorStyles.miniBoldLabel);
        EditorGUILayout.LabelField(t.trueStatement ?? "", EditorStyles.wordWrappedLabel);
        EditorGUILayout.EndVertical();
        EditorGUILayout.EndHorizontal();

        foreach (string s in fakes)
        {
            HallucinationDifficulty current = HallucinationRating.RatingOf(t, s);
            if (_onlyUnrated && current != HallucinationDifficulty.Unrated) continue;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("✗ " + s, EditorStyles.wordWrappedLabel);
            HallucinationDifficulty picked = (HallucinationDifficulty)EditorGUILayout.EnumPopup(current, GUILayout.Width(110));
            EditorGUILayout.EndHorizontal();

            if (picked != current) SetRating(t, s, picked);
        }
        EditorGUILayout.EndVertical();
    }

    private static void SetRating(TextPuzzleData t, string s, HallucinationDifficulty d)
    {
        Undo.RecordObject(t, "Rate hallucination");
        if (t.fakeRatings == null) t.fakeRatings = new List<RatedFakeStatement>();
        RatedFakeStatement entry = t.fakeRatings.FirstOrDefault(r => r != null && r.statement == s);
        if (entry == null) t.fakeRatings.Add(entry = new RatedFakeStatement { statement = s });
        entry.difficulty = d;
        EditorUtility.SetDirty(t);
    }

    // ---------- zombies ----------

    private void DrawZombies()
    {
        ZombieManager zm = FindAnyObjectByType<ZombieManager>();
        if (zm == null)
        {
            EditorGUILayout.HelpBox("Open the maze scene (MazeTest) to rate the zombie behaviour pairs.", MessageType.None);
            return;
        }

        var so = new SerializedObject(zm);
        SerializedProperty pairs = so.FindProperty("_pairs");
        EditorGUILayout.HelpBox(
            "Rate how hard it is to tell the two sides apart: walk / dance = Easy, punch / drop kick = Medium, walk / strut = Hard.",
            MessageType.None);

        for (int i = 0; i < pairs.arraySize; i++)
        {
            SerializedProperty pair = pairs.GetArrayElementAtIndex(i);
            SerializedProperty diff = pair.FindPropertyRelative("difficulty");
            if (_onlyUnrated && diff.enumValueIndex != (int)HallucinationDifficulty.Unrated) continue;

            string a = pair.FindPropertyRelative("optionA.label").stringValue;
            string b = pair.FindPropertyRelative("optionB.label").stringValue;
            string name = pair.FindPropertyRelative("name").stringValue;

            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"{name}:  {a}  vs  {b}");
            EditorGUILayout.PropertyField(diff, GUIContent.none, GUILayout.Width(110));
            EditorGUILayout.EndHorizontal();
        }
        so.ApplyModifiedProperties();
    }

    // ---------- shared ----------

    private static void DrawHeader(PuzzleData p, List<PuzzleDifficulty> tiers)
    {
        int e = tiers.Count(x => x == PuzzleDifficulty.Easy);
        int m = tiers.Count(x => x == PuzzleDifficulty.Medium);
        int h = tiers.Count(x => x == PuzzleDifficulty.Hard);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(string.IsNullOrEmpty(p.pageTitle) ? p.name : $"{p.pageTitle}  ({p.name})", EditorStyles.boldLabel))
            EditorGUIUtility.PingObject(p);
        GUILayout.FlexibleSpace();
        GUILayout.Label($"puzzle: {p.difficulty}   fakes: {e} easy · {m} medium · {h} hard", EditorStyles.miniLabel);
        EditorGUILayout.EndHorizontal();
    }

    private static void DrawThumb(Object obj, string caption)
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(Thumb));
        Rect r = GUILayoutUtility.GetRect(Thumb, Thumb, GUILayout.Width(Thumb), GUILayout.Height(Thumb));
        Texture tex = obj != null ? (AssetPreview.GetAssetPreview(obj) ?? AssetPreview.GetMiniThumbnail(obj)) : null;
        if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
        else GUI.Box(r, obj == null ? "none" : "…");
        if (obj != null && Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition))
        {
            EditorGUIUtility.PingObject(obj);
            Event.current.Use();
        }
        if (caption != null) GUILayout.Label(caption, EditorStyles.centeredGreyMiniLabel, GUILayout.Width(Thumb));
        EditorGUILayout.EndVertical();
    }

    // Ratings for prefabs / statements that were removed from the pools (or whose text was edited).
    private void RemoveStale()
    {
        int removed = 0;
        foreach (VisualPuzzleData v in _visual)
        {
            if (v.fakeRatings == null) continue;
            var live = Fakes(v);
            Undo.RecordObject(v, "Remove old ratings");
            removed += v.fakeRatings.RemoveAll(r => r == null || r.prefab == null || !live.Contains(r.prefab));
            EditorUtility.SetDirty(v);
        }
        foreach (TextPuzzleData t in _text)
        {
            if (t.fakeRatings == null) continue;
            var live = Fakes(t);
            Undo.RecordObject(t, "Remove old ratings");
            removed += t.fakeRatings.RemoveAll(r => r == null || !live.Contains(r.statement));
            EditorUtility.SetDirty(t);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Rate Hallucinations: removed {removed} old rating(s).");
    }
}
