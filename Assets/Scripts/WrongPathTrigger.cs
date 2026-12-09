using UnityEngine;
using System.Collections.Generic;

public class WrongPathTrigger : MonoBehaviour
{
    private static readonly List<WrongPathTrigger> _all = new List<WrongPathTrigger>();
    private bool _fired = false;
    private bool _armed = false;

    void OnEnable()  => _all.Add(this);
    void OnDisable() => _all.Remove(this);

    void OnTriggerEnter(Collider other)
    {
        Debug.Log($"WrongPathTrigger hit by: {other.name} tag: {other.tag}, armed: {_armed}, fired: {_fired}");
        if (_fired || !_armed) return;
        if (!other.CompareTag("Player")) return;

        Debug.Log("Player hit wrong path trigger — committing penalty");
        _fired = true;
        PenaltyMazeManager.Instance.OnWrongPathCommitted();
    }

    public void Arm()
    {
        if (PenaltyMazeManager.Instance != null)
        {
            var settings = PenaltyMazeManager.Instance.DifficultySettings;
            if (settings != null && settings.wrongPathConsequence == WrongPathConsequence.Nothing)
                return;
        }
        Debug.Log($"Arming WrongPathTrigger at {transform.position}, {gameObject.name} armed");
        _armed = true;
    }

    public void Disarm()
    {
        _armed = false;
    }

    /// <summary>Back to the state it had when the maze was built: unarmed and able to fire again.</summary>
    public void ResetState()
    {
        _armed = false;
        _fired = false;
    }

    /// <summary>Resets every wrong-path trigger in the maze. Called when the player is sent back to the start.</summary>
    public static void ResetAll()
    {
        foreach (var trigger in _all)
            if (trigger != null) trigger.ResetState();

        Debug.Log($"WrongPathTrigger: reset {_all.Count} triggers");
    }
}