using UnityEngine;

/// <summary>
/// Keeps the whole map visible in wide and narrow game windows. While a match scene is playing it frames
/// the current <see cref="ArenaMap"/> (leaving room for the HUD at the top); in the Editor, or before a map
/// exists, it falls back to the two minimum sizes below.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Camera))]
public class CameraFit : MonoBehaviour
{
    [SerializeField] private float minimumHalfHeight = 2.8f;
    [SerializeField] private float minimumHalfWidth = 4.9f;
    private Camera targetCamera;

    private void OnEnable() => targetCamera = GetComponent<Camera>();
    private void LateUpdate()
    {
        if (targetCamera == null) targetCamera = GetComponent<Camera>();
        if (targetCamera.aspect <= 0f) return;

        ArenaView arena = Application.isPlaying ? ArenaView.Current : null;
        if (arena != null && arena.Map != null)
        {
            FitToMap(arena.Map);
            return;
        }
        targetCamera.orthographicSize = Mathf.Max(minimumHalfHeight, minimumHalfWidth / targetCamera.aspect);
    }

    private void FitToMap(ArenaMap map)
    {
        // The HUD covers the top of the screen, so the map is framed in the part below it.
        float reserve = GameTuning.HudReserveFraction;
        float visibleHeight = Mathf.Max(map.Height / (1f - reserve), map.Width / targetCamera.aspect);
        targetCamera.orthographicSize = visibleHeight * 0.5f;

        Vector3 position = transform.position;
        position.x = map.CenterX;
        position.y = map.CenterY + visibleHeight * reserve * 0.5f;
        transform.position = position;
    }
}
