using UnityEngine;

/// <summary>
/// Plays a looping running sound while the player is moving on the ground.
/// Put it on the player prefab root (the object with the CharacterController) and assign a clip.
/// It adds and configures its own AudioSource. Fades in/out so starting and stopping never clicks.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerFootsteps : MonoBehaviour
{
    [Tooltip("Looping running sound (trail_running or woods_running).")]
    [SerializeField] private AudioClip _runningClip;

    [Range(0f, 1f)]
    [SerializeField] private float _volume = 0.6f;

    [Tooltip("Horizontal speed (units/second) below which the player counts as standing still.")]
    [SerializeField] private float _minSpeed = 0.5f;

    [Tooltip("Seconds to fade in when starting to run / fade out when stopping.")]
    [SerializeField] private float _fadeTime = 0.12f;

    [Tooltip("Small random pitch change each time the player starts running, so it doesn't sound identical every time.")]
    [Range(0f, 0.2f)]
    [SerializeField] private float _pitchVariation = 0.06f;

    private CharacterController _controller;
    private AudioSource _source;
    private float _currentVolume;
    private float _lastGroundedTime = -10f;

    void Awake()
    {
        _controller = GetComponent<CharacterController>();

        _source = gameObject.AddComponent<AudioSource>();
        _source.clip = _runningClip;
        _source.loop = true;
        _source.playOnAwake = false;
        _source.spatialBlend = 0f; // the player's own steps: always heard "from the player"
        _source.volume = 0f;
    }

    void Update()
    {
        if (_runningClip == null) return;

        Vector3 v = _controller.velocity;
        v.y = 0f;
        // isGrounded flickers for a frame now and then (PlayerController resets gravity to 0 when grounded),
        // so treat "grounded in the last 0.2 s" as grounded; otherwise the sound would stutter.
        if (_controller.isGrounded) _lastGroundedTime = Time.time;
        bool grounded = Time.time - _lastGroundedTime < 0.2f;
        bool running = grounded && v.magnitude > _minSpeed && Time.timeScale > 0f;

        if (running && !_source.isPlaying)
        {
            // Start from a random point in the loop and vary pitch a bit, so every run sounds a little different.
            _source.time = Random.Range(0f, _runningClip.length * 0.9f);
            _source.pitch = 1f + Random.Range(-_pitchVariation, _pitchVariation);
            _source.Play();
        }

        float target = running ? _volume : 0f;
        float step = _fadeTime <= 0f ? 1f : (_volume / _fadeTime) * Time.unscaledDeltaTime;
        _currentVolume = Mathf.MoveTowards(_currentVolume, target, step);
        _source.volume = _currentVolume;

        if (!running && _currentVolume <= 0f && _source.isPlaying)
            _source.Pause(); // pause (not stop) is cheaper and avoids re-buffering on web
    }
}
