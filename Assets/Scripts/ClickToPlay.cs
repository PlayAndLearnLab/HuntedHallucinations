using UnityEngine;

/// <summary>
/// Web builds: browsers only lock the mouse after a click, and Esc (or switching tabs) always
/// releases it. This shows a full-screen "Click to play" overlay whenever the mouse is free
/// even though the game wants it locked, and re-locks it on click.
/// Menus that free the cursor on purpose (book, controls, restart panel...) go through
/// PlayerCamera.SetCursorFree(true), so the overlay stays hidden for them automatically.
/// </summary>
public class ClickToPlay : MonoBehaviour
{
    [Tooltip("Full-screen Button with a 'Click to play' label. Starts hidden.")]
    [SerializeField] private GameObject _overlay;

    void Update()
    {
        bool needsClick =
            PlayerCamera.Instance != null &&           // player spawned (not during the maze build)
            !PlayerCamera.CursorWantedFree &&          // no menu has freed the cursor on purpose
            Cursor.lockState != CursorLockMode.Locked; // ...yet the browser released it

        if (_overlay != null && _overlay.activeSelf != needsClick)
            _overlay.SetActive(needsClick);
    }

    // Hook this to the overlay Button's OnClick ().
    public void OnOverlayClicked()
    {
        PlayerCamera.SetCursorFree(false);
    }
}
